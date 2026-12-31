// The 140 named colors of CSS and .NET, and Transparent.
namespace PdfSharp.Drawing;

/// <summary>The named colors.</summary>
public enum XKnownColor
{
    AliceBlue,
    AntiqueWhite,
    Aqua,
    Aquamarine,
    Azure,
    Beige,
    Bisque,
    Black,
    BlanchedAlmond,
    Blue,
    BlueViolet,
    Brown,
    BurlyWood,
    CadetBlue,
    Chartreuse,
    Chocolate,
    Coral,
    CornflowerBlue,
    Cornsilk,
    Crimson,
    Cyan,
    DarkBlue,
    DarkCyan,
    DarkGoldenrod,
    DarkGray,
    DarkGreen,
    DarkKhaki,
    DarkMagenta,
    DarkOliveGreen,
    DarkOrange,
    DarkOrchid,
    DarkRed,
    DarkSalmon,
    DarkSeaGreen,
    DarkSlateBlue,
    DarkSlateGray,
    DarkTurquoise,
    DarkViolet,
    DeepPink,
    DeepSkyBlue,
    DimGray,
    DodgerBlue,
    Firebrick,
    FloralWhite,
    ForestGreen,
    Fuchsia,
    Gainsboro,
    GhostWhite,
    Gold,
    Goldenrod,
    Gray,
    Green,
    GreenYellow,
    Honeydew,
    HotPink,
    IndianRed,
    Indigo,
    Ivory,
    Khaki,
    Lavender,
    LavenderBlush,
    LawnGreen,
    LemonChiffon,
    LightBlue,
    LightCoral,
    LightCyan,
    LightGoldenrodYellow,
    LightGray,
    LightGreen,
    LightPink,
    LightSalmon,
    LightSeaGreen,
    LightSkyBlue,
    LightSlateGray,
    LightSteelBlue,
    LightYellow,
    Lime,
    LimeGreen,
    Linen,
    Magenta,
    Maroon,
    MediumAquamarine,
    MediumBlue,
    MediumOrchid,
    MediumPurple,
    MediumSeaGreen,
    MediumSlateBlue,
    MediumSpringGreen,
    MediumTurquoise,
    MediumVioletRed,
    MidnightBlue,
    MintCream,
    MistyRose,
    Moccasin,
    NavajoWhite,
    Navy,
    OldLace,
    Olive,
    OliveDrab,
    Orange,
    OrangeRed,
    Orchid,
    PaleGoldenrod,
    PaleGreen,
    PaleTurquoise,
    PaleVioletRed,
    PapayaWhip,
    PeachPuff,
    Peru,
    Pink,
    Plum,
    PowderBlue,
    Purple,
    Red,
    RosyBrown,
    RoyalBlue,
    SaddleBrown,
    Salmon,
    SandyBrown,
    SeaGreen,
    SeaShell,
    Sienna,
    Silver,
    SkyBlue,
    SlateBlue,
    SlateGray,
    Snow,
    SpringGreen,
    SteelBlue,
    Tan,
    Teal,
    Thistle,
    Tomato,
    Transparent,
    Turquoise,
    Violet,
    Wheat,
    White,
    WhiteSmoke,
    Yellow,
    YellowGreen,
}

/// <summary>The named colors as <see cref="XColor"/> values.</summary>
public static class XColors
{
    internal static readonly uint[] Argb =
    [
        0xFFF0F8FF, 0xFFFAEBD7, 0xFF00FFFF, 0xFF7FFFD4, 0xFFF0FFFF, 0xFFF5F5DC, 0xFFFFE4C4, 0xFF000000,
        0xFFFFEBCD, 0xFF0000FF, 0xFF8A2BE2, 0xFFA52A2A, 0xFFDEB887, 0xFF5F9EA0, 0xFF7FFF00, 0xFFD2691E,
        0xFFFF7F50, 0xFF6495ED, 0xFFFFF8DC, 0xFFDC143C, 0xFF00FFFF, 0xFF00008B, 0xFF008B8B, 0xFFB8860B,
        0xFFA9A9A9, 0xFF006400, 0xFFBDB76B, 0xFF8B008B, 0xFF556B2F, 0xFFFF8C00, 0xFF9932CC, 0xFF8B0000,
        0xFFE9967A, 0xFF8FBC8B, 0xFF483D8B, 0xFF2F4F4F, 0xFF00CED1, 0xFF9400D3, 0xFFFF1493, 0xFF00BFFF,
        0xFF696969, 0xFF1E90FF, 0xFFB22222, 0xFFFFFAF0, 0xFF228B22, 0xFFFF00FF, 0xFFDCDCDC, 0xFFF8F8FF,
        0xFFFFD700, 0xFFDAA520, 0xFF808080, 0xFF008000, 0xFFADFF2F, 0xFFF0FFF0, 0xFFFF69B4, 0xFFCD5C5C,
        0xFF4B0082, 0xFFFFFFF0, 0xFFF0E68C, 0xFFE6E6FA, 0xFFFFF0F5, 0xFF7CFC00, 0xFFFFFACD, 0xFFADD8E6,
        0xFFF08080, 0xFFE0FFFF, 0xFFFAFAD2, 0xFFD3D3D3, 0xFF90EE90, 0xFFFFB6C1, 0xFFFFA07A, 0xFF20B2AA,
        0xFF87CEFA, 0xFF778899, 0xFFB0C4DE, 0xFFFFFFE0, 0xFF00FF00, 0xFF32CD32, 0xFFFAF0E6, 0xFFFF00FF,
        0xFF800000, 0xFF66CDAA, 0xFF0000CD, 0xFFBA55D3, 0xFF9370DB, 0xFF3CB371, 0xFF7B68EE, 0xFF00FA9A,
        0xFF48D1CC, 0xFFC71585, 0xFF191970, 0xFFF5FFFA, 0xFFFFE4E1, 0xFFFFE4B5, 0xFFFFDEAD, 0xFF000080,
        0xFFFDF5E6, 0xFF808000, 0xFF6B8E23, 0xFFFFA500, 0xFFFF4500, 0xFFDA70D6, 0xFFEEE8AA, 0xFF98FB98,
        0xFFAFEEEE, 0xFFDB7093, 0xFFFFEFD5, 0xFFFFDAB9, 0xFFCD853F, 0xFFFFC0CB, 0xFFDDA0DD, 0xFFB0E0E6,
        0xFF800080, 0xFFFF0000, 0xFFBC8F8F, 0xFF4169E1, 0xFF8B4513, 0xFFFA8072, 0xFFF4A460, 0xFF2E8B57,
        0xFFFFF5EE, 0xFFA0522D, 0xFFC0C0C0, 0xFF87CEEB, 0xFF6A5ACD, 0xFF708090, 0xFFFFFAFA, 0xFF00FF7F,
        0xFF4682B4, 0xFFD2B48C, 0xFF008080, 0xFFD8BFD8, 0xFFFF6347, 0x00FFFFFF, 0xFF40E0D0, 0xFFEE82EE,
        0xFFF5DEB3, 0xFFFFFFFF, 0xFFF5F5F5, 0xFFFFFF00, 0xFF9ACD32,
    ];

