using System.Globalization;

namespace PdfSharp.Drawing;

/// <summary>A length that remembers the unit it was given in. Converts to and from a number of points.</summary>
public struct XUnit : IEquatable<XUnit>, IComparable<XUnit>, IComparable, IFormattable
{
    private static readonly double[] PointsPerUnit = [1, 72, 72 / 25.4, 72 / 2.54, 72.0 / 96];
    private static readonly string[] Suffixes = ["pt", "in", "mm", "cm", "pu"];

    public XUnit(double point)
        : this(point, XGraphicsUnit.Point)
    {
    }

    public XUnit(double value, XGraphicsUnit type)
    {
        if (type is < XGraphicsUnit.Point or > XGraphicsUnit.Presentation) throw new ArgumentOutOfRangeException(nameof(type));
        Value = value;
        Type = type;
    }

    /// <summary>The number, in <see cref="Type"/>.</summary>
    public double Value { get; private set; }

    public XGraphicsUnit Type { get; private set; }

    internal static double PointsPer(XGraphicsUnit unit) => PointsPerUnit[(int)unit];

    private readonly double In(XGraphicsUnit unit) => unit == Type ? Value : Value * PointsPer(Type) / PointsPer(unit);

    public void ConvertType(XGraphicsUnit type) => this = new XUnit(In(type), type);

    public static XUnit Parse(string value) => value;

    /// <summary>Reads "12", "12pt", "2.5cm", "10 mm", "1in" or "96pu"; a comma works as the decimal separator too.</summary>
    public static implicit operator XUnit(string value)
    {
        Compat.ThrowIfNull(value, nameof(value));
        string text = value.Trim();
        int end = text.Length;
        while (end > 0 && char.IsLetter(text[end - 1])) end--;
        int type = end == text.Length ? 0 : Array.IndexOf(Suffixes, text.Substring(end).ToLowerInvariant());
        string number = text.Substring(0, end).Trim().Replace(',', '.');
        if (type < 0 || !double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
        {
            throw new ArgumentException($"'{value}' is not a length such as 12pt, 2.5cm, 10mm or 1in.", nameof(value));
        }

        return new XUnit(parsed, (XGraphicsUnit)type);
    }

    public override readonly string ToString() => ToString(CultureInfo.InvariantCulture);

    public readonly string ToString(IFormatProvider? provider) =>
        Value.ToString(provider ?? CultureInfo.InvariantCulture) + Suffixes[(int)Type];

    readonly string IFormattable.ToString(string? format, IFormatProvider? provider) =>
        Value.ToString(format, provider ?? CultureInfo.InvariantCulture) + Suffixes[(int)Type];

    public double Point
    {
        readonly get => In(XGraphicsUnit.Point);
        set => this = new XUnit(value, XGraphicsUnit.Point);
    }

    public double Inch
    {
        readonly get => In(XGraphicsUnit.Inch);
        set => this = new XUnit(value, XGraphicsUnit.Inch);
    }

    public double Millimeter
    {
        readonly get => In(XGraphicsUnit.Millimeter);
        set => this = new XUnit(value, XGraphicsUnit.Millimeter);
    }

    public double Centimeter
    {
        readonly get => In(XGraphicsUnit.Centimeter);
        set => this = new XUnit(value, XGraphicsUnit.Centimeter);
    }

    public double Presentation
    {
        readonly get => In(XGraphicsUnit.Presentation);
        set => this = new XUnit(value, XGraphicsUnit.Presentation);
    }

    public static XUnit FromPoint(double value) => new(value, XGraphicsUnit.Point);

    public static XUnit FromInch(double value) => new(value, XGraphicsUnit.Inch);

    public static XUnit FromMillimeter(double value) => new(value, XGraphicsUnit.Millimeter);

    public static XUnit FromCentimeter(double value) => new(value, XGraphicsUnit.Centimeter);

    public static XUnit FromPresentation(double value) => new(value, XGraphicsUnit.Presentation);

    public static implicit operator XUnit(int value) => new(value);

    public static implicit operator XUnit(double value) => new(value);

    public static implicit operator double(XUnit value) => value.Point;

    public static XUnit operator -(XUnit value) => new XUnit(-value.Value, value.Type);

    public static XUnit operator +(XUnit left, XUnit right) => new XUnit(left.Value + right.In(left.Type), left.Type);

    public static XUnit operator +(XUnit left, string right) => left + (XUnit)right;

    public static XUnit operator -(XUnit left, XUnit right) => new XUnit(left.Value - right.In(left.Type), left.Type);

    public static XUnit operator -(XUnit left, string right) => left - (XUnit)right;

    public static XUnit operator *(XUnit left, double right) => new XUnit(left.Value * right, left.Type);

    public static XUnit operator /(XUnit left, double right) => new XUnit(left.Value / right, left.Type);

    public static bool operator >(XUnit left, XUnit right) => left.CompareTo(right) > 0;

    public static bool operator >=(XUnit left, XUnit right) => left.CompareTo(right) >= 0;

    public static bool operator <(XUnit left, XUnit right) => left.CompareTo(right) < 0;

    public static bool operator <=(XUnit left, XUnit right) => left.CompareTo(right) <= 0;

    public static bool operator ==(XUnit left, XUnit right) => left.Equals(right);

    public static bool operator !=(XUnit left, XUnit right) => !left.Equals(right);

    public readonly int CompareTo(XUnit other) => Point.CompareTo(other.Point);

    public readonly int CompareTo(object? obj) => obj is null ? 1 : CompareTo((XUnit)obj);

    /// <summary>True when both are the same length, up to rounding between units.</summary>
    public readonly bool IsSameValue(XUnit other) => Math.Abs(Point - other.Point) <= 1e-7;

    public readonly bool Equals(XUnit other) => Type == other.Type && Value.Equals(other.Value);

    public override readonly bool Equals(object? obj) => obj is XUnit unit && Equals(unit);

    public override readonly int GetHashCode() => (Value, Type).GetHashCode();
}
