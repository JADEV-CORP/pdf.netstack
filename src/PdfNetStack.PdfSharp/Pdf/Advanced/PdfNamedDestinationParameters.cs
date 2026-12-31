using PdfSharp.Drawing;

namespace PdfSharp.Pdf.Advanced;

/// <summary>What a named destination shows of its page.</summary>
public sealed class PdfNamedDestinationParameters
{
    private readonly string _type;
    private readonly double?[] _view;

    private PdfNamedDestinationParameters(string type, params double?[] view) => (_type, _view) = (type, view);

    /// <summary>Goes to the page and leaves position and zoom as they are.</summary>
    public static PdfNamedDestinationParameters CreateUnchangedPosition() => CreatePosition(null, null);

    public static PdfNamedDestinationParameters CreateVerticalPosition(double? top, double? zoom = null) => CreatePosition(null, top, zoom);

    /// <summary>The point at the top left of the window, in page coordinates.</summary>
    public static PdfNamedDestinationParameters CreatePosition(XPoint position, double? zoom = null) => new("XYZ", position.X, position.Y, zoom);

    public static PdfNamedDestinationParameters CreatePosition(double? left, double? top, double? zoom = null) => new("XYZ", left, top, zoom);

    public static PdfNamedDestinationParameters CreateFit() => new("Fit");

    public static PdfNamedDestinationParameters CreateFitHorizontally(double? top) => new("FitH", top);

    public static PdfNamedDestinationParameters CreateFitVertically(double? left) => new("FitV", left);

    public static PdfNamedDestinationParameters CreateFitRectangle(double left, double top, double right, double bottom) => new("FitR", left, bottom, right, top);

    public static PdfNamedDestinationParameters CreateFitRectangle(XPoint point1, XPoint point2) => CreateFitRectangle(new XRect(point1, point2));

    public static PdfNamedDestinationParameters CreateFitRectangle(XRect rect) => CreateFitRectangle(rect.Left, rect.Y + rect.Height, rect.Right, rect.Y);

    public static PdfNamedDestinationParameters CreateFitBoundingBox() => new("FitB");

    public static PdfNamedDestinationParameters CreateFitBoundingBoxHorizontally(double? top) => new("FitBH", top);

    public static PdfNamedDestinationParameters CreateFitBoundingBoxVertically(double? left) => new("FitBV", left);

    internal CoreObjects.PdfArray ToCore(Core.PdfPage page) => CoreObjects.PdfArray.Of(
        [new CoreObjects.PdfReference(page.Number, 0), new CoreObjects.PdfName(_type), .. _view.Select(v => v is { } n ? CoreObjects.PdfNumber.FromDouble(n) : (CoreObjects.PdfObject)CoreObjects.PdfNull.Instance)]);
}