    public static XColor AliceBlue => XColor.FromKnownColor(XKnownColor.AliceBlue);

    public static XColor AntiqueWhite => XColor.FromKnownColor(XKnownColor.AntiqueWhite);

    public static XColor Aqua => XColor.FromKnownColor(XKnownColor.Aqua);

    public static XColor Aquamarine => XColor.FromKnownColor(XKnownColor.Aquamarine);

    public static XColor Azure => XColor.FromKnownColor(XKnownColor.Azure);

    public static XColor Beige => XColor.FromKnownColor(XKnownColor.Beige);

    public static XColor Bisque => XColor.FromKnownColor(XKnownColor.Bisque);

    public static XColor Black => XColor.FromKnownColor(XKnownColor.Black);

    public static XColor BlanchedAlmond => XColor.FromKnownColor(XKnownColor.BlanchedAlmond);

    public static XColor Blue => XColor.FromKnownColor(XKnownColor.Blue);

    public static XColor BlueViolet => XColor.FromKnownColor(XKnownColor.BlueViolet);

    public static XColor Brown => XColor.FromKnownColor(XKnownColor.Brown);

    public static XColor BurlyWood => XColor.FromKnownColor(XKnownColor.BurlyWood);

    public static XColor CadetBlue => XColor.FromKnownColor(XKnownColor.CadetBlue);

    public static XColor Chartreuse => XColor.FromKnownColor(XKnownColor.Chartreuse);

    public static XColor Chocolate => XColor.FromKnownColor(XKnownColor.Chocolate);

    public static XColor Coral => XColor.FromKnownColor(XKnownColor.Coral);

    public static XColor CornflowerBlue => XColor.FromKnownColor(XKnownColor.CornflowerBlue);

    public static XColor Cornsilk => XColor.FromKnownColor(XKnownColor.Cornsilk);

    public static XColor Crimson => XColor.FromKnownColor(XKnownColor.Crimson);

    public static XColor Cyan => XColor.FromKnownColor(XKnownColor.Cyan);

    public static XColor DarkBlue => XColor.FromKnownColor(XKnownColor.DarkBlue);

    public static XColor DarkCyan => XColor.FromKnownColor(XKnownColor.DarkCyan);

    public static XColor DarkGoldenrod => XColor.FromKnownColor(XKnownColor.DarkGoldenrod);

    public static XColor DarkGray => XColor.FromKnownColor(XKnownColor.DarkGray);

    public static XColor DarkGreen => XColor.FromKnownColor(XKnownColor.DarkGreen);

    public static XColor DarkKhaki => XColor.FromKnownColor(XKnownColor.DarkKhaki);

    public static XColor DarkMagenta => XColor.FromKnownColor(XKnownColor.DarkMagenta);

    public static XColor DarkOliveGreen => XColor.FromKnownColor(XKnownColor.DarkOliveGreen);

    public static XColor DarkOrange => XColor.FromKnownColor(XKnownColor.DarkOrange);

    public static XColor DarkOrchid => XColor.FromKnownColor(XKnownColor.DarkOrchid);

    public static XColor DarkRed => XColor.FromKnownColor(XKnownColor.DarkRed);

    public static XColor DarkSalmon => XColor.FromKnownColor(XKnownColor.DarkSalmon);

    public static XColor DarkSeaGreen => XColor.FromKnownColor(XKnownColor.DarkSeaGreen);

    public static XColor DarkSlateBlue => XColor.FromKnownColor(XKnownColor.DarkSlateBlue);

    public static XColor DarkSlateGray => XColor.FromKnownColor(XKnownColor.DarkSlateGray);

    public static XColor DarkTurquoise => XColor.FromKnownColor(XKnownColor.DarkTurquoise);

    public static XColor DarkViolet => XColor.FromKnownColor(XKnownColor.DarkViolet);

    public static XColor DeepPink => XColor.FromKnownColor(XKnownColor.DeepPink);

