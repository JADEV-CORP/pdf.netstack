namespace PdfSharp.Pdf;

/// <summary>Title, author and the other properties of a document. An absent text reads as an empty string.</summary>
public sealed class PdfDocumentInformation : PdfDictionary
{
    private readonly PdfDocument _document;

    internal PdfDocumentInformation(PdfDocument document)
        : base(document, new CoreObjects.PdfDictionary(), null, null) => _document = document;

    internal override CoreObjects.PdfDictionary CoreDictionary => _document.Core.Info.Dictionary(create: true)!;

    public string Title
    {
        get => Elements.GetString("/Title");
        set => Elements.SetString("/Title", value);
    }

    public string Author
    {
        get => Elements.GetString("/Author");
        set => Elements.SetString("/Author", value);
    }

    public string Subject
    {
        get => Elements.GetString("/Subject");
        set => Elements.SetString("/Subject", value);
    }

    public string Keywords
    {
        get => Elements.GetString("/Keywords");
        set => Elements.SetString("/Keywords", value);
    }

    /// <summary>The application the content comes from.</summary>
    public string Creator
    {
        get => Elements.GetString("/Creator");
        set => Elements.SetString("/Creator", value);
    }

    /// <summary>The library that made the file.</summary>
    public string Producer => Elements.GetString("/Producer");

    public DateTime CreationDate
    {
        get => Elements.GetDateTime("/CreationDate", DateTime.MinValue);
        set => Elements.SetDateTime("/CreationDate", value);
    }

    public DateTime ModificationDate
    {
        get => Elements.GetDateTime("/ModDate", DateTime.MinValue);
        set => Elements.SetDateTime("/ModDate", value);
    }
}

/// <summary>How a viewer shows the document.</summary>
public sealed class PdfViewerPreferences
{
    private readonly PdfDocument _document;

    internal PdfViewerPreferences(PdfDocument document) => _document = document;

    private Core.PdfViewerSettings Viewer => _document.Core.Viewer;

    public bool HideToolbar
    {
        get => Viewer.HideToolbar;
        set => Viewer.HideToolbar = value;
    }

    public bool HideMenubar
    {
        get => Viewer.HideMenubar;
        set => Viewer.HideMenubar = value;
    }

    public bool HideWindowUI
    {
        get => Viewer.HideWindowUI;
        set => Viewer.HideWindowUI = value;
    }

    /// <summary>Makes the window as large as the first page.</summary>
    public bool FitWindow
    {
        get => Viewer.FitWindow;
        set => Viewer.FitWindow = value;
    }

    public bool CenterWindow
    {
        get => Viewer.CenterWindow;
        set => Viewer.CenterWindow = value;
    }

    /// <summary>Shows the document's title in the window instead of the file name.</summary>
    public bool DisplayDocTitle
    {
        get => Viewer.DisplayDocumentTitle;
        set => Viewer.DisplayDocumentTitle = value;
    }

    public PdfReadingDirection? Direction
    {
        get => Viewer.RightToLeft ? PdfReadingDirection.RightToLeft : PdfReadingDirection.LeftToRight;
        set => Viewer.RightToLeft = value == PdfReadingDirection.RightToLeft;
    }
}

/// <summary>How a document is written.</summary>
public sealed class PdfDocumentOptions
{
    internal PdfDocumentOptions()
    {
    }

    /// <summary>The space colors are written in. Set it before drawing.</summary>
    public PdfColorMode ColorMode { get; set; } = PdfColorMode.Rgb;

    /// <summary>How much time saving spends on making the file small.</summary>
    public PdfFlateEncodeMode FlateEncodeMode { get; set; }

    /// <summary>Kept for code that sets it: content is always compressed.</summary>
    public bool CompressContentStreams { get; set; } = true;

    /// <summary>Kept for code that sets it: content is always compressed.</summary>
    public bool NoCompression { get; set; }

    /// <summary>Kept for code that sets it: a JPEG is stored as it is.</summary>
    public PdfUseFlateDecoderForJpegImages UseFlateDecoderForJpegImages { get; set; }

    /// <summary>Kept for code that sets it: files are always written compactly.</summary>
    public IO.PdfWriterLayout Layout { get; set; }

    /// <summary>Kept for code that sets it: the smallest encoding is chosen for each image.</summary>
    public bool EnableCcittCompressionForBilevelImages { get; set; }
}
