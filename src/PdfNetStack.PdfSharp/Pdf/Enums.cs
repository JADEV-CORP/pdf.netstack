namespace PdfSharp.Pdf;

/// <summary>The space colors are written in.</summary>
public enum PdfColorMode
{
    /// <summary>Each color in the space it was given in.</summary>
    Undefined = 0,

    /// <summary>Every color converted to RGB: the default.</summary>
    Rgb = 1,

    /// <summary>Every color converted to CMYK.</summary>
    Cmyk = 2,
}

/// <summary>Kept for code that sets it: fonts are written with the characters they need.</summary>
public enum PdfFontEncoding
{
    Automatic = 0,
    WinAnsi = 1,
    Unicode = 2,
}

/// <summary>Kept for code that sets it: fonts are embedded with the glyphs used.</summary>
public enum PdfFontEmbedding
{
    TryComputeSubset = 0,
    Automatic = 0,
    Default = 0,
    None = 0,
    EmbedCompleteFontFile = 1,
    Always = 1,
}

/// <summary>How much time saving spends on compression.</summary>
public enum PdfFlateEncodeMode
{
    Default = 0,
    BestSpeed = 1,
    BestCompression = 2,
}

/// <summary>How a viewer arranges the pages when the document opens.</summary>
public enum PdfPageLayout
{
    SinglePage = 0,
    OneColumn = 1,
    TwoColumnLeft = 2,
    TwoColumnRight = 3,
    TwoPageLeft = 4,
    TwoPageRight = 5,
}

/// <summary>What a viewer shows beside the pages when the document opens.</summary>
public enum PdfPageMode
{
    UseNone = 0,
    UseOutlines = 1,
    UseThumbs = 2,
    FullScreen = 3,
    UseOC = 4,
    UseAttachments = 5,
}

/// <summary>The order the pages are read in.</summary>
public enum PdfReadingDirection
{
    LeftToRight = 0,
    RightToLeft = 1,
}

/// <summary>Style of a bookmark's title.</summary>
[Flags]
public enum PdfOutlineStyle
{
    Regular = 0,
    Italic = 1,
    Bold = 2,
    BoldItalic = 3,
}

/// <summary>How a bookmark shows its page.</summary>
public enum PdfPageDestinationType
{
    Xyz = 0,
    Fit = 1,
    FitH = 2,
    FitV = 3,
    FitR = 4,
    FitB = 5,
    FitBH = 6,
    FitBV = 7,
}

/// <summary>Kept for code that passes it: color glyphs are drawn in one color.</summary>
public enum PdfFontColoredGlyphs
{
    None = 0,
    Version0 = 1,
}

/// <summary>Kept for code that passes it: strings are written in the encoding their text needs.</summary>
public enum PdfStringEncoding
{
    RawEncoding = 0,
    StandardEncoding = 1,
    PDFDocEncoding = 2,
    WinAnsiEncoding = 3,
    MacRomanEncoding = 4,
    MacExpertEncoding = 5,
    Unicode = 6,
}

/// <summary>Kept for code that sets it: a JPEG is stored as it is.</summary>
public enum PdfUseFlateDecoderForJpegImages
{
    Automatic = 0,
    Never = 1,
    Always = 2,
}