    public static XColor DeepSkyBlue => XColor.FromKnownColor(XKnownColor.DeepSkyBlue);

    public static XColor DimGray => XColor.FromKnownColor(XKnownColor.DimGray);

    public static XColor DodgerBlue => XColor.FromKnownColor(XKnownColor.DodgerBlue);

    public static XColor Firebrick => XColor.FromKnownColor(XKnownColor.Firebrick);

    public static XColor FloralWhite => XColor.FromKnownColor(XKnownColor.FloralWhite);

    public static XColor ForestGreen => XColor.FromKnownColor(XKnownColor.ForestGreen);

    public static XColor Fuchsia => XColor.FromKnownColor(XKnownColor.Fuchsia);

    public static XColor Gainsboro => XColor.FromKnownColor(XKnownColor.Gainsboro);

    public static XColor GhostWhite => XColor.FromKnownColor(XKnownColor.GhostWhite);

    public static XColor Gold => XColor.FromKnownColor(XKnownColor.Gold);

    public static XColor Goldenrod => XColor.FromKnownColor(XKnownColor.Goldenrod);

    public static XColor Gray => XColor.FromKnownColor(XKnownColor.Gray);

    public static XColor Green => XColor.FromKnownColor(XKnownColor.Green);

    public static XColor GreenYellow => XColor.FromKnownColor(XKnownColor.GreenYellow);

    public static XColor Honeydew => XColor.FromKnownColor(XKnownColor.Honeydew);

    public static XColor HotPink => XColor.FromKnownColor(XKnownColor.HotPink);

    public static XColor IndianRed => XColor.FromKnownColor(XKnownColor.IndianRed);

    public static XColor Indigo => XColor.FromKnownColor(XKnownColor.Indigo);

    public static XColor Ivory => XColor.FromKnownColor(XKnownColor.Ivory);

    public static XColor Khaki => XColor.FromKnownColor(XKnownColor.Khaki);

    public static XColor Lavender => XColor.FromKnownColor(XKnownColor.Lavender);

    public static XColor LavenderBlush => XColor.FromKnownColor(XKnownColor.LavenderBlush);

    public static XColor LawnGreen => XColor.FromKnownColor(XKnownColor.LawnGreen);

    public static XColor LemonChiffon => XColor.FromKnownColor(XKnownColor.LemonChiffon);

    public static XColor LightBlue => XColor.FromKnownColor(XKnownColor.LightBlue);

    public static XColor LightCoral => XColor.FromKnownColor(XKnownColor.LightCoral);

    public static XColor LightCyan => XColor.FromKnownColor(XKnownColor.LightCyan);

    public static XColor LightGoldenrodYellow => XColor.FromKnownColor(XKnownColor.LightGoldenrodYellow);

    public static XColor LightGray => XColor.FromKnownColor(XKnownColor.LightGray);

    public static XColor LightGreen => XColor.FromKnownColor(XKnownColor.LightGreen);

    public static XColor LightPink => XColor.FromKnownColor(XKnownColor.LightPink);

    public static XColor LightSalmon => XColor.FromKnownColor(XKnownColor.LightSalmon);

    public static XColor LightSeaGreen => XColor.FromKnownColor(XKnownColor.LightSeaGreen);

    public static XColor LightSkyBlue => XColor.FromKnownColor(XKnownColor.LightSkyBlue);

    public static XColor LightSlateGray => XColor.FromKnownColor(XKnownColor.LightSlateGray);

    public static XColor LightSteelBlue => XColor.FromKnownColor(XKnownColor.LightSteelBlue);

    public static XColor LightYellow => XColor.FromKnownColor(XKnownColor.LightYellow);

    public static XColor Lime => XColor.FromKnownColor(XKnownColor.Lime);

    public static XColor LimeGreen => XColor.FromKnownColor(XKnownColor.LimeGreen);

    public static XColor Linen => XColor.FromKnownColor(XKnownColor.Linen);

    public static XColor Magenta => XColor.FromKnownColor(XKnownColor.Magenta);

    public static XColor Maroon => XColor.FromKnownColor(XKnownColor.Maroon);

    public static XColor MediumAquamarine => XColor.FromKnownColor(XKnownColor.MediumAquamarine);

    public static XColor MediumBlue => XColor.FromKnownColor(XKnownColor.MediumBlue);

    public static XColor MediumOrchid => XColor.FromKnownColor(XKnownColor.MediumOrchid);

    public static XColor MediumPurple => XColor.FromKnownColor(XKnownColor.MediumPurple);

    public static XColor MediumSeaGreen => XColor.FromKnownColor(XKnownColor.MediumSeaGreen);

    public static XColor MediumSlateBlue => XColor.FromKnownColor(XKnownColor.MediumSlateBlue);

    public static XColor MediumSpringGreen => XColor.FromKnownColor(XKnownColor.MediumSpringGreen);

    public static XColor MediumTurquoise => XColor.FromKnownColor(XKnownColor.MediumTurquoise);

    public static XColor MediumVioletRed => XColor.FromKnownColor(XKnownColor.MediumVioletRed);

    public static XColor MidnightBlue => XColor.FromKnownColor(XKnownColor.MidnightBlue);

    public static XColor MintCream => XColor.FromKnownColor(XKnownColor.MintCream);

    public static XColor MistyRose => XColor.FromKnownColor(XKnownColor.MistyRose);

    public static XColor Moccasin => XColor.FromKnownColor(XKnownColor.Moccasin);

    public static XColor NavajoWhite => XColor.FromKnownColor(XKnownColor.NavajoWhite);

