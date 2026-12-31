using PdfSharp.Pdf;

namespace PdfSharp.Drawing;

/// <summary>A drawing made once and placed like an image, any number of times, in the document it was made for.</summary>
public class XForm : XImage
{
    private readonly CoreDrawing.PdfForm? _form;
    private readonly XSize _size;

    private protected XForm()
    {
    }

    public XForm(PdfDocument document, XSize size)
    {
        Compat.ThrowIfNull(document, nameof(document));
        Document = document;
        _size = size;
        _form = CoreDrawing.PdfForm.Create(document.Core, size.Width, size.Height);
    }

    public XForm(PdfDocument document, XUnit width, XUnit height)
        : this(document, new XSize(width.Point, height.Point))
    {
    }

    /// <summary>A form as large as <paramref name="viewBox"/>, whose corner is at 0, 0.</summary>
    public XForm(PdfDocument document, XRect viewBox)
        : this(document, viewBox.Size)
    {
        if (viewBox.X != 0 || viewBox.Y != 0) throw new ArgumentException("The view box must start at 0, 0.", nameof(viewBox));
    }

    internal PdfDocument? Document { get; }

    internal CoreDrawing.PdfForm Form => _form ?? throw new InvalidOperationException("Only a form created for a document can be drawn into.");

    public XRect ViewBox => new(Size);

    public override XSize Size => _size;

    public override double PointWidth => Size.Width;

    public override double PointHeight => Size.Height;

    public override int PixelWidth => (int)Size.Width;

    public override int PixelHeight => (int)Size.Height;

    public override double HorizontalResolution => 72;

    public override double VerticalResolution => 72;

    public override XImageFormat Format => XImageFormat.Pdf;

    /// <summary>Kept for code that calls it: a form can be placed once its graphics is disposed.</summary>
    public void DrawingFinished()
    {
    }

    internal override void Draw(CoreDrawing.PdfGraphics graphics, PdfDocument document, double x, double y, double width, double height)
    {
        if (!ReferenceEquals(document, Document)) throw new InvalidOperationException("The form was created for another document.");
        graphics.DrawForm(Form, x, y, width, height);
    }
}

/// <summary>The pages of a PDF file, drawn like images. <see cref="PageNumber"/> chooses the page.</summary>
public class XPdfForm : XForm
{
    private readonly Core.PdfDocument _source;

    // One form per page and target document, however often the page is placed.
    private readonly Dictionary<(PdfDocument Target, int Page), CoreDrawing.PdfForm> _forms = [];
    private int _pageNumber = 1;

    private XPdfForm(Core.PdfDocument source) => _source = source;

    /// <summary>Opens a PDF file; "file.pdf#3" starts at its third page.</summary>
    public static new XPdfForm FromFile(string path)
    {
        string file = ExtractPageNumber(path, out int page);
        XPdfForm form = Open(File.ReadAllBytes(file));
        if (page > 0) form.PageNumber = page;
        return form;
    }

    public static new XPdfForm FromStream(Stream stream)
    {
        Compat.ThrowIfNull(stream, nameof(stream));
        using var copy = new MemoryStream();
        if (stream.CanSeek) stream.Position = 0;
        stream.CopyTo(copy);
        return Open(copy.ToArray());
    }

    private static XPdfForm Open(byte[] data) => new(Pdf.IO.PdfReader.OpenCore(new MemoryStream(data), null));

    /// <summary>Splits "file.pdf#3" into the file and the page number, 0 without one.</summary>
    public static string ExtractPageNumber(string path, out int pageNumber)
    {
        Compat.ThrowIfNull(path, nameof(path));
        pageNumber = 0;
        int hash = path.LastIndexOf('#');
        if (hash <= 0 || !path.Substring(0, hash).EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) return path;
        string number = path.Substring(hash + 1);
        return int.TryParse(number, out pageNumber) ? path.Substring(0, hash) : path;
    }

    public int PageCount => _source.Pages.Count;

    /// <summary>The page shown, from 1.</summary>
    public int PageNumber
    {
        get => _pageNumber;
        set => _pageNumber = value >= 1 && value <= PageCount ? value : throw new ArgumentOutOfRangeException(nameof(value), value, $"The document has {PageCount} pages.");
    }

    /// <summary>The page shown, from 0.</summary>
    public int PageIndex
    {
        get => _pageNumber - 1;
        set => PageNumber = value + 1;
    }

    public override XSize Size
    {
        get
        {
            Core.PdfPage page = _source.Pages[PageIndex];
            Core.PdfRectangle box = page.CropBox;
            return page.Rotation % 180 == 0 ? new XSize(box.Width, box.Height) : new XSize(box.Height, box.Width);
        }
    }

    internal override void Draw(CoreDrawing.PdfGraphics graphics, PdfDocument document, double x, double y, double width, double height)
    {
        if (!_forms.TryGetValue((document, PageIndex), out CoreDrawing.PdfForm? form))
        {
            _forms[(document, PageIndex)] = form = CoreDrawing.PdfForm.FromPage(document.Core, _source.Pages[PageIndex]);
        }

        graphics.DrawForm(form, x, y, width, height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _source.Dispose();
        base.Dispose(disposing);
    }
}
