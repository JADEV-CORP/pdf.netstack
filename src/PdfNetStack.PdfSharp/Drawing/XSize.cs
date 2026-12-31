namespace PdfSharp.Drawing;

/// <summary>A width and a height.</summary>
public struct XSize : IEquatable<XSize>, IFormattable
{
    private double _width;
    private double _height;

    public XSize(double width, double height)
    {
        if (width < 0 || height < 0) throw new ArgumentException("Width and height cannot be negative.");
        _width = width;
        _height = height;
    }

    /// <summary>The size of nothing, which is not the size 0 by 0.</summary>
    public static XSize Empty { get; } = new() { _width = double.NegativeInfinity, _height = double.NegativeInfinity };

    public readonly bool IsEmpty => _width < 0;

    public double Width
    {
        readonly get => _width;
        set => _width = value >= 0 ? value : throw new ArgumentException("Width cannot be negative.", nameof(value));
    }

    public double Height
    {
        readonly get => _height;
        set => _height = value >= 0 ? value : throw new ArgumentException("Height cannot be negative.", nameof(value));
    }

    public static XSize Parse(string source)
    {
        double[] v = Numbers.Parse(source, 2);
        return new XSize(v[0], v[1]);
    }

    public readonly XPoint ToXPoint() => new(_width, _height);

    public readonly XVector ToXVector() => new(_width, _height);

    public static explicit operator XVector(XSize size) => size.ToXVector();

    public static explicit operator XPoint(XSize size) => size.ToXPoint();

    public static bool operator ==(XSize left, XSize right) => left.Equals(right);

    public static bool operator !=(XSize left, XSize right) => !left.Equals(right);

    public static bool Equals(XSize size1, XSize size2) => size1.Equals(size2);

    public readonly bool Equals(XSize other) => _width.Equals(other._width) && _height.Equals(other._height);

    public override readonly bool Equals(object? obj) => obj is XSize s && Equals(s);

    public override readonly int GetHashCode() => (_width, _height).GetHashCode();

    public override readonly string ToString() => ToString(null);

    public readonly string ToString(IFormatProvider? provider) => IsEmpty ? "Empty" : Numbers.Format(provider, _width, _height);

    readonly string IFormattable.ToString(string? format, IFormatProvider? provider) => ToString(provider);
}
