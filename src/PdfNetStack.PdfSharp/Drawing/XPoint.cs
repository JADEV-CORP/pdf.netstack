using CorePoint = PdfNetStack.Drawing.PdfPoint;

namespace PdfSharp.Drawing;

/// <summary>A point, in the unit of the surface it is used on.</summary>
public struct XPoint(double x, double y) : IEquatable<XPoint>, IFormattable
{
    public double X { readonly get; set; } = x;

    public double Y { readonly get; set; } = y;

    internal readonly CorePoint Core => new(X, Y);

    public static XPoint Parse(string source)
    {
        double[] v = Numbers.Parse(source, 2);
        return new XPoint(v[0], v[1]);
    }

    /// <summary>Reads points written as "x,y x,y x,y".</summary>
    public static XPoint[] ParsePoints(string value)
    {
        double[] v = Numbers.ParseAll(value);
        if (v.Length % 2 != 0) throw new FormatException($"Points come in pairs of numbers: '{value}'.");
        return [.. Enumerable.Range(0, v.Length / 2).Select(i => new XPoint(v[2 * i], v[2 * i + 1]))];
    }

    public void Offset(double dx, double dy)
    {
        X += dx;
        Y += dy;
    }

    public static XPoint Add(XPoint point, XVector vector) => point + vector;

    public static XPoint Subtract(XPoint point, XVector vector) => point - vector;

    public static XVector Subtract(XPoint point1, XPoint point2) => point1 - point2;

    public static XPoint Multiply(XPoint point, XMatrix matrix) => matrix.Transform(point);

    public static XPoint operator +(XPoint point, XVector vector) => new(point.X + vector.X, point.Y + vector.Y);

    public static XPoint operator +(XPoint point, XSize size) => new(point.X + size.Width, point.Y + size.Height);

    public static XPoint operator -(XPoint point, XVector vector) => new(point.X - vector.X, point.Y - vector.Y);

    public static XPoint operator -(XPoint point, XSize size) => new(point.X - size.Width, point.Y - size.Height);

    public static XVector operator -(XPoint point1, XPoint point2) => new(point1.X - point2.X, point1.Y - point2.Y);

    public static XPoint operator *(XPoint point, XMatrix matrix) => matrix.Transform(point);

    public static XPoint operator *(XPoint point, double value) => new(point.X * value, point.Y * value);

    public static XPoint operator *(double value, XPoint point) => point * value;

    public static explicit operator XSize(XPoint point) => new(Math.Abs(point.X), Math.Abs(point.Y));

    public static explicit operator XVector(XPoint point) => new(point.X, point.Y);

    public static bool operator ==(XPoint left, XPoint right) => left.Equals(right);

    public static bool operator !=(XPoint left, XPoint right) => !left.Equals(right);

    public static bool Equals(XPoint point1, XPoint point2) => point1.Equals(point2);

    public readonly bool Equals(XPoint other) => X.Equals(other.X) && Y.Equals(other.Y);

    public override readonly bool Equals(object? obj) => obj is XPoint p && Equals(p);

    public override readonly int GetHashCode() => (X, Y).GetHashCode();

    public override readonly string ToString() => ToString(null);

    public readonly string ToString(IFormatProvider? provider) => Numbers.Format(provider, X, Y);

    readonly string IFormattable.ToString(string? format, IFormatProvider? provider) => ToString(provider);
}
