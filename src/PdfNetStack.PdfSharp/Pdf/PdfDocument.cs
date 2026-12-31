using PdfSharp.Drawing;
using PdfSharp.Pdf.AcroForms;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf.Annotations;
using PdfSharp.Pdf.Security;

namespace PdfSharp.Pdf;

/// <summary>A PDF document: a new one, or one opened with <see cref="IO.PdfReader"/>.</summary>
public sealed class PdfDocument : IDisposable
{
    // Links to pages by number, written once every page is there.
    private readonly List<(PdfLinkAnnotation Link, int Page, XPoint? Point)> _links = [];
    private readonly List<(string Name, int Page, PdfNamedDestinationParameters View)> _names = [];
    private readonly Stream? _output;
    private readonly string? _outputPath;
    private bool _closed;

    public PdfDocument()
        : this(global::PdfNetStack.PdfDocument.Create()) => Info.CreationDate = DateTime.Now;

    /// <summary>A new document that <see cref="Close"/> writes to a file.</summary>
    public PdfDocument(string filename)
        : this()
    {
        Compat.ThrowIfNullOrEmpty(filename, nameof(filename));
        FullPath = Path.GetFullPath(filename);
        _outputPath = filename;
    }

    /// <summary>A new document that <see cref="Close"/> writes to a stream.</summary>
    public PdfDocument(Stream outputStream)
        : this() => _output = outputStream ?? throw new ArgumentNullException(nameof(outputStream));

    internal PdfDocument(Core.PdfDocument core)
    {
        Core = core;
        Pages = new PdfPages(this);
        Info = new PdfDocumentInformation(this);
        ViewerPreferences = new PdfViewerPreferences(this);
        SecuritySettings = new PdfSecuritySettings(this);
        SecurityHandler = new PdfStandardSecurityHandler(this);
        Internals = new PdfInternals(this);
        Version = int.TryParse(core.Version.Replace(".", ""), out int version) ? version : 17;
    }

    internal Core.PdfDocument Core { get; }

    /// <summary>
    /// The same document in PdfNetStack, for what this API does not have: text extraction, HTML,
    /// redaction, signatures, PDF/UA. Both see each other's changes.
    /// </summary>
    public Core.PdfDocument ToPdfNetStack()
    {
        Complete();
        return Core;
    }

    /// <summary>A PdfNetStack document in this API. Both see each other's changes.</summary>
    public static PdfDocument FromPdfNetStack(Core.PdfDocument document)
    {
        Compat.ThrowIfNull(document, nameof(document));
        return new PdfDocument(document);
    }

    /// <summary>Anything the application wants to keep with the document. It is not saved.</summary>
    public object? Tag { get; set; }

    /// <summary>The PDF version times ten. The file always states the version its content needs, whatever is set here.</summary>
    public int Version { get; set; }

    /// <summary>The file the document was opened from or made for; empty for others.</summary>
    public string FullPath { get; internal set; } = "";

    public Guid Guid { get; } = Guid.NewGuid();

    public PdfDocumentOptions Options { get; } = new();

    public PdfDocumentInformation Info { get; }

    public PdfPages Pages { get; }

    public int PageCount => Pages.Count;

    /// <summary>True for a document opened with <see cref="PdfDocumentOpenMode.Import"/>.</summary>
    public bool IsImported => OpenMode == PdfDocumentOpenMode.Import;

    public bool IsReadOnly => OpenMode is { } mode && mode != PdfDocumentOpenMode.Modify;

    /// <summary>How the document was opened; null for a new one.</summary>
    internal PdfDocumentOpenMode? OpenMode { get; set; }

    /// <summary>The size of the file the document was read from; 0 for a new one.</summary>
    public long FileSize { get; internal set; }

    public PdfViewerPreferences ViewerPreferences { get; }

    public PdfSecuritySettings SecuritySettings { get; }

    public PdfStandardSecurityHandler SecurityHandler { get; }

    public PdfInternals Internals { get; }

    /// <summary>The bookmarks.</summary>
    public PdfOutlineCollection Outlines => field ??= new PdfOutlineCollection(Core.Outlines, this);

    /// <summary>The form, or null when the document has none.</summary>
    public PdfAcroForm? AcroForm => field ??= Core.ResolveDictionary(Core.Catalog["AcroForm"]) is { } form ? new PdfAcroForm(this, form) : null;

    /// <summary>The language of the text, such as "en-US".</summary>
    public string Language
    {
        get => Core.Language ?? "";
        set => Core.Language = value;
    }

    public PdfPageLayout PageLayout
    {
        get => Enum.TryParse(Core.Catalog.GetName("PageLayout"), out PdfPageLayout layout) ? layout : PdfPageLayout.SinglePage;
        set => Core.Catalog.Set("PageLayout", new CoreObjects.PdfName(value.ToString()));
    }

    public PdfPageMode PageMode
    {
        get => Enum.TryParse(Core.Catalog.GetName("PageMode"), out PdfPageMode mode) ? mode : PdfPageMode.UseNone;
        set => Core.Catalog.Set("PageMode", new CoreObjects.PdfName(value.ToString()));
    }

