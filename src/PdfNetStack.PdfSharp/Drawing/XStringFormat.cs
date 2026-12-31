namespace PdfSharp.Drawing;

/// <summary>Where a line of text sits in its rectangle, or around its point.</summary>
public class XStringFormat
{
    public XStringAlignment Alignment { get; set; }

    public XLineAlignment LineAlignment { get; set; }

    // PDFsharp 1.x names; XStringFormats has them all.
    public static XStringFormat Default => XStringFormats.Default;

    public static XStringFormat TopLeft => XStringFormats.TopLeft;

    public static XStringFormat Center => XStringFormats.Center;

    public static XStringFormat TopCenter => XStringFormats.TopCenter;

    public static XStringFormat BottomCenter => XStringFormats.BottomCenter;
}

/// <summary>The usual text positions.</summary>
public static class XStringFormats
{
    /// <summary>From the point, on the baseline.</summary>
    public static XStringFormat Default => BaseLineLeft;

    public static XStringFormat BaseLineLeft => Create(XStringAlignment.Near, XLineAlignment.BaseLine);

    public static XStringFormat TopLeft => Create(XStringAlignment.Near, XLineAlignment.Near);

    public static XStringFormat CenterLeft => Create(XStringAlignment.Near, XLineAlignment.Center);

    public static XStringFormat BottomLeft => Create(XStringAlignment.Near, XLineAlignment.Far);

    public static XStringFormat BaseLineCenter => Create(XStringAlignment.Center, XLineAlignment.BaseLine);

    public static XStringFormat TopCenter => Create(XStringAlignment.Center, XLineAlignment.Near);

    public static XStringFormat Center => Create(XStringAlignment.Center, XLineAlignment.Center);

    public static XStringFormat BottomCenter => Create(XStringAlignment.Center, XLineAlignment.Far);

    public static XStringFormat BaseLineRight => Create(XStringAlignment.Far, XLineAlignment.BaseLine);

    public static XStringFormat TopRight => Create(XStringAlignment.Far, XLineAlignment.Near);

    public static XStringFormat CenterRight => Create(XStringAlignment.Far, XLineAlignment.Center);

    public static XStringFormat BottomRight => Create(XStringAlignment.Far, XLineAlignment.Far);

    private static XStringFormat Create(XStringAlignment alignment, XLineAlignment lineAlignment) =>
        new() { Alignment = alignment, LineAlignment = lineAlignment };
}
