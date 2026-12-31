namespace PdfSharp.Drawing;

/// <summary>A displacement between two points.</summary>
public struct XVector(double x, double y) : IEquatable<XVector>, IFormattable
{
    public double X { readonly get; set; } = x;

    public double Y { readonly get; set; } = y;

    public readonly double Length => Math.Sqrt(LengthSquared);

    public readonly double LengthSquared => X * X + Y * Y;

    public static XVector Parse(string source)
    {
        double[] v = Numbers.Parse(source, 2);
        return new XVector(v[0], v[1]);
    }

    public void Normalize() => this /= Length;

    public void Negate() => this = -this;

    public static double CrossProduct(XVector vector1, XVector vector2) => vector1.X * vector2.Y - vector1.Y * vector2.X;

    public static double Determinant(XVector vector1, XVector vector2) => CrossProduct(vector1, vector2);

    /// <summary>The angle from one vector to the other in degrees, -180 to 180.</summary>
    public static double AngleBetween(XVector vector1, XVector vector2) =>
        Math.Atan2(CrossProduct(vector1, vector2), vector1 * vector2) * 180 / Math.PI;

    public static XVector Add(XVector vector1, XVector vector2) => vector1 + vector2;

    public static XPoint Add(XVector vector, XPoint point) => point + vector;

    public static XVector Subtract(XVector vector1, XVector vector2) => vector1 - vector2;

    public static XVector Multiply(XVector vector, double scalar) => vector * scalar;

    public static XVector Multiply(double scalar, XVector vector) => vector * scalar;

    public static XVector Multiply(XVector vector, XMatrix matrix) => matrix.Transform(vector);

    public static double Multiply(XVector vector1, XVector vector2) => vector1 * vector2;

    public static XVector Divide(XVector vector, double scalar) => vector / scalar;

    public static XVector operator -(XVector vector) => new(-vector.X, -vector.Y);

    public static XVector operator +(XVector vector1, XVector vector2) => new(vector1.X + vector2.X, vector1.Y + vector2.Y);

    public static XPoint operator +(XVector vector, XPoint point) => point + vector;

    public static XVector operator -(XVector vector1, XVector vector2) => new(vector1.X - vector2.X, vector1.Y - vector2.Y);

    public static XVector operator *(XVector vector, double scalar) => new(vector.X * scalar, vector.Y * scalar);

    public static XVector operator *(double scalar, XVector vector) => vector * scalar;

    public static XVector operator /(XVector vector, double scalar) => vector * (1 / scalar);

    public static XVector operator *(XVector vector, XMatrix matrix) => matrix.Transform(vector);

    public static double operator *(XVector vector1, XVector vector2) => vector1.X * vector2.X + vector1.Y * vector2.Y;

    public static explicit operator XSize(XVector vector) => new(Math.Abs(vector.X), Math.Abs(vector.Y));

    public static explicit operator XPoint(XVector vector) => new(vector.X, vector.Y);

    public static bool operator ==(XVector left, XVector right) => left.Equals(right);

    public static bool operator !=(XVector left, XVector right) => !left.Equals(right);

    public static bool Equals(XVector vector1, XVector vector2) => vector1.Equals(vector2);

    public readonly bool Equals(XVector other) => X.Equals(other.X) && Y.Equals(other.Y);

    public override readonly bool Equals(object? obj) => obj is XVector v && Equals(v);

    public override readonly int GetHashCode() => (X, Y).GetHashCode();

    public override readonly string ToString() => ToString(null);

    public readonly string ToString(IFormatProvider? provider) => Numbers.Format(provider, X, Y);

    readonly string IFormattable.ToString(string? format, IFormatProvider? provider) => ToString(provider);
}
