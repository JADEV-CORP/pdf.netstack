using PdfSharp.Drawing;

namespace PdfSharp.Pdf;

/// <summary>
/// A rectangle of a page in PDF coordinates: points from the bottom left corner, y up. Convert from
/// drawing coordinates with <see cref="XGraphics.Transformer"/>.
/// </summary>
public sealed class PdfRectangle : PdfItem
{
    public PdfRectangle()
    {
    }

    internal PdfRectangle(double x1, double y1, double x2, double y2) => (X1, Y1, X2, Y2) = (x1, y1, x2, y2);

    public PdfRectangle(XPoint pt1, XPoint pt2)
        : this(pt1.X, pt1.Y, pt2.X, pt2.Y)
    {
    }

    public PdfRectangle(XPoint pt, XSize size)
        : this(pt.X, pt.Y, pt.X + size.Width, pt.Y + size.Height)
    {
    }

    /// <summary>The rectangle from X, Y to X + Width, Y + Height.</summary>
    public PdfRectangle(XRect rect)
        : this(rect.X, rect.Y, rect.X + rect.Width, rect.Y + rect.Height)
    {
    }

    internal PdfRectangle(Core.PdfRectangle core)
        : this(core.Left, core.Bottom, core.Right, core.Top)
    {
    }

    public static PdfRectangle Empty => new();

    public bool IsEmpty => X1 == 0 && Y1 == 0 && X2 == 0 && Y2 == 0;

    public bool IsZero => IsEmpty;

    public double X1 { get; }

    public double Y1 { get; }

    public double X2 { get; }

    public double Y2 { get; }

    public double Width => X2 - X1;

    public double Height => Y2 - Y1;

    public XPoint Location => new(X1, Y1);

    public XSize Size => new(Math.Abs(Width), Math.Abs(Height));

    internal Core.PdfRectangle Core => new(Math.Min(X1, X2), Math.Min(Y1, Y2), Math.Max(X1, X2), Math.Max(Y1, Y2));

    public bool Contains(XPoint pt) => Contains(pt.X, pt.Y);

    public bool Contains(double x, double y) => X1 <= x && x <= X2 && Y1 <= y && y <= Y2;

    public bool Contains(XRect rect) => Contains(rect.X, rect.Y) && Contains(rect.X + rect.Width, rect.Y + rect.Height);

    public bool Contains(PdfRectangle rect) => rect is not null && Contains(rect.X1, rect.Y1) && Contains(rect.X2, rect.Y2);

    public XRect ToXRect() => new(X1, Y1, Width, Height);

    internal override CoreObjects.PdfObject ToCore(PdfDocument? document) => CoreObjects.PdfArray.Of(X1, Y1, X2, Y2);

    public static bool operator ==(PdfRectangle? left, PdfRectangle? right) => left is null ? right is null : left.Equals(right);

    public static bool operator !=(PdfRectangle? left, PdfRectangle? right) => !(left == right);

    public override bool Equals(object? obj) => obj is PdfRectangle r && X1 == r.X1 && Y1 == r.Y1 && X2 == r.X2 && Y2 == r.Y2;

    public override int GetHashCode() => (X1, Y1, X2, Y2).GetHashCode();

    public override string ToString() => $"[{Numbers.Format(null, X1, Y1, X2, Y2).Replace(',', ' ')}]";
}
