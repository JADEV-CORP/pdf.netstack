using CoreMatrix = PdfNetStack.Drawing.PdfMatrix;

namespace PdfSharp.Drawing;

/// <summary>An affine transform of row vectors: x' = x M11 + y M21 + OffsetX, y' = x M12 + y M22 + OffsetY.</summary>
public struct XMatrix : IEquatable<XMatrix>, IFormattable
{
    // default(XMatrix) is the identity, so the diagonal counts only once a value has been set.
    private bool _set;
    private double _m11, _m22;

    public XMatrix(double m11, double m12, double m21, double m22, double offsetX, double offsetY)
    {
        _set = true;
        _m11 = m11;
        M12 = m12;
        M21 = m21;
        _m22 = m22;
        OffsetX = offsetX;
        OffsetY = offsetY;
    }

    public static XMatrix Identity => default;

    public readonly bool IsIdentity => Equals(default);

    public readonly double Determinant => M11 * M22 - M12 * M21;

    public readonly bool HasInverse => Math.Abs(Determinant) > 1e-15;

    public double M11
    {
        readonly get => _set ? _m11 : 1;
        set => this = new XMatrix(value, M12, M21, M22, OffsetX, OffsetY);
    }

    public double M12 { readonly get; set; }

    public double M21 { readonly get; set; }

    public double M22
    {
        readonly get => _set ? _m22 : 1;
        set => this = new XMatrix(M11, M12, M21, value, OffsetX, OffsetY);
    }

    public double OffsetX { readonly get; set; }

    public double OffsetY { readonly get; set; }

    internal readonly CoreMatrix Core => new(M11, M12, M21, M22, OffsetX, OffsetY);

    public static XMatrix Parse(string source)
    {
        double[] v = Numbers.Parse(source, 6);
        return new XMatrix(v[0], v[1], v[2], v[3], v[4], v[5]);
    }

    public void SetIdentity() => this = default;

    public readonly double[] GetElements() => [M11, M12, M21, M22, OffsetX, OffsetY];

    /// <summary>The transform that applies <paramref name="trans1"/> first.</summary>
    public static XMatrix Multiply(XMatrix trans1, XMatrix trans2) => trans1 * trans2;

    public void Append(XMatrix matrix) => this *= matrix;

    public void Prepend(XMatrix matrix) => this = matrix * this;

    public void Multiply(XMatrix matrix) => Append(matrix);

    public void MultiplyPrepend(XMatrix matrix) => Prepend(matrix);

    public void Multiply(XMatrix matrix, XMatrixOrder order) => this = order == XMatrixOrder.Append ? this * matrix : matrix * this;

    public void Translate(double offsetX, double offsetY) => TranslateAppend(offsetX, offsetY);

    public void TranslateAppend(double offsetX, double offsetY) => Append(Translation(offsetX, offsetY));

    public void TranslatePrepend(double offsetX, double offsetY) => Prepend(Translation(offsetX, offsetY));

    public void Translate(double offsetX, double offsetY, XMatrixOrder order) => Multiply(Translation(offsetX, offsetY), order);

    public void Scale(double scaleX, double scaleY) => ScaleAppend(scaleX, scaleY);

    public void ScaleAppend(double scaleX, double scaleY) => Append(Scaling(scaleX, scaleY));

    public void ScalePrepend(double scaleX, double scaleY) => Prepend(Scaling(scaleX, scaleY));

    public void Scale(double scaleX, double scaleY, XMatrixOrder order) => Multiply(Scaling(scaleX, scaleY), order);

    public void Scale(double scaleXY) => ScaleAppend(scaleXY);

    public void ScaleAppend(double scaleXY) => ScaleAppend(scaleXY, scaleXY);

    public void ScalePrepend(double scaleXY) => ScalePrepend(scaleXY, scaleXY);

    public void Scale(double scaleXY, XMatrixOrder order) => Scale(scaleXY, scaleXY, order);

    public void ScaleAt(double scaleX, double scaleY, double centerX, double centerY) => ScaleAtAppend(scaleX, scaleY, centerX, centerY);

    public void ScaleAtAppend(double scaleX, double scaleY, double centerX, double centerY) => Append(About(Scaling(scaleX, scaleY), centerX, centerY));

    public void ScaleAtPrepend(double scaleX, double scaleY, double centerX, double centerY) => Prepend(About(Scaling(scaleX, scaleY), centerX, centerY));

    public void Rotate(double angle) => RotateAppend(angle);

    public void RotateAppend(double angle) => Append(Rotation(angle));

    public void RotatePrepend(double angle) => Prepend(Rotation(angle));

    public void Rotate(double angle, XMatrixOrder order) => Multiply(Rotation(angle), order);

    public void RotateAt(double angle, double centerX, double centerY) => RotateAtAppend(angle, centerX, centerY);

    public void RotateAtAppend(double angle, double centerX, double centerY) => Append(About(Rotation(angle), centerX, centerY));

    public void RotateAtPrepend(double angle, double centerX, double centerY) => Prepend(About(Rotation(angle), centerX, centerY));

