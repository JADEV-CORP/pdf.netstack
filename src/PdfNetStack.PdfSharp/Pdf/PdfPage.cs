using System.Collections;
using System.Globalization;
using PdfSharp.Drawing;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.Annotations;

namespace PdfSharp.Pdf;

/// <summary>A page. Draw on it with <see cref="XGraphics.FromPdfPage(PdfPage)"/>.</summary>
public sealed class PdfPage : PdfDictionary
{
    // Until the page joins a document it is only this dictionary.
    private readonly CoreObjects.PdfDictionary _detached = new();
    private PdfAnnotations? _annotations;

    /// <summary>A page for <see cref="PdfDocument.AddPage(PdfPage)"/>: A4, or Letter in countries that do not use the metric system.</summary>
    public PdfPage()
    {
        XSize size = PageSizeConverter.ToSize(DefaultSize);
        MediaBox = new PdfRectangle(new XPoint(), size);
    }

    /// <inheritdoc cref="PdfPage()"/>
    public PdfPage(PdfDocument document)
        : this() => Compat.ThrowIfNull(document, nameof(document));

    internal PdfPage(PdfDocument document, Core.PdfPage core) => Attach(document, core);

    internal Core.PdfPage? Core { get; private set; }

    internal override CoreObjects.PdfDictionary CoreDictionary => Core?.Dictionary ?? _detached;

    internal override CoreObjects.PdfReference? CoreReference => Core is { } page ? new CoreObjects.PdfReference(page.Number, 0) : null;

    internal static PageSize DefaultSize
    {
        get
        {
            try
            {
                return new RegionInfo(CultureInfo.CurrentCulture.Name).IsMetric ? PageSize.A4 : PageSize.Letter;
            }
            catch (ArgumentException)
            {
                // The invariant culture and neutral ones name no region.
                return PageSize.A4;
            }
        }
    }

    internal void Attach(PdfDocument document, Core.PdfPage core)
    {
        Owner = document;
        foreach (KeyValuePair<string, CoreObjects.PdfObject> entry in _detached) core.Dictionary.Set(entry.Key, entry.Value);
        Core = core;
    }

    /// <summary>Anything the application wants to keep with the page. It is not saved.</summary>
    public object? Tag { get; set; }

    public PdfRectangle MediaBox
    {
        get => Core is { } page ? new PdfRectangle(page.MediaBox) : Elements.GetRectangle("/MediaBox");
        set => Elements.SetRectangle("/MediaBox", value ?? throw new ArgumentNullException(nameof(value)));
    }

    public PdfRectangle CropBox
    {
        get => Core is { } page ? new PdfRectangle(page.CropBox) : Box("/CropBox");
        set => Elements.SetRectangle("/CropBox", value);
    }

    public PdfRectangle BleedBox
    {
        get => Box("/BleedBox");
        set => Elements.SetRectangle("/BleedBox", value);
    }

    public PdfRectangle TrimBox
    {
        get => Box("/TrimBox");
        set => Elements.SetRectangle("/TrimBox", value);
    }

    public PdfRectangle ArtBox
    {
        get => Box("/ArtBox");
        set => Elements.SetRectangle("/ArtBox", value);
    }

    public bool HasMediaBox => Elements.ContainsKey("/MediaBox");

    public bool HasCropBox => Elements.ContainsKey("/CropBox");

    public bool HasBleedBox => Elements.ContainsKey("/BleedBox");

    public bool HasTrimBox => Elements.ContainsKey("/TrimBox");

    public bool HasArtBox => Elements.ContainsKey("/ArtBox");

    private PdfRectangle Box(string key) => Elements.ContainsKey(key) ? Elements.GetRectangle(key) : HasCropBox ? Elements.GetRectangle("/CropBox") : MediaBox;

    public XUnit Width
    {
        get => XUnit.FromPoint(MediaBox.Width);
        set => MediaBox = new PdfRectangle(MediaBox.X1, MediaBox.Y1, MediaBox.X1 + value.Point, MediaBox.Y2);
    }

