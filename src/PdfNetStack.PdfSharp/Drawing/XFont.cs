using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace PdfSharp.Drawing;

/// <summary>
/// A font at a size. The family is looked up in <see cref="GlobalFontSettings.FontResolver"/> when
/// one is set, then among the installed fonts.
/// </summary>
public sealed class XFont
{
    private readonly FoundFont _found;

    public XFont(string familyName, double emSize)
        : this(familyName, emSize, XFontStyleEx.Regular)
    {
    }

    public XFont(string familyName, double emSize, XFontStyleEx style)
        : this(familyName, emSize, style, new XPdfFontOptions(PdfFontEncoding.Automatic))
    {
    }

    /// <exception cref="InvalidOperationException">No resolver and no installed font has the family.</exception>
    public XFont(string familyName, double emSize, XFontStyleEx style, XPdfFontOptions pdfOptions)
    {
        Compat.ThrowIfNullOrEmpty(familyName, nameof(familyName));
        if (!(emSize > 0) || double.IsInfinity(emSize)) throw new ArgumentOutOfRangeException(nameof(emSize), emSize, "The font size must be greater than zero.");
        Size = emSize;
        Style = style;
        PdfOptions = pdfOptions ?? throw new ArgumentNullException(nameof(pdfOptions));
        FontFamily = new XFontFamily(familyName);
        _found = FontSource.Find(familyName, Bold, Italic);
        Metrics = new XFontMetrics(_found.Font);
    }

    /// <summary>The family name the font was asked for with.</summary>
    public string Name => FontFamily.Name;

    /// <inheritdoc cref="Name"/>
    public string Name2 => FontFamily.Name;

    public XFontFamily FontFamily { get; }

    public double Size { get; }

    public XFontStyleEx Style { get; }

    public bool Bold => (Style & XFontStyleEx.Bold) != 0;

    public bool Italic => (Style & XFontStyleEx.Italic) != 0;

    public bool Underline => (Style & XFontStyleEx.Underline) != 0;

    public bool Strikeout => (Style & XFontStyleEx.Strikeout) != 0;

    public XPdfFontOptions PdfOptions { get; }

    public XFontMetrics Metrics { get; }

    /// <summary>Line spacing in design units.</summary>
    public int CellSpace => Metrics.LineSpacing;

    /// <summary>Height above the baseline in design units.</summary>
    public int CellAscent => Metrics.Ascent;

    /// <summary>Depth below the baseline in design units.</summary>
    public int CellDescent => Metrics.Descent;

    /// <summary><see cref="GetHeight()"/>, rounded up.</summary>
    public int Height => (int)Math.Ceiling(GetHeight());

    /// <summary>The distance between lines, in points.</summary>
    public double GetHeight() => Scale(Metrics.LineSpacing);

    public double GetHeight(XGraphics graphics) => GetHeight();

    internal CoreFonts.PdfFont Core => _found.Font;

    internal bool SimulatesBold => (_found.Simulations & XStyleSimulations.BoldSimulation) != 0;

    internal bool SimulatesItalic => (_found.Simulations & XStyleSimulations.ItalicSimulation) != 0;

    internal double Ascent => Scale(Metrics.Ascent);

    internal double Descent => Scale(Metrics.Descent);

    /// <summary>Design units to points.</summary>
    internal double Scale(double units) => units * Size / Metrics.UnitsPerEm;

    public override string ToString() => $"{Name}, {Size.ToString(System.Globalization.CultureInfo.InvariantCulture)}pt, {Style}";
}

/// <summary>A font family by name.</summary>
public sealed class XFontFamily
{
    public XFontFamily(string familyName)
    {
        Compat.ThrowIfNullOrEmpty(familyName, nameof(familyName));
        Name = familyName;
    }

    public string Name { get; }

    /// <summary>The installed families.</summary>
    public static XFontFamily[] Families => [.. CoreFonts.PdfFontCollection.System.Families.Select(f => new XFontFamily(f))];

    public static XFontFamily[] GetFamilies(XGraphics graphics) => Families;

    public int GetCellAscent(XFontStyleEx style) => Metrics(style).Ascent;

    public int GetCellDescent(XFontStyleEx style) => Metrics(style).Descent;

    public int GetEmHeight(XFontStyleEx style) => Metrics(style).UnitsPerEm;

