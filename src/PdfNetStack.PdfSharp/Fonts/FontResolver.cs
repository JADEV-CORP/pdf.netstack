using PdfSharp.Drawing;

namespace PdfSharp.Fonts;

/// <summary>Gives the font files an application draws with, by family name and style.</summary>
public interface IFontResolver
{
    /// <summary>The face to use for a family and style, or null when it has none.</summary>
    FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic);

    /// <summary>The font file of a face named by <see cref="ResolveTypeface"/>.</summary>
    byte[]? GetFont(string faceName);
}

/// <summary>The face an <see cref="IFontResolver"/> chose, and the styles to imitate because the face lacks them.</summary>
public class FontResolverInfo
{
    public FontResolverInfo(string faceName)
        : this(faceName, XStyleSimulations.None)
    {
    }

    public FontResolverInfo(string faceName, bool mustSimulateBold, bool mustSimulateItalic)
        : this(faceName, (mustSimulateBold ? XStyleSimulations.BoldSimulation : 0) | (mustSimulateItalic ? XStyleSimulations.ItalicSimulation : 0))
    {
    }

    public FontResolverInfo(string faceName, XStyleSimulations styleSimulations)
    {
        Compat.ThrowIfNullOrEmpty(faceName, nameof(faceName));
        FaceName = faceName;
        StyleSimulations = styleSimulations;
    }

    public string FaceName { get; }

    public XStyleSimulations StyleSimulations { get; }

    public bool MustSimulateBold => (StyleSimulations & XStyleSimulations.BoldSimulation) != 0;

    public bool MustSimulateItalic => (StyleSimulations & XStyleSimulations.ItalicSimulation) != 0;
}

/// <summary>
/// Where fonts come from. Setting nothing works: families are then looked up among the fonts
/// installed on the machine, on Windows, macOS and Linux.
/// </summary>
public static class GlobalFontSettings
{
    private static IFontResolver? s_resolver, s_fallback;

    /// <summary>Asked first for every font.</summary>
    public static IFontResolver? FontResolver
    {
        get => s_resolver;
        set
        {
            s_resolver = value;
            FontSource.Reset();
        }
    }

    /// <summary>Asked for the fonts <see cref="FontResolver"/> and the machine do not have.</summary>
    public static IFontResolver? FallbackFontResolver
    {
        get => s_fallback;
        set
        {
            s_fallback = value;
            FontSource.Reset();
        }
    }

    /// <summary>Kept for code that sets it: every font is written with the characters it needs.</summary>
    public static Pdf.PdfFontEncoding DefaultFontEncoding { get; set; }

    /// <summary>Kept for code that sets it: installed fonts are always found.</summary>
    public static bool UseWindowsFontsUnderWindows { get; set; } = true;

    /// <summary>Kept for code that sets it: the Windows fonts are used when they are installed.</summary>
    public static bool UseWindowsFontsUnderWsl2 { get; set; }

    /// <summary>Forgets the fonts found so far and the resolvers.</summary>
    public static void ResetFontManagement()
    {
        s_resolver = s_fallback = null;
        FontSource.Reset();
    }
}