    public XUnit Height
    {
        get => XUnit.FromPoint(MediaBox.Height);
        set => MediaBox = new PdfRectangle(MediaBox.X1, MediaBox.Y1, MediaBox.X2, MediaBox.Y1 + value.Point);
    }

    /// <summary>Whether the page is wider than high. Setting it turns the page when it is not that way yet.</summary>
    public PageOrientation Orientation
    {
        get => MediaBox.Width > MediaBox.Height ? PageOrientation.Landscape : PageOrientation.Portrait;
        set
        {
            if (value == Orientation) return;
            PdfRectangle box = MediaBox;
            MediaBox = new PdfRectangle(box.X1, box.Y1, box.X1 + box.Height, box.Y1 + box.Width);
        }
    }

    /// <summary>The paper size, or <see cref="PageSize.Undefined"/> when it is not a standard one. Setting it makes the page portrait.</summary>
    public PageSize Size
    {
        get
        {
            PdfRectangle box = MediaBox;
            double shorter = Math.Min(box.Width, box.Height), longer = Math.Max(box.Width, box.Height);
            for (PageSize size = PageSize.A0; size <= PageSize.B5; size++)
            {
                if (Matches(size)) return size;
            }

            return new[] { PageSize.Letter, PageSize.Legal, PageSize.Tabloid, PageSize.Executive, PageSize.Statement, PageSize.Folio }.FirstOrDefault(Matches);

            bool Matches(PageSize size)
            {
                XSize paper = PageSizeConverter.ToSize(size);
                return Math.Abs(paper.Width - shorter) < 1 && Math.Abs(paper.Height - longer) < 1;
            }
        }

        set => MediaBox = new PdfRectangle(new XPoint(), PageSizeConverter.ToSize(value));
    }

    /// <summary>Degrees the viewer turns the page, clockwise: a multiple of 90. Drawing coordinates stay those of the unturned page.</summary>
    public int Rotate
    {
        get => Core?.Rotation ?? Elements.GetInteger("/Rotate");
        set => Elements.SetInteger("/Rotate", value % 90 == 0 ? value : throw new ArgumentException("The rotation must be a multiple of 90.", nameof(value)));
    }

    /// <summary>As <see cref="Rotate"/>.</summary>
    public PageRotation Rotation
    {
        get => (PageRotation)Rotate;
        set => Rotate = (int)value;
    }

    /// <summary>The fonts, images and other resources of the page.</summary>
    public PdfDictionary Resources
    {
        get
        {
            if (Elements.GetDictionary("/Resources") is { } own) return own;
            Elements["/Resources"] = new PdfDictionary();
            return Elements.GetDictionary("/Resources")!;
        }
    }

    /// <summary>Does nothing: a page needs no closing.</summary>
    public void Close()
    {
    }

    [Obsolete("Pages are copied with document.AddPage(page), which returns the copy.", error: true)]
    public new PdfPage Clone() => throw new NotSupportedException();

    private protected override PdfItem Copy() => throw new NotSupportedException("Pages are copied with document.AddPage(page), which returns the copy.");

    /// <summary>The content streams. What an open <see cref="XGraphics"/> has drawn is there once it is disposed.</summary>
    public PdfContents Contents => PdfContents.Of(this);

    public PdfAnnotations Annotations => _annotations ??= new PdfAnnotations(this);

    public bool HasAnnotations => Annotations.Count > 0;

    /// <summary>Adds a link to a page of this document.</summary>
    /// <param name="rect">The area to click, in page coordinates.</param>
    /// <param name="destinationPage">The page number, from 1.</param>
    /// <param name="point">The point to show at the top left, in page coordinates.</param>
    public PdfLinkAnnotation AddDocumentLink(PdfRectangle rect, int destinationPage, XPoint? point = null) =>
        Add(PdfLinkAnnotation.CreateDocumentLink(rect, destinationPage, point));

    /// <summary>Adds a link to a named destination of this document.</summary>
    public PdfLinkAnnotation AddDocumentLink(PdfRectangle rect, string destinationName) => Add(PdfLinkAnnotation.CreateDocumentLink(rect, destinationName));

