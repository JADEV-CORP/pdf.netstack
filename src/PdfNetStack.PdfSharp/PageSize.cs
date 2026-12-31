using PdfSharp.Drawing;

namespace PdfSharp;

/// <summary>Which side of the page is longer.</summary>
public enum PageOrientation
{
    Portrait = 0,
    Landscape = 1,
}

/// <summary>The standard paper sizes.</summary>
public enum PageSize
{
    Undefined = 0,
    A0 = 1,
    A1 = 2,
    A2 = 3,
    A3 = 4,
    A4 = 5,
    A5 = 6,
    RA0 = 7,
    RA1 = 8,
    RA2 = 9,
    RA3 = 10,
    RA4 = 11,
    RA5 = 12,
    B0 = 13,
    B1 = 14,
    B2 = 15,
    B3 = 16,
    B4 = 17,
    B5 = 18,
    Quarto = 100,
    Foolscap = 101,
    Executive = 102,
    GovernmentLetter = 103,
    Letter = 104,
    Legal = 105,
    Ledger = 106,
    Tabloid = 107,
    Post = 108,
    Crown = 109,
    LargePost = 110,
    Demy = 111,
    Medium = 112,
    Royal = 113,
    Elephant = 114,
    DoubleDemy = 115,
    QuadDemy = 116,
    STMT = 117,
    Folio = 120,
    Statement = 121,
    Size10x14 = 122,
}

/// <summary>Paper sizes in points.</summary>
public static class PageSizeConverter
{
    /// <summary>The portrait size, in whole points.</summary>
    public static XSize ToSize(PageSize value) => value switch
    {
        PageSize.A0 => new(2384, 3370),
        PageSize.A1 => new(1684, 2384),
        PageSize.A2 => new(1191, 1684),
        PageSize.A3 => new(842, 1191),
        PageSize.A4 => new(595, 842),
        PageSize.A5 => new(420, 595),
        PageSize.RA0 => new(2438, 3458),
        PageSize.RA1 => new(1729, 2438),
        PageSize.RA2 => new(1219, 1729),
        PageSize.RA3 => new(865, 1219),
        PageSize.RA4 => new(609, 865),
        PageSize.RA5 => new(433, 609),
        PageSize.B0 => new(2835, 4008),
        PageSize.B1 => new(2004, 2835),
        PageSize.B2 => new(1417, 2004),
        PageSize.B3 => new(1001, 1417),
        PageSize.B4 => new(709, 1001),
        PageSize.B5 => new(499, 709),
        PageSize.Quarto => new(576, 720),
        PageSize.Foolscap => new(576, 936),
        PageSize.Executive => new(540, 720),
        PageSize.GovernmentLetter => new(576, 756),
        PageSize.Letter => new(612, 792),
        PageSize.Legal => new(612, 1008),
        PageSize.Ledger => new(1224, 792),
        PageSize.Tabloid => new(792, 1224),
        PageSize.Post => new(1126, 1386),
        PageSize.Crown => new(1440, 1080),
        PageSize.LargePost => new(1188, 1512),
        PageSize.Demy => new(1260, 1584),
        PageSize.Medium => new(1296, 1656),
        PageSize.Royal => new(1440, 1800),
        PageSize.Elephant => new(1565, 2016),
        PageSize.DoubleDemy => new(1692, 2520),
        PageSize.QuadDemy => new(2520, 3240),
        PageSize.STMT or PageSize.Statement => new(396, 612),
        PageSize.Folio => new(612, 936),
        PageSize.Size10x14 => new(720, 1008),
        _ => throw new ArgumentException($"There is no size for {value}.", nameof(value)),
    };
}

/// <summary>How the viewer turns a page.</summary>
public enum PageRotation
{
    None = 0,
    Rotate90DegreesRight = 90,
    RotateUpsideDown = 180,
    Rotate90DegreesLeft = 270,
}