    public static XColor Navy => XColor.FromKnownColor(XKnownColor.Navy);

    public static XColor OldLace => XColor.FromKnownColor(XKnownColor.OldLace);

    public static XColor Olive => XColor.FromKnownColor(XKnownColor.Olive);

    public static XColor OliveDrab => XColor.FromKnownColor(XKnownColor.OliveDrab);

    public static XColor Orange => XColor.FromKnownColor(XKnownColor.Orange);

    public static XColor OrangeRed => XColor.FromKnownColor(XKnownColor.OrangeRed);

    public static XColor Orchid => XColor.FromKnownColor(XKnownColor.Orchid);

    public static XColor PaleGoldenrod => XColor.FromKnownColor(XKnownColor.PaleGoldenrod);

    public static XColor PaleGreen => XColor.FromKnownColor(XKnownColor.PaleGreen);

    public static XColor PaleTurquoise => XColor.FromKnownColor(XKnownColor.PaleTurquoise);

    public static XColor PaleVioletRed => XColor.FromKnownColor(XKnownColor.PaleVioletRed);

    public static XColor PapayaWhip => XColor.FromKnownColor(XKnownColor.PapayaWhip);

    public static XColor PeachPuff => XColor.FromKnownColor(XKnownColor.PeachPuff);

    public static XColor Peru => XColor.FromKnownColor(XKnownColor.Peru);

    public static XColor Pink => XColor.FromKnownColor(XKnownColor.Pink);

    public static XColor Plum => XColor.FromKnownColor(XKnownColor.Plum);

    public static XColor PowderBlue => XColor.FromKnownColor(XKnownColor.PowderBlue);

    public static XColor Purple => XColor.FromKnownColor(XKnownColor.Purple);

    public static XColor Red => XColor.FromKnownColor(XKnownColor.Red);

    public static XColor RosyBrown => XColor.FromKnownColor(XKnownColor.RosyBrown);

    public static XColor RoyalBlue => XColor.FromKnownColor(XKnownColor.RoyalBlue);

    public static XColor SaddleBrown => XColor.FromKnownColor(XKnownColor.SaddleBrown);

    public static XColor Salmon => XColor.FromKnownColor(XKnownColor.Salmon);

    public static XColor SandyBrown => XColor.FromKnownColor(XKnownColor.SandyBrown);

    public static XColor SeaGreen => XColor.FromKnownColor(XKnownColor.SeaGreen);

    public static XColor SeaShell => XColor.FromKnownColor(XKnownColor.SeaShell);

    public static XColor Sienna => XColor.FromKnownColor(XKnownColor.Sienna);

    public static XColor Silver => XColor.FromKnownColor(XKnownColor.Silver);

    public static XColor SkyBlue => XColor.FromKnownColor(XKnownColor.SkyBlue);

    public static XColor SlateBlue => XColor.FromKnownColor(XKnownColor.SlateBlue);

    public static XColor SlateGray => XColor.FromKnownColor(XKnownColor.SlateGray);

    public static XColor Snow => XColor.FromKnownColor(XKnownColor.Snow);

    public static XColor SpringGreen => XColor.FromKnownColor(XKnownColor.SpringGreen);

    public static XColor SteelBlue => XColor.FromKnownColor(XKnownColor.SteelBlue);

    public static XColor Tan => XColor.FromKnownColor(XKnownColor.Tan);

    public static XColor Teal => XColor.FromKnownColor(XKnownColor.Teal);

    public static XColor Thistle => XColor.FromKnownColor(XKnownColor.Thistle);

    public static XColor Tomato => XColor.FromKnownColor(XKnownColor.Tomato);

    public static XColor Transparent => XColor.FromKnownColor(XKnownColor.Transparent);

    public static XColor Turquoise => XColor.FromKnownColor(XKnownColor.Turquoise);

    public static XColor Violet => XColor.FromKnownColor(XKnownColor.Violet);

    public static XColor Wheat => XColor.FromKnownColor(XKnownColor.Wheat);

    public static XColor White => XColor.FromKnownColor(XKnownColor.White);

    public static XColor WhiteSmoke => XColor.FromKnownColor(XKnownColor.WhiteSmoke);

    public static XColor Yellow => XColor.FromKnownColor(XKnownColor.Yellow);

    public static XColor YellowGreen => XColor.FromKnownColor(XKnownColor.YellowGreen);
}

/// <summary>Pens one point wide in each named color. They are shared: copy one with <see cref="XPen.Clone"/> to change it.</summary>
public static class XPens
{
    private static readonly XPen?[] Made = new XPen?[XColors.Argb.Length];

    private static XPen Get(XKnownColor color) => Made[(int)color] ??= new XPen(XColor.FromKnownColor(color), 1, shared: true);

    public static XPen AliceBlue => Get(XKnownColor.AliceBlue);

    public static XPen AntiqueWhite => Get(XKnownColor.AntiqueWhite);

    public static XPen Aqua => Get(XKnownColor.Aqua);

    public static XPen Aquamarine => Get(XKnownColor.Aquamarine);

    public static XPen Azure => Get(XKnownColor.Azure);

    public static XPen Beige => Get(XKnownColor.Beige);

    public static XPen Bisque => Get(XKnownColor.Bisque);

    public static XPen Black => Get(XKnownColor.Black);

    public static XPen BlanchedAlmond => Get(XKnownColor.BlanchedAlmond);

    public static XPen Blue => Get(XKnownColor.Blue);

    public static XPen BlueViolet => Get(XKnownColor.BlueViolet);

