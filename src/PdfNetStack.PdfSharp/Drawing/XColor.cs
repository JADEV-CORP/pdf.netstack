using CoreColor = PdfNetStack.Drawing.PdfColor;

namespace PdfSharp.Drawing;

/// <summary>
/// A color in RGB, CMYK or gray, with an alpha from 0 to 1. Setting a component converts the color
/// to the space of that component. The conversions are the simple ones, without color management.
/// </summary>
public struct XColor : IEquatable<XColor>
{
    private float _a, _c, _m, _y, _k, _gs;
    private byte _r, _g, _b;

    /// <summary>No color at all: the default value.</summary>
    public static XColor Empty => default;

    public readonly bool IsEmpty => Equals(default);

    public XColorSpace ColorSpace { readonly get; set; }

    public readonly bool IsKnownColor => KnownColor is not null;

    private readonly XKnownColor? KnownColor => Array.IndexOf(XColors.Argb, Argb) is var i and >= 0 ? (XKnownColor)i : null;

    private readonly uint Argb => ((uint)(_a * 255) << 24) | ((uint)_r << 16) | ((uint)_g << 8) | _b;

    /// <summary>Alpha: 0 is transparent, 1 opaque.</summary>
    public double A
    {
        readonly get => _a;
        set => _a = Unit(value);
    }

    public byte R
    {
        readonly get => _r;
        set => SetRgb(value, _g, _b);
    }

    public byte G
    {
        readonly get => _g;
        set => SetRgb(_r, value, _b);
    }

    public byte B
    {
        readonly get => _b;
        set => SetRgb(_r, _g, value);
    }

    public double C
    {
        readonly get => _c;
        set => SetCmyk(value, _m, _y, _k);
    }

    public double M
    {
        readonly get => _m;
        set => SetCmyk(_c, value, _y, _k);
    }

    public double Y
    {
        readonly get => _y;
        set => SetCmyk(_c, _m, value, _k);
    }

    public double K
    {
        readonly get => _k;
        set => SetCmyk(_c, _m, _y, value);
    }

    /// <summary>Gray level: 0 is black, 1 white.</summary>
    public double GS
    {
        readonly get => _gs;
        set => SetGray(value);
    }

    public static XColor FromArgb(int argb) => FromArgb(unchecked((uint)argb));

    public static XColor FromArgb(uint argb) => FromArgb((int)(argb >> 24), (int)(argb >> 16) & 255, (int)(argb >> 8) & 255, (int)argb & 255);

    public static XColor FromArgb(int red, int green, int blue) => FromArgb(255, red, green, blue);

    public static XColor FromArgb(int alpha, int red, int green, int blue)
    {
        var color = new XColor { _a = Byte(alpha, nameof(alpha)) / 255f };
        color.SetRgb(Byte(red, nameof(red)), Byte(green, nameof(green)), Byte(blue, nameof(blue)));
        return color;
    }

    public static XColor FromArgb(int alpha, XColor color)
    {
        color._a = Byte(alpha, nameof(alpha)) / 255f;
        return color;
    }

    /// <summary>A color from ink levels between 0 and 1.</summary>
    public static XColor FromCmyk(double cyan, double magenta, double yellow, double black) => FromCmyk(1, cyan, magenta, yellow, black);

    public static XColor FromCmyk(double alpha, double cyan, double magenta, double yellow, double black)
    {
        var color = new XColor { _a = Unit(alpha) };
        color.SetCmyk(cyan, magenta, yellow, black);
        return color;
    }

    public static XColor FromGrayScale(double grayScale)
    {
        var color = new XColor { _a = 1 };
        color.SetGray(grayScale);
        return color;
    }

    public static XColor FromKnownColor(XKnownColor color) => FromArgb(XColors.Argb[(int)color]);

    /// <summary>The named color, or <see cref="Empty"/> when the name is unknown.</summary>
    public static XColor FromName(string name) =>
        Enum.TryParse(name, ignoreCase: true, out XKnownColor known) && (int)known >= 0 && (int)known < XColors.Argb.Length ? FromKnownColor(known) : Empty;

