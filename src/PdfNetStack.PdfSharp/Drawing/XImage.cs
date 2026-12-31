namespace PdfSharp.Drawing;

/// <summary>An image to draw: JPEG, PNG, GIF, BMP, TIFF, WebP, or a page of a PDF file.</summary>
public class XImage : IDisposable
{
    private readonly CoreDrawing.PdfImage? _image;

    private protected XImage()
    {
    }

    private XImage(CoreDrawing.PdfImage image) => _image = image;

    private CoreDrawing.PdfImage Image => _image ?? throw new InvalidOperationException("A form has no pixels.");

    public virtual int PixelWidth => Image.PixelWidth;

    public virtual int PixelHeight => Image.PixelHeight;

    /// <summary>Width in points at the image's resolution. Without one, a PNG pixel is a point.</summary>
    public virtual double PointWidth => PixelWidth * PointsPerPixel(HorizontalResolution);

    public virtual double PointHeight => PixelHeight * PointsPerPixel(VerticalResolution);

    public virtual double Width => PointWidth;

    public virtual double Height => PointHeight;

    public virtual XSize Size => new(PointWidth, PointHeight);

    /// <summary>Pixels per inch. An image that does not say is taken as 72 for a JPEG and 96 for the others.</summary>
    public virtual double HorizontalResolution => Image.HasResolution || !IsJpeg ? Image.HorizontalResolution : 72;

    public virtual double VerticalResolution => Image.HasResolution || !IsJpeg ? Image.VerticalResolution : 72;

    /// <summary>Kept for code that sets it: the viewer decides how it scales images.</summary>
    public bool Interpolate { get; set; } = true;

    public virtual XImageFormat Format => XImageFormat.Of(Image.Format);

    private bool IsJpeg => Image.Format == CoreDrawing.PdfImageFormat.Jpeg;

    private double PointsPerPixel(double resolution) => Image.HasResolution || IsJpeg ? 72 / resolution : 1;

    /// <summary>Loads an image file, or a PDF file as an <see cref="XPdfForm"/>; "file.pdf#3" names its third page.</summary>
    public static XImage FromFile(string path)
    {
        string file = XPdfForm.ExtractPageNumber(path, out _);
        byte[] data = File.ReadAllBytes(file);
        return IsPdf(data) ? XPdfForm.FromFile(path) : new XImage(Load(data));
    }

    public static XImage FromStream(Stream stream)
    {
        Compat.ThrowIfNull(stream, nameof(stream));
        using var copy = new MemoryStream();
        if (stream.CanSeek) stream.Position = 0;
        stream.CopyTo(copy);
        byte[] data = copy.ToArray();
        return IsPdf(data) ? XPdfForm.FromStream(new MemoryStream(data)) : new XImage(Load(data));
    }

    /// <summary>True when there is such a file, or PDF file when the path names a page.</summary>
    public static bool ExistsFile(string path) => File.Exists(XPdfForm.ExtractPageNumber(path, out _));

    private static bool IsPdf(byte[] data) => data.Length > 4 && data[0] == '%' && data[1] == 'P' && data[2] == 'D' && data[3] == 'F';

    private static CoreDrawing.PdfImage Load(byte[] data)
    {
        try
        {
            return CoreDrawing.PdfImage.Load(data);
        }
        catch (Exception e) when (e is Core.PdfException or NotSupportedException or FormatException)
        {
            throw new InvalidOperationException("Unsupported image format. " + e.Message, e);
        }
    }

    internal virtual void Draw(CoreDrawing.PdfGraphics graphics, Pdf.PdfDocument document, double x, double y, double width, double height) =>
        graphics.DrawImage(Image, x, y, width, height);

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
    }
}

/// <summary>The format an image was loaded from.</summary>
public sealed class XImageFormat
{
    private readonly string _name;

    private XImageFormat(string name) => _name = name;

    public static XImageFormat Png { get; } = new("PNG");

    public static XImageFormat Gif { get; } = new("GIF");

    public static XImageFormat Jpeg { get; } = new("JPEG");

    public static XImageFormat Tiff { get; } = new("TIFF");

    public static XImageFormat Pdf { get; } = new("PDF");

    public static XImageFormat Bmp { get; } = new("BMP");

    public static XImageFormat WebP { get; } = new("WebP");

    internal static XImageFormat Of(CoreDrawing.PdfImageFormat format) => format switch
    {
        CoreDrawing.PdfImageFormat.Jpeg => Jpeg,
        CoreDrawing.PdfImageFormat.Png => Png,
        CoreDrawing.PdfImageFormat.Gif => Gif,
        CoreDrawing.PdfImageFormat.Tiff => Tiff,
        CoreDrawing.PdfImageFormat.Bmp => Bmp,
        _ => WebP,
    };

    public override string ToString() => _name;
}
