using PdfNetStack.Fonts;

namespace PdfSharp.Drawing;

/// <summary>
/// A line of text as glyphs. Simple scripts get one glyph per character at its plain width, without
/// kerning or ligatures, because that is how PDFsharp measures: existing layouts keep their line
/// breaks. Scripts that are unreadable that way, such as Arabic and Devanagari, are shaped.
/// </summary>
internal readonly struct TextRun
{
    // Bold by stroking: the outline, and the room it needs, are 2% of the font size.
    public const double BoldWidth = 0.02;

    private TextRun(List<ShapedGlyph> glyphs, double width)
    {
        Glyphs = glyphs;
        Width = width;
    }

    public List<ShapedGlyph> Glyphs { get; }

    /// <summary>Width in points.</summary>
    public double Width { get; }

    public static TextRun Create(string text, XFont font)
    {
        List<ShapedGlyph> plain = Shaped(text, font.Core) ?? Mapped(text, font.Core);
        List<ShapedGlyph> glyphs = font.SimulatesBold ? [.. plain.Select(g => g with { Advance = g.Advance + BoldWidth * 1000 })] : plain;

        // The engine keeps advances rounded to a hundredth of a thousandth of an em. That is less than
        // a hundredth of a design unit, so rounding to design units gives back the exact width.
        double units = 0;
        int em = font.Core.UnitsPerEm;
        foreach (ShapedGlyph glyph in plain) units += Math.Round(glyph.Advance * em / 1000);
        return new TextRun(glyphs, units * font.Size / em + (font.SimulatesBold ? plain.Count * BoldWidth * font.Size : 0));
    }

    private static List<ShapedGlyph>? Shaped(string text, PdfFont font)
    {
        if (!NeedsShaping(text)) return null;
        for (int i = 0; i < text.Length; i += char.IsSurrogatePair(text, i) ? 2 : 1)
        {
            if (char.IsControl(text[i]) || (!PdfFont.IsInvisible(text, i) && !font.Covers(text, i))) return null;
        }

        return font.Shape(text);
    }

    private static List<ShapedGlyph> Mapped(string text, PdfFont font)
    {
        // Where the font has no glyph, its own mark for a missing one keeps the place, as wide as PDFsharp measures it.
        int missing = font is PdfStandardFont && font.TryGetGlyph('?', out int mark) ? mark : 0;
        double missingWidth = font.GetAdvance(missing);
        bool hasSpace = font.TryGetGlyph(' ', out int space);

        var glyphs = new List<ShapedGlyph>(text.Length);
        for (int i = 0; i < text.Length; i += char.IsSurrogatePair(text, i) ? 2 : 1)
        {
            int codePoint = char.IsSurrogatePair(text, i) ? char.ConvertToUtf32(text, i) : text[i];
            ShapedGlyph glyph =
                font.TryGetGlyph(codePoint, out int found) ? new ShapedGlyph(found, codePoint, font.GetAdvance(found))
                : hasSpace && char.IsControl(text[i]) ? new ShapedGlyph(space, ' ', missingWidth)
                : new ShapedGlyph(missing, char.IsSurrogate(text[i]) && codePoint < 0x10000 ? 0xFFFD : codePoint, missingWidth);
            glyphs.Add(glyph with { Cluster = i });
        }

        return glyphs;
    }

    /// <summary>True for right to left text, combining marks and the scripts of South and Southeast Asia.</summary>
    private static bool NeedsShaping(string text)
    {
        foreach (char c in text)
        {
            if (c < 0x300) continue;
            if (c is (>= '\u0300' and <= '\u036F') or (>= '\u0590' and <= '\u109F') or (>= '\u1700' and <= '\u1CFF')
                or (>= '\u200C' and <= '\u200F') or (>= '\u202A' and <= '\u202E') or (>= '\uA800' and <= '\uABFF')
                or (>= '\uFB1D' and <= '\uFDFF') or (>= '\uFE70' and <= '\uFEFE'))
            {
                return true;
            }
        }

        return false;
    }
}