    public static XPen Brown => Get(XKnownColor.Brown);

    public static XPen BurlyWood => Get(XKnownColor.BurlyWood);

    public static XPen CadetBlue => Get(XKnownColor.CadetBlue);

    public static XPen Chartreuse => Get(XKnownColor.Chartreuse);

    public static XPen Chocolate => Get(XKnownColor.Chocolate);

    public static XPen Coral => Get(XKnownColor.Coral);

    public static XPen CornflowerBlue => Get(XKnownColor.CornflowerBlue);

    public static XPen Cornsilk => Get(XKnownColor.Cornsilk);

    public static XPen Crimson => Get(XKnownColor.Crimson);

    public static XPen Cyan => Get(XKnownColor.Cyan);

    public static XPen DarkBlue => Get(XKnownColor.DarkBlue);

    public static XPen DarkCyan => Get(XKnownColor.DarkCyan);

    public static XPen DarkGoldenrod => Get(XKnownColor.DarkGoldenrod);

    public static XPen DarkGray => Get(XKnownColor.DarkGray);

    public static XPen DarkGreen => Get(XKnownColor.DarkGreen);

    public static XPen DarkKhaki => Get(XKnownColor.DarkKhaki);

    public static XPen DarkMagenta => Get(XKnownColor.DarkMagenta);

    public static XPen DarkOliveGreen => Get(XKnownColor.DarkOliveGreen);

    public static XPen DarkOrange => Get(XKnownColor.DarkOrange);

    public static XPen DarkOrchid => Get(XKnownColor.DarkOrchid);

    public static XPen DarkRed => Get(XKnownColor.DarkRed);

    public static XPen DarkSalmon => Get(XKnownColor.DarkSalmon);

    public static XPen DarkSeaGreen => Get(XKnownColor.DarkSeaGreen);

    public static XPen DarkSlateBlue => Get(XKnownColor.DarkSlateBlue);

    public static XPen DarkSlateGray => Get(XKnownColor.DarkSlateGray);

    public static XPen DarkTurquoise => Get(XKnownColor.DarkTurquoise);

    public static XPen DarkViolet => Get(XKnownColor.DarkViolet);

    public static XPen DeepPink => Get(XKnownColor.DeepPink);

    public static XPen DeepSkyBlue => Get(XKnownColor.DeepSkyBlue);

    public static XPen DimGray => Get(XKnownColor.DimGray);

    public static XPen DodgerBlue => Get(XKnownColor.DodgerBlue);

    public static XPen Firebrick => Get(XKnownColor.Firebrick);

    public static XPen FloralWhite => Get(XKnownColor.FloralWhite);

    public static XPen ForestGreen => Get(XKnownColor.ForestGreen);

    public static XPen Fuchsia => Get(XKnownColor.Fuchsia);

    public static XPen Gainsboro => Get(XKnownColor.Gainsboro);

    public static XPen GhostWhite => Get(XKnownColor.GhostWhite);

    public static XPen Gold => Get(XKnownColor.Gold);

    public static XPen Goldenrod => Get(XKnownColor.Goldenrod);

    public static XPen Gray => Get(XKnownColor.Gray);

    public static XPen Green => Get(XKnownColor.Green);

    public static XPen GreenYellow => Get(XKnownColor.GreenYellow);

    public static XPen Honeydew => Get(XKnownColor.Honeydew);

    public static XPen HotPink => Get(XKnownColor.HotPink);

    public static XPen IndianRed => Get(XKnownColor.IndianRed);

    public static XPen Indigo => Get(XKnownColor.Indigo);

    public static XPen Ivory => Get(XKnownColor.Ivory);

    public static XPen Khaki => Get(XKnownColor.Khaki);

    public static XPen Lavender => Get(XKnownColor.Lavender);

    public static XPen LavenderBlush => Get(XKnownColor.LavenderBlush);

    public static XPen LawnGreen => Get(XKnownColor.LawnGreen);

    public static XPen LemonChiffon => Get(XKnownColor.LemonChiffon);

    public static XPen LightBlue => Get(XKnownColor.LightBlue);

    public static XPen LightCoral => Get(XKnownColor.LightCoral);

    public static XPen LightCyan => Get(XKnownColor.LightCyan);

    public static XPen LightGoldenrodYellow => Get(XKnownColor.LightGoldenrodYellow);

    public static XPen LightGray => Get(XKnownColor.LightGray);

    public static XPen LightGreen => Get(XKnownColor.LightGreen);

    public static XPen LightPink => Get(XKnownColor.LightPink);

    public static XPen LightSalmon => Get(XKnownColor.LightSalmon);

    public static XPen LightSeaGreen => Get(XKnownColor.LightSeaGreen);

    public static XPen LightSkyBlue => Get(XKnownColor.LightSkyBlue);

    public static XPen LightSlateGray => Get(XKnownColor.LightSlateGray);

    public static XPen LightSteelBlue => Get(XKnownColor.LightSteelBlue);

    public static XPen LightYellow => Get(XKnownColor.LightYellow);

    public static XPen Lime => Get(XKnownColor.Lime);

    public static XPen LimeGreen => Get(XKnownColor.LimeGreen);

    public static XPen Linen => Get(XKnownColor.Linen);

    public static XPen Magenta => Get(XKnownColor.Magenta);

    public static XPen Maroon => Get(XKnownColor.Maroon);

    public static XPen MediumAquamarine => Get(XKnownColor.MediumAquamarine);

    public static XPen MediumBlue => Get(XKnownColor.MediumBlue);

    public static XPen MediumOrchid => Get(XKnownColor.MediumOrchid);