    public readonly double GetHue()
    {
        (double max, double min) = Range();
        if (max == min) return 0;
        double d = max - min;
        double sector = _r / 255.0 == max ? (_g - _b) / 255.0 / d : _g / 255.0 == max ? 2 + (_b - _r) / 255.0 / d : 4 + (_r - _g) / 255.0 / d;
        return (sector * 60 + 360) % 360;
    }

    public readonly double GetSaturation()
    {
        (double max, double min) = Range();
        return max == min ? 0 : (max - min) / (max + min <= 1 ? max + min : 2 - max - min);
    }

    public readonly double GetBrightness()
    {
        (double max, double min) = Range();
        return (max + min) / 2;
    }

    private readonly (double Max, double Min) Range() => (Math.Max(_r, Math.Max(_g, _b)) / 255.0, Math.Min(_r, Math.Min(_g, _b)) / 255.0);

    /// <summary>The color as the document's color mode writes it.</summary>
    internal readonly CoreColor ToCore(Pdf.PdfColorMode mode) => (mode, ColorSpace) switch
    {
        (Pdf.PdfColorMode.Cmyk, _) or (Pdf.PdfColorMode.Undefined, XColorSpace.Cmyk) => CoreColor.Cmyk(_c, _m, _y, _k, _a),
        (Pdf.PdfColorMode.Undefined, XColorSpace.GrayScale) => CoreColor.Gray(_gs, _a),
        _ => CoreColor.FromRgb(_r, _g, _b, _a),
    };

    private void SetRgb(byte r, byte g, byte b)
    {
        ColorSpace = XColorSpace.Rgb;
        (_r, _g, _b) = (r, g, b);
        float c = 1 - r / 255f, m = 1 - g / 255f, y = 1 - b / 255f;
        _k = Math.Min(c, Math.Min(m, y));
        (_c, _m, _y) = _k == 1 ? (0, 0, 0) : ((c - _k) / (1 - _k), (m - _k) / (1 - _k), (y - _k) / (1 - _k));
        _gs = (0.3f * r + 0.59f * g + 0.11f * b) / 255;
    }

    private void SetCmyk(double c, double m, double y, double k)
    {
        ColorSpace = XColorSpace.Cmyk;
        (_c, _m, _y, _k) = (Unit(c), Unit(m), Unit(y), Unit(k));
        float light = 1 - _k;
        _r = (byte)(255 * (1 - _c) * light);
        _g = (byte)(255 * (1 - _m) * light);
        _b = (byte)(255 * (1 - _y) * light);
        _gs = (0.3f * _r + 0.59f * _g + 0.11f * _b) / 255;
    }

    private void SetGray(double level)
    {
        ColorSpace = XColorSpace.GrayScale;
        _gs = Unit(level);
        _r = _g = _b = (byte)(255 * _gs);
        (_c, _m, _y, _k) = (0, 0, 0, 1 - _gs);
    }

    private static float Unit(double value) => (float)Math.Max(0, Math.Min(1, value));

    private static byte Byte(int value, string name) =>
        value is >= 0 and <= 255 ? (byte)value : throw new ArgumentOutOfRangeException(name, value, "A color component goes from 0 to 255.");

    public static bool operator ==(XColor left, XColor right) => left.Equals(right);

    public static bool operator !=(XColor left, XColor right) => !left.Equals(right);

    public readonly bool Equals(XColor other) =>
        ColorSpace == other.ColorSpace && _a == other._a && _r == other._r && _g == other._g && _b == other._b
        && _c == other._c && _m == other._m && _y == other._y && _k == other._k && _gs == other._gs;

    public override readonly bool Equals(object? obj) => obj is XColor c && Equals(c);

    public override readonly int GetHashCode() => (ColorSpace, Argb, _c, _m, _y, _k, _gs).GetHashCode();

    public override readonly string ToString() => IsEmpty ? "Empty" : KnownColor?.ToString() ?? $"#{Argb:X8}";
}
