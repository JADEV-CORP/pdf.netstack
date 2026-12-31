using System.Collections.Concurrent;
using PdfSharp.Drawing;

namespace PdfSharp.Fonts;

/// <summary>A font found for a family and style.</summary>
internal sealed record FoundFont(CoreFonts.PdfFont Font, XStyleSimulations Simulations);

/// <summary>
/// Finds the font for a family name: the application's resolver, the fonts of the machine, the
/// fallback resolver, then, for the three families every document uses, a font with the same widths.
/// </summary>
internal static class FontSource
{
    private static readonly Dictionary<string, (string[] Installed, string Standard)> SameWidths = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Arial"] = (["Liberation Sans", "Arimo", "Helvetica"], "Helvetica"),
        ["Helvetica"] = (["Arial", "Liberation Sans", "Arimo"], "Helvetica"),
        ["Times New Roman"] = (["Liberation Serif", "Tinos", "Times"], "Times"),
        ["Times"] = (["Times New Roman", "Liberation Serif", "Tinos"], "Times"),
        ["Courier New"] = (["Liberation Mono", "Cousine", "Courier"], "Courier"),
        ["Courier"] = (["Courier New", "Liberation Mono", "Cousine"], "Courier"),
    };

    private static ConcurrentDictionary<(string Family, bool Bold, bool Italic), FoundFont> s_found = new();
    private static ConcurrentDictionary<string, CoreFonts.PdfOpenTypeFont> s_faces = new(StringComparer.Ordinal);

    public static void Reset()
    {
        s_found = new();
        s_faces = new(StringComparer.Ordinal);
    }

    public static FoundFont Find(string family, bool bold, bool italic)
    {
        var key = (family, bold, italic);
        return s_found.TryGetValue(key, out FoundFont? found) ? found : s_found.GetOrAdd(key, Search(family, bold, italic));
    }

    private static FoundFont Search(string family, bool bold, bool italic) =>
        Resolve(GlobalFontSettings.FontResolver, family, bold, italic)
        ?? Installed(family, bold, italic)
        ?? Resolve(GlobalFontSettings.FallbackFontResolver, family, bold, italic)
        ?? Similar(family, bold, italic)
        ?? throw new InvalidOperationException(
            $"No appropriate font found for family name '{family}'. Install the font, or set GlobalFontSettings.FontResolver to supply it.");

    private static FoundFont? Resolve(IFontResolver? resolver, string family, bool bold, bool italic)
    {
        if (resolver?.ResolveTypeface(family, bold, italic) is not { } info) return null;
        if (!s_faces.TryGetValue(info.FaceName, out CoreFonts.PdfOpenTypeFont? font))
        {
            byte[] data = resolver.GetFont(info.FaceName)
                ?? throw new InvalidOperationException($"The font resolver named the face '{info.FaceName}' but gave no data for it.");
            font = s_faces.GetOrAdd(info.FaceName, CoreFonts.PdfOpenTypeFont.Load(data));
        }

        return new FoundFont(font, info.StyleSimulations);
    }

    private static FoundFont? Installed(string family, bool bold, bool italic)
    {
        if (CoreFonts.PdfFontCollection.System.Find(family, bold ? 700 : 400, italic) is not { } font) return null;
        XStyleSimulations missing = 0;
        if (bold && !font.IsBold) missing |= XStyleSimulations.BoldSimulation;
        if (italic && !font.IsItalic) missing |= XStyleSimulations.ItalicSimulation;
        return new FoundFont(font, missing);
    }

    private static FoundFont? Similar(string family, bool bold, bool italic)
    {
        if (!SameWidths.TryGetValue(family, out var other)) return null;
        foreach (string name in other.Installed)
        {
            if (Installed(name, bold, italic) is { } found) return found;
        }

        return new FoundFont(CoreFonts.PdfStandardFont.All.First(f => f.FamilyName == other.Standard && f.IsBold == bold && f.IsItalic == italic), 0);
    }
}