    public static XPen MediumPurple => Get(XKnownColor.MediumPurple);

    public static XPen MediumSeaGreen => Get(XKnownColor.MediumSeaGreen);

    public static XPen MediumSlateBlue => Get(XKnownColor.MediumSlateBlue);

    public static XPen MediumSpringGreen => Get(XKnownColor.MediumSpringGreen);

    public static XPen MediumTurquoise => Get(XKnownColor.MediumTurquoise);

    public static XPen MediumVioletRed => Get(XKnownColor.MediumVioletRed);

    public static XPen MidnightBlue => Get(XKnownColor.MidnightBlue);

    public static XPen MintCream => Get(XKnownColor.MintCream);

    public static XPen MistyRose => Get(XKnownColor.MistyRose);

    public static XPen Moccasin => Get(XKnownColor.Moccasin);

    public static XPen NavajoWhite => Get(XKnownColor.NavajoWhite);

    public static XPen Navy => Get(XKnownColor.Navy);

    public static XPen OldLace => Get(XKnownColor.OldLace);

    public static XPen Olive => Get(XKnownColor.Olive);

    public static XPen OliveDrab => Get(XKnownColor.OliveDrab);

    public static XPen Orange => Get(XKnownColor.Orange);

    public static XPen OrangeRed => Get(XKnownColor.OrangeRed);

    public static XPen Orchid => Get(XKnownColor.Orchid);

    public static XPen PaleGoldenrod => Get(XKnownColor.PaleGoldenrod);

    public static XPen PaleGreen => Get(XKnownColor.PaleGreen);

    public static XPen PaleTurquoise => Get(XKnownColor.PaleTurquoise);

    public static XPen PaleVioletRed => Get(XKnownColor.PaleVioletRed);

    public static XPen PapayaWhip => Get(XKnownColor.PapayaWhip);

    public static XPen PeachPuff => Get(XKnownColor.PeachPuff);

    public static XPen Peru => Get(XKnownColor.Peru);

    public static XPen Pink => Get(XKnownColor.Pink);

    public static XPen Plum => Get(XKnownColor.Plum);

    public static XPen PowderBlue => Get(XKnownColor.PowderBlue);

    public static XPen Purple => Get(XKnownColor.Purple);

    public static XPen Red => Get(XKnownColor.Red);

    public static XPen RosyBrown => Get(XKnownColor.RosyBrown);

    public static XPen RoyalBlue => Get(XKnownColor.RoyalBlue);

    public static XPen SaddleBrown => Get(XKnownColor.SaddleBrown);

    public static XPen Salmon => Get(XKnownColor.Salmon);

    public static XPen SandyBrown => Get(XKnownColor.SandyBrown);

    public static XPen SeaGreen => Get(XKnownColor.SeaGreen);

    public static XPen SeaShell => Get(XKnownColor.SeaShell);

    public static XPen Sienna => Get(XKnownColor.Sienna);

    public static XPen Silver => Get(XKnownColor.Silver);

    public static XPen SkyBlue => Get(XKnownColor.SkyBlue);

    public static XPen SlateBlue => Get(XKnownColor.SlateBlue);

    public static XPen SlateGray => Get(XKnownColor.SlateGray);

    public static XPen Snow => Get(XKnownColor.Snow);

    public static XPen SpringGreen => Get(XKnownColor.SpringGreen);

    public static XPen SteelBlue => Get(XKnownColor.SteelBlue);

    public static XPen Tan => Get(XKnownColor.Tan);

    public static XPen Teal => Get(XKnownColor.Teal);

    public static XPen Thistle => Get(XKnownColor.Thistle);

    public static XPen Tomato => Get(XKnownColor.Tomato);

    public static XPen Transparent => Get(XKnownColor.Transparent);

    public static XPen Turquoise => Get(XKnownColor.Turquoise);

    public static XPen Violet => Get(XKnownColor.Violet);

    public static XPen Wheat => Get(XKnownColor.Wheat);

    public static XPen White => Get(XKnownColor.White);

    public static XPen WhiteSmoke => Get(XKnownColor.WhiteSmoke);

    public static XPen Yellow => Get(XKnownColor.Yellow);

    public static XPen YellowGreen => Get(XKnownColor.YellowGreen);
}

/// <summary>Solid brushes in each named color. They are shared and cannot be changed.</summary>
public static class XBrushes
{
    private static readonly XSolidBrush?[] Made = new XSolidBrush?[XColors.Argb.Length];

    private static XSolidBrush Get(XKnownColor color) => Made[(int)color] ??= new XSolidBrush(XColor.FromKnownColor(color), shared: true);

    public static XSolidBrush AliceBlue => Get(XKnownColor.AliceBlue);

    public static XSolidBrush AntiqueWhite => Get(XKnownColor.AntiqueWhite);

    public static XSolidBrush Aqua => Get(XKnownColor.Aqua);

    public static XSolidBrush Aquamarine => Get(XKnownColor.Aquamarine);

    public static XSolidBrush Azure => Get(XKnownColor.Azure);

    public static XSolidBrush Beige => Get(XKnownColor.Beige);

    public static XSolidBrush Bisque => Get(XKnownColor.Bisque);

    public static XSolidBrush Black => Get(XKnownColor.Black);

    public static XSolidBrush BlanchedAlmond => Get(XKnownColor.BlanchedAlmond);

    public static XSolidBrush Blue => Get(XKnownColor.Blue);

    public static XSolidBrush BlueViolet => Get(XKnownColor.BlueViolet);

