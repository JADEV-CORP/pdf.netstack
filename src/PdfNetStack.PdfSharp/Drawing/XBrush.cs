using CoreBrush = PdfNetStack.Drawing.PdfBrush;
using CorePoint = PdfNetStack.Drawing.PdfPoint;

namespace PdfSharp.Drawing;

/// <summary>How shapes and text are filled.</summary>
public abstract class XBrush
{
    private protected XBrush()
    {
    }

    internal abstract CoreBrush ToCore(Pdf.PdfColorMode mode);
}

/// <summary>Fills with one color.</summary>
public sealed class XSolidBrush : XBrush
{
    private readonly bool _shared;
    private XColor _color;

    public XSolidBrush()
        : this(XColors.Transparent)
    {
    }

    public XSolidBrush(XColor color) => _color = color;

    public XSolidBrush(XSolidBrush brush)
    {
        Compat.ThrowIfNull(brush, nameof(brush));
        _color = brush._color;
    }

    internal XSolidBrush(XColor color, bool shared)
        : this(color) => _shared = shared;

    public XColor Color
    {
        get => _color;
        set => _color = _shared ? throw new InvalidOperationException("The brushes of XBrushes are shared. Create a new XSolidBrush instead.") : value;
    }

    internal override CoreBrush ToCore(Pdf.PdfColorMode mode) => new CoreDrawing.PdfSolidBrush(_color.ToCore(mode));
}

/// <summary>Base of the gradients: two colors, and a transform of the line or circles they run along.</summary>
public abstract class XGradientBrush : XBrush
{
    private protected XGradientBrush(XColor color1, XColor color2)
    {
        Color1 = color1;
        Color2 = color2;
    }

    private protected XColor Color1 { get; }

    private protected XColor Color2 { get; }

    /// <summary>Whether the first color continues before the start.</summary>
    public bool ExtendLeft { get; set; }

    /// <summary>Whether the last color continues past the end.</summary>
    public bool ExtendRight { get; set; }

    public XMatrix Transform { get; set; }

    public void TranslateTransform(double dx, double dy) => TranslateTransform(dx, dy, XMatrixOrder.Prepend);

    public void TranslateTransform(double dx, double dy, XMatrixOrder order) => MultiplyTransform(XMatrix.Translation(dx, dy), order);

    public void ScaleTransform(double sx, double sy) => ScaleTransform(sx, sy, XMatrixOrder.Prepend);

    public void ScaleTransform(double sx, double sy, XMatrixOrder order) => MultiplyTransform(XMatrix.Scaling(sx, sy), order);

    public void RotateTransform(double angle) => RotateTransform(angle, XMatrixOrder.Prepend);

    public void RotateTransform(double angle, XMatrixOrder order) => MultiplyTransform(XMatrix.Rotation(angle), order);

    public void MultiplyTransform(XMatrix matrix) => MultiplyTransform(matrix, XMatrixOrder.Prepend);

    public void MultiplyTransform(XMatrix matrix, XMatrixOrder order) =>
        Transform = order == XMatrixOrder.Append ? Transform * matrix : matrix * Transform;

    public void ResetTransform() => Transform = XMatrix.Identity;

    private protected CorePoint Map(XPoint point) => Transform.Transform(point).Core;

    private protected CoreDrawing.PdfGradientStop[] Stops(Pdf.PdfColorMode mode) => [new(0, Color1.ToCore(mode)), new(1, Color2.ToCore(mode))];
}

/// <summary>Fills along a line from one color to another.</summary>
public sealed class XLinearGradientBrush : XGradientBrush
{
    private readonly XPoint _start, _end;

    public XLinearGradientBrush(XPoint point1, XPoint point2, XColor color1, XColor color2)
        : base(color1, color2) => (_start, _end) = (point1, point2);

    public XLinearGradientBrush(XRect rect, XColor color1, XColor color2, XLinearGradientMode linearGradientMode)
        : base(color1, color2)
    {
        (_start, _end) = linearGradientMode switch
        {
            XLinearGradientMode.Horizontal => (rect.TopLeft, rect.TopRight),
            XLinearGradientMode.Vertical => (rect.TopLeft, rect.BottomLeft),
            XLinearGradientMode.ForwardDiagonal => (rect.TopLeft, rect.BottomRight),
            XLinearGradientMode.BackwardDiagonal => (rect.TopRight, rect.BottomLeft),
            _ => throw new ArgumentOutOfRangeException(nameof(linearGradientMode)),
        };
    }

    internal override CoreBrush ToCore(Pdf.PdfColorMode mode) =>
        new CoreDrawing.PdfLinearGradientBrush(Map(_start), Map(_end), Stops(mode), ExtendLeft || ExtendRight);
}

/// <summary>Fills between two circles from one color to another.</summary>
public sealed class XRadialGradientBrush : XGradientBrush
{
    private readonly XPoint _center1, _center2;

    public XRadialGradientBrush(XPoint center1, XPoint center2, double r1, double r2, XColor color1, XColor color2)
        : base(color1, color2)
    {
        (_center1, _center2) = (center1, center2);
        (InnerRadius, OuterRadius) = (r1, r2);
    }

    public XRadialGradientBrush(XPoint center, double r1, double r2, XColor color1, XColor color2)
        : this(center, center, r1, r2, color1, color2)
    {
    }

    public double InnerRadius { get; set; }

    public double OuterRadius { get; set; }

    internal override CoreBrush ToCore(Pdf.PdfColorMode mode)
    {
        // A circle stays a circle: the radii take the transform's mean scale.
        double scale = Math.Sqrt(Math.Abs(Transform.Determinant));
        return new CoreDrawing.PdfRadialGradientBrush(
            Map(_center1), InnerRadius * scale, Map(_center2), OuterRadius * scale, Stops(mode), ExtendLeft || ExtendRight);
    }
}