    public void RotateAt(double angle, XPoint point) => RotateAtAppend(angle, point);

    public void RotateAtAppend(double angle, XPoint point) => RotateAtAppend(angle, point.X, point.Y);

    public void RotateAtPrepend(double angle, XPoint point) => RotateAtPrepend(angle, point.X, point.Y);

    public void RotateAt(double angle, XPoint point, XMatrixOrder order) => Multiply(About(Rotation(angle), point.X, point.Y), order);

    public void Shear(double shearX, double shearY) => ShearAppend(shearX, shearY);

    public void ShearAppend(double shearX, double shearY) => Append(Shearing(shearX, shearY));

    public void ShearPrepend(double shearX, double shearY) => Prepend(Shearing(shearX, shearY));

    public void Shear(double shearX, double shearY, XMatrixOrder order) => Multiply(Shearing(shearX, shearY), order);

    public void Skew(double skewX, double skewY) => SkewAppend(skewX, skewY);

    public void SkewAppend(double skewX, double skewY) => Append(Skewing(skewX, skewY));

    public void SkewPrepend(double skewX, double skewY) => Prepend(Skewing(skewX, skewY));

    public readonly XPoint Transform(XPoint point) =>
        new(point.X * M11 + point.Y * M21 + OffsetX, point.X * M12 + point.Y * M22 + OffsetY);

    /// <summary>Transforms the points in place.</summary>
    public readonly void Transform(XPoint[] points)
    {
        Compat.ThrowIfNull(points, nameof(points));
        for (int i = 0; i < points.Length; i++) points[i] = Transform(points[i]);
    }

    public readonly void TransformPoints(XPoint[] points) => Transform(points);

    /// <summary>Transforms a displacement: the offsets do not apply.</summary>
    public readonly XVector Transform(XVector vector) => new(vector.X * M11 + vector.Y * M21, vector.X * M12 + vector.Y * M22);

    public readonly void Transform(XVector[] vectors)
    {
        Compat.ThrowIfNull(vectors, nameof(vectors));
        for (int i = 0; i < vectors.Length; i++) vectors[i] = Transform(vectors[i]);
    }

    public void Invert()
    {
        double d = Determinant;
        if (!HasInverse) throw new InvalidOperationException("The matrix has no inverse.");
        this = new XMatrix(M22 / d, -M12 / d, -M21 / d, M11 / d, (M21 * OffsetY - OffsetX * M22) / d, (OffsetX * M12 - M11 * OffsetY) / d);
    }

    internal static XMatrix Translation(double x, double y) => new(1, 0, 0, 1, x, y);

    internal static XMatrix Scaling(double x, double y) => new(x, 0, 0, y, 0, 0);

    internal static XMatrix Rotation(double degrees)
    {
        double angle = degrees % 360 * Math.PI / 180;
        double sin = Math.Sin(angle), cos = Math.Cos(angle);
        return new XMatrix(cos, sin, -sin, cos, 0, 0);
    }

    internal static XMatrix Shearing(double x, double y) => new(1, y, x, 1, 0, 0);

    internal static XMatrix Skewing(double degreesX, double degreesY) =>
        Shearing(Math.Tan(degreesX % 360 * Math.PI / 180), Math.Tan(degreesY % 360 * Math.PI / 180));

    internal static XMatrix About(XMatrix matrix, double x, double y) => Translation(-x, -y) * matrix * Translation(x, y);

    public static XMatrix operator *(XMatrix trans1, XMatrix trans2) => new(
        trans1.M11 * trans2.M11 + trans1.M12 * trans2.M21,
        trans1.M11 * trans2.M12 + trans1.M12 * trans2.M22,
        trans1.M21 * trans2.M11 + trans1.M22 * trans2.M21,
        trans1.M21 * trans2.M12 + trans1.M22 * trans2.M22,
        trans1.OffsetX * trans2.M11 + trans1.OffsetY * trans2.M21 + trans2.OffsetX,
        trans1.OffsetX * trans2.M12 + trans1.OffsetY * trans2.M22 + trans2.OffsetY);

    public static bool operator ==(XMatrix left, XMatrix right) => left.Equals(right);

    public static bool operator !=(XMatrix left, XMatrix right) => !left.Equals(right);

    public static bool Equals(XMatrix matrix1, XMatrix matrix2) => matrix1.Equals(matrix2);

    public readonly bool Equals(XMatrix other) =>
        M11.Equals(other.M11) && M12.Equals(other.M12) && M21.Equals(other.M21) && M22.Equals(other.M22)
        && OffsetX.Equals(other.OffsetX) && OffsetY.Equals(other.OffsetY);

    public override readonly bool Equals(object? obj) => obj is XMatrix m && Equals(m);

    public override readonly int GetHashCode() => (M11, M12, M21, M22, OffsetX, OffsetY).GetHashCode();

    public override readonly string ToString() => ToString(null);

    public readonly string ToString(IFormatProvider? provider) => IsIdentity ? "Identity" : Numbers.Format(provider, GetElements());

    readonly string IFormattable.ToString(string? format, IFormatProvider? provider) => ToString(provider);
}