    public static XSolidBrush Brown => Get(XKnownColor.Brown);

    public static XSolidBrush BurlyWood => Get(XKnownColor.BurlyWood);

    public static XSolidBrush CadetBlue => Get(XKnownColor.CadetBlue);

    public static XSolidBrush Chartreuse => Get(XKnownColor.Chartreuse);

    public static XSolidBrush Chocolate => Get(XKnownColor.Chocolate);

    public static XSolidBrush Coral => Get(XKnownColor.Coral);

    public static XSolidBrush CornflowerBlue => Get(XKnownColor.CornflowerBlue);

    public static XSolidBrush Cornsilk => Get(XKnownColor.Cornsilk);

    public static XSolidBrush Crimson => Get(XKnownColor.Crimson);

    public static XSolidBrush Cyan => Get(XKnownColor.Cyan);

    public static XSolidBrush DarkBlue => Get(XKnownColor.DarkBlue);

    public static XSolidBrush DarkCyan => Get(XKnownColor.DarkCyan);

    public static XSolidBrush DarkGoldenrod => Get(XKnownColor.DarkGoldenrod);

    public static XSolidBrush DarkGray => Get(XKnownColor.DarkGray);

    public static XSolidBrush DarkGreen => Get(XKnownColor.DarkGreen);

    public static XSolidBrush DarkKhaki => Get(XKnownColor.DarkKhaki);

    public static XSolidBrush DarkMagenta => Get(XKnownColor.DarkMagenta);

    public static XSolidBrush DarkOliveGreen => Get(XKnownColor.DarkOliveGreen);

    public static XSolidBrush DarkOrange => Get(XKnownColor.DarkOrange);

    public static XSolidBrush DarkOrchid => Get(XKnownColor.DarkOrchid);

    public static XSolidBrush DarkRed => Get(XKnownColor.DarkRed);

    public static XSolidBrush DarkSalmon => Get(XKnownColor.DarkSalmon);

    public static XSolidBrush DarkSeaGreen => Get(XKnownColor.DarkSeaGreen);

    public static XSolidBrush DarkSlateBlue => Get(XKnownColor.DarkSlateBlue);

    public static XSolidBrush DarkSlateGray => Get(XKnownColor.DarkSlateGray);

    public static XSolidBrush DarkTurquoise => Get(XKnownColor.DarkTurquoise);

    public static XSolidBrush DarkViolet => Get(XKnownColor.DarkViolet);

    public static XSolidBrush DeepPink => Get(XKnownColor.DeepPink);

    public static XSolidBrush DeepSkyBlue => Get(XKnownColor.DeepSkyBlue);

    public static XSolidBrush DimGray => Get(XKnownColor.DimGray);

    public static XSolidBrush DodgerBlue => Get(XKnownColor.DodgerBlue);

    public static XSolidBrush Firebrick => Get(XKnownColor.Firebrick);

    public static XSolidBrush FloralWhite => Get(XKnownColor.FloralWhite);

    public static XSolidBrush ForestGreen => Get(XKnownColor.ForestGreen);

    public static XSolidBrush Fuchsia => Get(XKnownColor.Fuchsia);

    public static XSolidBrush Gainsboro => Get(XKnownColor.Gainsboro);

    public static XSolidBrush GhostWhite => Get(XKnownColor.GhostWhite);

    public static XSolidBrush Gold => Get(XKnownColor.Gold);

    public static XSolidBrush Goldenrod => Get(XKnownColor.Goldenrod);

    public static XSolidBrush Gray => Get(XKnownColor.Gray);

    public static XSolidBrush Green => Get(XKnownColor.Green);

    public static XSolidBrush GreenYellow => Get(XKnownColor.GreenYellow);

    public static XSolidBrush Honeydew => Get(XKnownColor.Honeydew);

    public static XSolidBrush HotPink => Get(XKnownColor.HotPink);

    public static XSolidBrush IndianRed => Get(XKnownColor.IndianRed);

    public static XSolidBrush Indigo => Get(XKnownColor.Indigo);

    public static XSolidBrush Ivory => Get(XKnownColor.Ivory);

    public static XSolidBrush Khaki => Get(XKnownColor.Khaki);

    public static XSolidBrush Lavender => Get(XKnownColor.Lavender);

    public static XSolidBrush LavenderBlush => Get(XKnownColor.LavenderBlush);

    public static XSolidBrush LawnGreen => Get(XKnownColor.LawnGreen);

    public static XSolidBrush LemonChiffon => Get(XKnownColor.LemonChiffon);

    public static XSolidBrush LightBlue => Get(XKnownColor.LightBlue);

    public static XSolidBrush LightCoral => Get(XKnownColor.LightCoral);

    public static XSolidBrush LightCyan => Get(XKnownColor.LightCyan);

    public static XSolidBrush LightGoldenrodYellow => Get(XKnownColor.LightGoldenrodYellow);

    public static XSolidBrush LightGray => Get(XKnownColor.LightGray);

    public static XSolidBrush LightGreen => Get(XKnownColor.LightGreen);

    public static XSolidBrush LightPink => Get(XKnownColor.LightPink);

    public static XSolidBrush LightSalmon => Get(XKnownColor.LightSalmon);

    public static XSolidBrush LightSeaGreen => Get(XKnownColor.LightSeaGreen);

    public static XSolidBrush LightSkyBlue => Get(XKnownColor.LightSkyBlue);

    public static XSolidBrush LightSlateGray => Get(XKnownColor.LightSlateGray);

    public static XSolidBrush LightSteelBlue => Get(XKnownColor.LightSteelBlue);

