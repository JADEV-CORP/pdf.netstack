using System.Globalization;

namespace PdfSharp.Drawing;

/// <summary>A length in points.</summary>
public struct XUnitPt(double point) : IEquatable<XUnitPt>, IComparable<XUnitPt>, IComparable, IFormattable
{
    /// <summary>The number of points.</summary>
    public double Value { readonly get; set; } = point;

    public static XUnitPt Zero => default;

    private readonly double In(XGraphicsUnit unit) => Value / XUnit.PointsPer(unit);

    /// <summary>Reads what <see cref="XUnit"/> reads.</summary>
    public static implicit operator XUnitPt(string value) => new(((XUnit)value).Point);

    public static implicit operator XUnitPt(XUnit value) => new(value.Point);

    public static implicit operator XUnit(XUnitPt value) => new(value.Value);

    public override readonly string ToString() => ToString(CultureInfo.InvariantCulture);

    public readonly string ToString(IFormatProvider? provider) => Value.ToString(provider ?? CultureInfo.InvariantCulture) + "pt";

    readonly string IFormattable.ToString(string? format, IFormatProvider? provider) =>
        Value.ToString(format, provider ?? CultureInfo.InvariantCulture) + "pt";

    public double Point
    {
        readonly get => In(XGraphicsUnit.Point);
        set => Value = value * XUnit.PointsPer(XGraphicsUnit.Point);
    }

    public double Inch
    {
        readonly get => In(XGraphicsUnit.Inch);
        set => Value = value * XUnit.PointsPer(XGraphicsUnit.Inch);
    }

    public double Millimeter
    {
        readonly get => In(XGraphicsUnit.Millimeter);
        set => Value = value * XUnit.PointsPer(XGraphicsUnit.Millimeter);
    }

    public double Centimeter
    {
        readonly get => In(XGraphicsUnit.Centimeter);
        set => Value = value * XUnit.PointsPer(XGraphicsUnit.Centimeter);
    }

    public double Presentation
    {
        readonly get => In(XGraphicsUnit.Presentation);
        set => Value = value * XUnit.PointsPer(XGraphicsUnit.Presentation);
    }

    public static XUnitPt FromPoint(double value) => new(value * XUnit.PointsPer(XGraphicsUnit.Point));

    public static XUnitPt FromInch(double value) => new(value * XUnit.PointsPer(XGraphicsUnit.Inch));

    public static XUnitPt FromMillimeter(double value) => new(value * XUnit.PointsPer(XGraphicsUnit.Millimeter));

    public static XUnitPt FromCentimeter(double value) => new(value * XUnit.PointsPer(XGraphicsUnit.Centimeter));

    public static XUnitPt FromPresentation(double value) => new(value * XUnit.PointsPer(XGraphicsUnit.Presentation));

    public static implicit operator XUnitPt(int value) => new(value);

    public static implicit operator XUnitPt(double value) => new(value);

    public static implicit operator double(XUnitPt value) => value.Point;

    public static XUnitPt operator -(XUnitPt value) => new(-value.Value);

    public static XUnitPt operator +(XUnitPt left, XUnitPt right) => new(left.Value + right.Value);

    public static XUnitPt operator +(XUnitPt left, string right) => left + (XUnitPt)right;

    public static XUnitPt operator -(XUnitPt left, XUnitPt right) => new(left.Value - right.Value);

    public static XUnitPt operator -(XUnitPt left, string right) => left - (XUnitPt)right;

    public static XUnitPt operator *(XUnitPt left, double right) => new(left.Value * right);

    public static XUnitPt operator /(XUnitPt left, double right) => new(left.Value / right);

    public static bool operator >(XUnitPt left, XUnitPt right) => left.CompareTo(right) > 0;

    public static bool operator >=(XUnitPt left, XUnitPt right) => left.CompareTo(right) >= 0;

    public static bool operator <(XUnitPt left, XUnitPt right) => left.CompareTo(right) < 0;

    public static bool operator <=(XUnitPt left, XUnitPt right) => left.CompareTo(right) <= 0;

    public static bool operator ==(XUnitPt left, XUnitPt right) => left.Equals(right);

    public static bool operator !=(XUnitPt left, XUnitPt right) => !left.Equals(right);

    public readonly int CompareTo(XUnitPt other) => Point.CompareTo(other.Point);

    public readonly int CompareTo(object? obj) => obj is null ? 1 : CompareTo((XUnitPt)obj);

    /// <summary>True when both are the same length, up to rounding between units.</summary>
    public readonly bool IsSameValue(XUnitPt other) => Math.Abs(Point - other.Point) <= 1e-7;

    public readonly bool Equals(XUnitPt other) => Value.Equals(other.Value);

    public override readonly bool Equals(object? obj) => obj is XUnitPt unit && Equals(unit);

    public override readonly int GetHashCode() => Value.GetHashCode();
}