    public int GetLineSpacing(XFontStyleEx style) => Metrics(style).LineSpacing;

    /// <summary>True when the family has a face of the style, rather than one drawn bolder or slanted.</summary>
    public bool IsStyleAvailable(XFontStyleEx style)
    {
        try
        {
            return Find(style).Simulations == XStyleSimulations.None;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private XFontMetrics Metrics(XFontStyleEx style) => new(Find(style).Font);

    private FoundFont Find(XFontStyleEx style) => FontSource.Find(Name, (style & XFontStyleEx.Bold) != 0, (style & XFontStyleEx.Italic) != 0);
}

/// <summary>Measurements of a font in design units.</summary>
public sealed class XFontMetrics
{
    internal XFontMetrics(CoreFonts.PdfFont font)
    {
        Name = font.FamilyName;
        UnitsPerEm = font.UnitsPerEm;
        (Ascent, Descent, LineSpacing) = (font as CoreFonts.PdfOpenTypeFont)?.GdiMetrics
            ?? (Units(font.Ascent), Units(font.Descent), Units(font.Ascent) + Units(font.Descent) + Units(font.LineGap));
        CapHeight = Units(font.CapHeight);
        XHeight = Units(font.XHeight);

        // The engine gives the middle of these lines, y down; PDFsharp gives their top, y up.
        UnderlineThickness = Units(font.UnderlineThickness);
        UnderlinePosition = -Units(font.UnderlinePosition - font.UnderlineThickness / 2);
        StrikethroughThickness = Units(font.StrikeoutThickness);
        StrikethroughPosition = Units(font.StrikeoutPosition + font.StrikeoutThickness / 2);
    }

    public string Name { get; }

    public int UnitsPerEm { get; }

    public int Ascent { get; }

    public int Descent { get; }

    public int Leading => LineSpacing - Ascent - Descent;

    public int LineSpacing { get; }

    public int CapHeight { get; }

    public int XHeight { get; }

    public int UnderlinePosition { get; }

    public int UnderlineThickness { get; }

    public int StrikethroughPosition { get; }

    public int StrikethroughThickness { get; }

    private int Units(double ems) => (int)Math.Round(ems * UnitsPerEm);
}

/// <summary>Kept for code that passes it: every font is embedded with the glyphs used and can write any character it has.</summary>
public class XPdfFontOptions
{
    public XPdfFontOptions(PdfFontEncoding encoding, PdfFontEmbedding embedding)
    {
        FontEncoding = encoding;
        FontEmbedding = embedding;
    }

    public XPdfFontOptions(PdfFontEncoding encoding)
        : this(encoding, PdfFontEmbedding.TryComputeSubset)
    {
    }

    public XPdfFontOptions(PdfFontEmbedding embedding)
        : this(PdfFontEncoding.Automatic, embedding)
    {
    }

    public XPdfFontOptions(PdfFontColoredGlyphs coloredGlyphs)
        : this(PdfFontEncoding.Automatic, PdfFontEmbedding.TryComputeSubset, coloredGlyphs)
    {
    }

    public XPdfFontOptions(PdfFontEncoding encoding, PdfFontColoredGlyphs coloredGlyphs)
        : this(encoding, PdfFontEmbedding.TryComputeSubset, coloredGlyphs)
    {
    }

    public XPdfFontOptions(PdfFontEmbedding embedding, PdfFontColoredGlyphs coloredGlyphs)
        : this(PdfFontEncoding.Automatic, embedding, coloredGlyphs)
    {
    }

    public XPdfFontOptions(PdfFontEncoding encoding, PdfFontEmbedding embedding, PdfFontColoredGlyphs coloredGlyphs)
        : this(encoding, embedding) => ColoredGlyphs = coloredGlyphs;

    public PdfFontEncoding FontEncoding { get; }

    public PdfFontEmbedding FontEmbedding { get; }

    public PdfFontColoredGlyphs ColoredGlyphs { get; }

    public static XPdfFontOptions AutomaticEncoding => new(PdfFontEncoding.Automatic);

    public static XPdfFontOptions WinAnsiDefault => new(PdfFontEncoding.WinAnsi);

    public static XPdfFontOptions UnicodeDefault => new(PdfFontEncoding.Unicode);
}
