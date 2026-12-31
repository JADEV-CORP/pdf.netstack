namespace PdfSharp.Drawing;

/// <summary>The unit a surface is measured in.</summary>
public enum XGraphicsUnit
{
    Point = 0,
    Inch = 1,
    Millimeter = 2,
    Centimeter = 3,

    /// <summary>1/96 inch.</summary>
    Presentation = 4,
}

/// <summary>Where the y axis points. Only <see cref="Downwards"/> can be drawn with.</summary>
public enum XPageDirection
{
    Downwards = 0,
    Upwards = 1,
}

/// <summary>How new drawing joins what a page already shows.</summary>
public enum XGraphicsPdfPageOptions
{
    /// <summary>On top of it.</summary>
    Append = 0,

    /// <summary>Under it.</summary>
    Prepend = 1,

    /// <summary>In place of it.</summary>
    Replace = 2,
}

/// <summary>Kept for code that sets it. A PDF viewer decides how it smooths.</summary>
public enum XSmoothingMode
{
    Invalid = -1,
    Default = 0,
    HighSpeed = 1,
    HighQuality = 2,
    None = 3,
    AntiAlias = 4,
}

/// <summary>Whether a transform applies before (Prepend) or after (Append) the current one.</summary>
public enum XMatrixOrder
{
    Prepend = 0,
    Append = 1,
}

/// <summary>What counts as inside a path that crosses itself.</summary>
public enum XFillMode
{
    /// <summary>The even-odd rule.</summary>
    Alternate = 0,

    /// <summary>The nonzero winding rule.</summary>
    Winding = 1,
}

/// <summary>The direction of an arc between two points.</summary>
public enum XSweepDirection
{
    Counterclockwise = 0,
    Clockwise = 1,
}

/// <summary>The shape of the ends of a line.</summary>
public enum XLineCap
{
    Flat = 0,
    Round = 1,
    Square = 2,
}

/// <summary>The shape of the corners of a line.</summary>
public enum XLineJoin
{
    Miter = 0,
    Round = 1,
    Bevel = 2,
}

/// <summary>A dash pattern, in multiples of the pen width.</summary>
public enum XDashStyle
{
    Solid = 0,
    Dash = 1,
    Dot = 2,
    DashDot = 3,
    DashDotDot = 4,
    Custom = 5,
}

/// <summary>The direction of a gradient across a rectangle.</summary>
public enum XLinearGradientMode
{
    Horizontal = 0,
    Vertical = 1,

    /// <summary>From the top left corner to the bottom right.</summary>
    ForwardDiagonal = 2,

    /// <summary>From the top right corner to the bottom left.</summary>
    BackwardDiagonal = 3,
}

/// <summary>The space a color was given in.</summary>
public enum XColorSpace
{
    Rgb = 0,
    Cmyk = 1,
    GrayScale = 2,
}

/// <summary>Where text sits across its layout rectangle.</summary>
public enum XStringAlignment
{
    Near = 0,
    Center = 1,
    Far = 2,
}

/// <summary>Where text sits down its layout rectangle.</summary>
public enum XLineAlignment
{
    Near = 0,
    Center = 1,
    Far = 2,

    /// <summary>The baseline is at the top of the rectangle.</summary>
    BaseLine = 3,
}

/// <summary>Style of a font.</summary>
[Flags]
public enum XFontStyleEx
{
    Regular = 0,
    Bold = 1,
    Italic = 2,
    BoldItalic = 3,
    Underline = 4,
    Strikeout = 8,
}

/// <summary>Styles made by drawing a face that lacks them differently.</summary>
[Flags]
public enum XStyleSimulations
{
    None = 0,
    BoldSimulation = 1,
    ItalicSimulation = 2,
    BoldItalicSimulation = 3,
}