    /// <summary>True when the document is saved as PDF/A.</summary>
    public bool IsPdfA { get; private set; }

    /// <summary>Saves the document as PDF/A-2b, for archives. Saving then fails if something in it is not allowed there.</summary>
    public void SetPdfA() => IsPdfA = true;

    public PdfPage AddPage() => Pages.Add();

    /// <summary>Adds a page: a new one, or a copy of one from another document. Use the page returned.</summary>
    public PdfPage AddPage(PdfPage page) => Pages.Add(page);

    public PdfPage InsertPage(int index) => Pages.Insert(index);

    public PdfPage InsertPage(int index, PdfPage page) => Pages.Insert(index, page);

    /// <summary>Gives a name to a place in the document, for links to it.</summary>
    /// <param name="destinationName">The name.</param>
    /// <param name="destinationPage">The page number, from 1.</param>
    /// <param name="parameters">What to show of the page.</param>
    public void AddNamedDestination(string destinationName, int destinationPage, PdfNamedDestinationParameters parameters)
    {
        Compat.ThrowIfNullOrEmpty(destinationName, nameof(destinationName));
        Compat.ThrowIfNull(parameters, nameof(parameters));
        if (destinationPage < 1) throw new ArgumentException("The page number is counted from 1.", nameof(destinationPage));
        _names.Add((destinationName, destinationPage, parameters));
    }

    public void AddEmbeddedFile(string name, string path) => Core.Attachments.Add(name, File.ReadAllBytes(path));

    public void AddEmbeddedFile(string name, Stream stream)
    {
        Compat.ThrowIfNull(stream, nameof(stream));
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        Core.Attachments.Add(name, copy.ToArray());
    }

    /// <summary>Makes the fields of the form part of the pages.</summary>
    public void Flatten() => Core.Form.Flatten();

    internal void AddPageLink(PdfLinkAnnotation link, int page, XPoint? point) => _links.Add((link, page, point));

    public bool CanSave(ref string message)
    {
        if (PageCount > 0) return true;
        message = "Cannot save a PDF document with no pages.";
        return false;
    }

    /// <summary>Saves the document. It can be changed and saved again.</summary>
    public void Save(string path)
    {
        Core.PdfSaveOptions options = PrepareSave();
        Core.Save(path, options);
    }

    /// <summary>Writes the document to a stream.</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="closeStream">True to close the stream. Otherwise one that can seek is left at its start, ready to be read.</param>
    public void Save(Stream stream, bool? closeStream = null)
    {
        Compat.ThrowIfNull(stream, nameof(stream));
        Core.Save(stream, PrepareSave());
        Finish(stream, closeStream);
    }

    public Task SaveAsync(string path) => Core.SaveAsync(path, PrepareSave());

    public async Task SaveAsync(Stream stream, bool? closeStream = null)
    {
        Compat.ThrowIfNull(stream, nameof(stream));
        await Core.SaveAsync(stream, PrepareSave()).ConfigureAwait(false);
        Finish(stream, closeStream);
    }

    private static void Finish(Stream stream, bool? closeStream)
    {
        if (closeStream == true) stream.Dispose();
        else if (stream.CanSeek) stream.Position = 0;
    }

    /// <summary>Writes a document created for a file or stream to it.</summary>
    public void Close()
    {
        if (_closed) return;
        _closed = true;
        if (_outputPath is not null) Save(_outputPath);
        else if (_output is not null) Save(_output, closeStream: false);
    }

    /// <summary>Releases the document without saving it.</summary>
    public void Dispose() => Core.Dispose();

    private Core.PdfSaveOptions PrepareSave()
    {
        string message = "";
        if (!CanSave(ref message)) throw new InvalidOperationException(message);
        Complete();
        SecuritySettings.Apply();
        return new Core.PdfSaveOptions
        {
            Conformance = IsPdfA ? global::PdfNetStack.PdfConformance.PdfA2B : global::PdfNetStack.PdfConformance.None,
            Compression = Options.FlateEncodeMode switch
            {
                PdfFlateEncodeMode.BestSpeed => global::PdfNetStack.CompressionEffort.Fast,
                PdfFlateEncodeMode.BestCompression => global::PdfNetStack.CompressionEffort.Maximum,
                _ => global::PdfNetStack.CompressionEffort.Balanced,
            },
        };
    }

    /// <summary>Writes what had to wait until every page was there.</summary>
    private void Complete()
    {
        foreach ((PdfLinkAnnotation link, int page, XPoint? point) in _links)
        {
            // A link to a page that was never added stays a link that does nothing.
            if (page > PageCount) continue;
            link.CoreDictionary.Set("Dest", PdfNamedDestinationParameters.CreatePosition(point?.X, point?.Y, 0).ToCore(Core.Pages[page - 1]));
        }

        foreach ((string name, int page, PdfNamedDestinationParameters view) in _names)
        {
            if (page <= PageCount) Core.NamedDestinations.Set(name, view.ToCore(Core.Pages[page - 1]));
        }

        _links.Clear();
        _names.Clear();
        if (Core.Outlines.Count > 0 && !Core.Catalog.ContainsKey("PageMode")) PageMode = PdfPageMode.UseOutlines;
    }
}
