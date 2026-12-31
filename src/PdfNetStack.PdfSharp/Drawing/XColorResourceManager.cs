using System.Globalization;

namespace PdfSharp.Drawing;

/// <summary>The names of the known colors, in English.</summary>
public class XColorResourceManager
{
    public XColorResourceManager()
    {
    }

    /// <summary>Kept for code that passes a culture: the names are English.</summary>
    public XColorResourceManager(CultureInfo cultureInfo)
    {
    }

    /// <exception cref="ArgumentException">No known color has this value.</exception>
    public static XKnownColor GetKnownColor(uint argb) =>
        Find(argb) ?? throw new ArgumentException("The argument is not a known color.", nameof(argb));

    private static XKnownColor? Find(uint argb) => Array.IndexOf(XColors.Argb, argb) is var i and >= 0 ? (XKnownColor)i : null;

    /// <summary>All the known colors.</summary>
    public static XKnownColor[] GetKnownColors(bool includeTransparent) =>
        [.. Enumerable.Range(0, XColors.Argb.Length).Select(i => (XKnownColor)i).Where(c => includeTransparent || c != XKnownColor.Transparent)];

    /// <summary>The name with only its first letter in upper case, such as "Aliceblue".</summary>
    public string ToColorName(XKnownColor color)
    {
        char[] name = color.ToString().ToLowerInvariant().ToCharArray();
        name[0] = char.ToUpperInvariant(name[0]);
        return new string(name);
    }

    /// <summary>The name in words, or the four components of a color without a name.</summary>
    public string ToColorName(XColor color)
    {
        uint argb = ((uint)(color.A * 255) << 24) | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
        return Find(argb) is { } known
            ? ToColorName(known)
            : string.Format(CultureInfo.InvariantCulture, "{0}, {1}, {2}, {3}", (int)(255 * color.A), color.R, color.G, color.B);
    }
}