    public static XSolidBrush LightYellow => Get(XKnownColor.LightYellow);

    public static XSolidBrush Lime => Get(XKnownColor.Lime);

    public static XSolidBrush LimeGreen => Get(XKnownColor.LimeGreen);

    public static XSolidBrush Linen => Get(XKnownColor.Linen);

    public static XSolidBrush Magenta => Get(XKnownColor.Magenta);

    public static XSolidBrush Maroon => Get(XKnownColor.Maroon);

    public static XSolidBrush MediumAquamarine => Get(XKnownColor.MediumAquamarine);

    public static XSolidBrush MediumBlue => Get(XKnownColor.MediumBlue);

    public static XSolidBrush MediumOrchid => Get(XKnownColor.MediumOrchid);

    public static XSolidBrush MediumPurple => Get(XKnownColor.MediumPurple);

    public static XSolidBrush MediumSeaGreen => Get(XKnownColor.MediumSeaGreen);

    public static XSolidBrush MediumSlateBlue => Get(XKnownColor.MediumSlateBlue);

    public static XSolidBrush MediumSpringGreen => Get(XKnownColor.MediumSpringGreen);

    public static XSolidBrush MediumTurquoise => Get(XKnownColor.MediumTurquoise);

    public static XSolidBrush MediumVioletRed => Get(XKnownColor.MediumVioletRed);

    public static XSolidBrush MidnightBlue => Get(XKnownColor.MidnightBlue);

    public static XSolidBrush MintCream => Get(XKnownColor.MintCream);

    public static XSolidBrush MistyRose => Get(XKnownColor.MistyRose);

    public static XSolidBrush Moccasin => Get(XKnownColor.Moccasin);

    public static XSolidBrush NavajoWhite => Get(XKnownColor.NavajoWhite);

    public static XSolidBrush Navy => Get(XKnownColor.Navy);

    public static XSolidBrush OldLace => Get(XKnownColor.OldLace);

    public static XSolidBrush Olive => Get(XKnownColor.Olive);

    public static XSolidBrush OliveDrab => Get(XKnownColor.OliveDrab);

    public static XSolidBrush Orange => Get(XKnownColor.Orange);

    public static XSolidBrush OrangeRed => Get(XKnownColor.OrangeRed);

    public static XSolidBrush Orchid => Get(XKnownColor.Orchid);

    public static XSolidBrush PaleGoldenrod => Get(XKnownColor.PaleGoldenrod);

    public static XSolidBrush PaleGreen => Get(XKnownColor.PaleGreen);

    public static XSolidBrush PaleTurquoise => Get(XKnownColor.PaleTurquoise);

    public static XSolidBrush PaleVioletRed => Get(XKnownColor.PaleVioletRed);

    public static XSolidBrush PapayaWhip => Get(XKnownColor.PapayaWhip);

    public static XSolidBrush PeachPuff => Get(XKnownColor.PeachPuff);

    public static XSolidBrush Peru => Get(XKnownColor.Peru);

    public static XSolidBrush Pink => Get(XKnownColor.Pink);

    public static XSolidBrush Plum => Get(XKnownColor.Plum);

    public static XSolidBrush PowderBlue => Get(XKnownColor.PowderBlue);

    public static XSolidBrush Purple => Get(XKnownColor.Purple);

    public static XSolidBrush Red => Get(XKnownColor.Red);

    public static XSolidBrush RosyBrown => Get(XKnownColor.RosyBrown);

    public static XSolidBrush RoyalBlue => Get(XKnownColor.RoyalBlue);

    public static XSolidBrush SaddleBrown => Get(XKnownColor.SaddleBrown);

    public static XSolidBrush Salmon => Get(XKnownColor.Salmon);

    public static XSolidBrush SandyBrown => Get(XKnownColor.SandyBrown);

    public static XSolidBrush SeaGreen => Get(XKnownColor.SeaGreen);

    public static XSolidBrush SeaShell => Get(XKnownColor.SeaShell);

    public static XSolidBrush Sienna => Get(XKnownColor.Sienna);

    public static XSolidBrush Silver => Get(XKnownColor.Silver);

    public static XSolidBrush SkyBlue => Get(XKnownColor.SkyBlue);

    public static XSolidBrush SlateBlue => Get(XKnownColor.SlateBlue);

    public static XSolidBrush SlateGray => Get(XKnownColor.SlateGray);

    public static XSolidBrush Snow => Get(XKnownColor.Snow);

    public static XSolidBrush SpringGreen => Get(XKnownColor.SpringGreen);

    public static XSolidBrush SteelBlue => Get(XKnownColor.SteelBlue);

    public static XSolidBrush Tan => Get(XKnownColor.Tan);

    public static XSolidBrush Teal => Get(XKnownColor.Teal);

    public static XSolidBrush Thistle => Get(XKnownColor.Thistle);

    public static XSolidBrush Tomato => Get(XKnownColor.Tomato);

    public static XSolidBrush Transparent => Get(XKnownColor.Transparent);

    public static XSolidBrush Turquoise => Get(XKnownColor.Turquoise);

    public static XSolidBrush Violet => Get(XKnownColor.Violet);

    public static XSolidBrush Wheat => Get(XKnownColor.Wheat);

    public static XSolidBrush White => Get(XKnownColor.White);

    public static XSolidBrush WhiteSmoke => Get(XKnownColor.WhiteSmoke);

    public static XSolidBrush Yellow => Get(XKnownColor.Yellow);

    public static XSolidBrush YellowGreen => Get(XKnownColor.YellowGreen);
}