    /// <summary>Adds a link to a named destination of another PDF file.</summary>
    public PdfLinkAnnotation AddDocumentLink(PdfRectangle rect, string documentPath, string destinationName, bool? newWindow = null) =>
        Add(PdfLinkAnnotation.CreateDocumentLink(rect, documentPath, destinationName, newWindow));

    /// <summary>Adds a link to a PDF file attached to this document, or to a named destination in it.</summary>
    public PdfLinkAnnotation AddEmbeddedDocumentLink(PdfRectangle rect, string destinationPath, bool? newWindow = null) =>
        Add(PdfLinkAnnotation.CreateEmbeddedDocumentLink(rect, destinationPath, newWindow));

    /// <inheritdoc cref="AddEmbeddedDocumentLink(PdfRectangle, string, bool?)"/>
    public PdfLinkAnnotation AddEmbeddedDocumentLink(PdfRectangle rect, string documentPath, string destinationPath, bool? newWindow = null) =>
        Add(PdfLinkAnnotation.CreateEmbeddedDocumentLink(rect, documentPath, destinationPath, newWindow));

    public PdfLinkAnnotation AddWebLink(PdfRectangle rect, string url) => Add(PdfLinkAnnotation.CreateWebLink(rect, url));

    public PdfLinkAnnotation AddFileLink(PdfRectangle rect, string fileName) => Add(PdfLinkAnnotation.CreateFileLink(rect, fileName));

    private PdfLinkAnnotation Add(PdfLinkAnnotation link)
    {
        Annotations.Add(link);
        return link;
    }
}

/// <summary>The pages of a document.</summary>
public sealed class PdfPages : IEnumerable<PdfPage>
{
    private readonly PdfDocument _document;

    // One object per page, so that what an application keeps on it stays.
    private readonly Dictionary<Core.PdfPage, PdfPage> _known = [];

    internal PdfPages(PdfDocument document) => _document = document;

    private Core.PdfPageCollection Core => _document.Core.Pages;

    public int Count => Core.Count;

    public PdfPage this[int index] => index >= 0 && index < Count ? Wrap(Core[index]) : throw new ArgumentOutOfRangeException(nameof(index), index, "The document has no such page.");

    private PdfPage Wrap(Core.PdfPage core) => _known.TryGetValue(core, out PdfPage? page) ? page : _known[core] = new PdfPage(_document, core);

    public PdfPage Add() => Insert(Count);

    public PdfPage Add(PdfPage page) => Insert(Count, page);

    public PdfPage Insert(int index) => Insert(index, new PdfPage());

    /// <summary>
    /// Inserts a page: a new one as it is, or a copy of one from another document. Use the page
    /// returned: for a page of another document it is not the one given.
    /// </summary>
    public PdfPage Insert(int index, PdfPage page)
    {
        Compat.ThrowIfNull(page, nameof(page));
        if (page.Core is { } existing) return Wrap(Core.Import([existing], index)[0]);
        Core.PdfPage added = Core.Insert(index, page.MediaBox.Core);
        page.Attach(_document, added);
        return _known[added] = page;
    }

    public void InsertRange(int index, PdfDocument document) => InsertRange(index, document, 0, document?.PageCount ?? 0);

    public void InsertRange(int index, PdfDocument document, int startIndex) => InsertRange(index, document, startIndex, (document?.PageCount ?? 0) - startIndex);

    /// <summary>Copies pages of another document. Links between them keep working.</summary>
    public void InsertRange(int index, PdfDocument document, int startIndex, int pageCount)
    {
        Compat.ThrowIfNull(document, nameof(document));
        if (startIndex < 0 || pageCount < 0 || startIndex + pageCount > document.PageCount) throw new ArgumentOutOfRangeException(nameof(startIndex));
        Core.Import(document.Core.Pages.Skip(startIndex).Take(pageCount), index);
    }

    public void Remove(PdfPage page)
    {
        Compat.ThrowIfNull(page, nameof(page));
        if (page.Core is { } core) Core.Remove(core);
    }

    public void RemoveAt(int index) => Core.RemoveAt(index);

    public void MovePage(int oldIndex, int newIndex) => Core.Move(oldIndex, newIndex);

    public IEnumerator<PdfPage> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
