namespace PdfSharp.Drawing.Layout;

/// <summary>How the lines of a paragraph are aligned.</summary>
public enum XParagraphAlignment
{
    Default = 0,
    Left = 1,
    Center = 2,
    Right = 3,
    Justify = 4,
}

/// <summary>Draws text in a rectangle, broken into lines between words. Lines that do not fit in the height are left out.</summary>
public class XTextFormatter
{
    private readonly XGraphics _gfx;

    public XTextFormatter(XGraphics gfx) => _gfx = gfx ?? throw new ArgumentNullException(nameof(gfx));

    public XParagraphAlignment Alignment { get; set; } = XParagraphAlignment.Left;

    /// <summary>The text last drawn.</summary>
    public string Text { get; set; } = "";

    /// <summary>The font last drawn with.</summary>
    public XFont? Font { get; set; }

    /// <summary>The rectangle last drawn in.</summary>
    public XRect LayoutRectangle { get; set; }

    public void DrawString(string text, XFont font, XBrush brush, XRect layoutRectangle) =>
        DrawString(text, font, brush, layoutRectangle, XStringFormats.TopLeft);

    /// <param name="text">The text. Line breaks in it are kept.</param>
    /// <param name="font">The font.</param>
    /// <param name="brush">The brush.</param>
    /// <param name="layoutRectangle">Where to draw.</param>
    /// <param name="format">Must be top left: <see cref="Alignment"/> aligns the lines.</param>
    public void DrawString(string text, XFont font, XBrush brush, XRect layoutRectangle, XStringFormat format)
    {
        Compat.ThrowIfNull(text, nameof(text));
        Compat.ThrowIfNull(font, nameof(font));
        Compat.ThrowIfNull(brush, nameof(brush));
        Compat.ThrowIfNull(format, nameof(format));
        if (format.Alignment != XStringAlignment.Near || format.LineAlignment != XLineAlignment.Near)
        {
            throw new ArgumentException("Only XStringFormats.TopLeft is supported. Set Alignment to align the lines.", nameof(format));
        }

        (Text, Font, LayoutRectangle) = (text, font, layoutRectangle);
        // As wide as a no-break space, which is what PDFsharp measures; the same as a space in nearly every font.
        double space = _gfx.MeasureString("\u00A0", font).Width;
        double lastTop = layoutRectangle.Height - font.Ascent - font.Descent;
        double y = 0;
        foreach (string paragraph in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            List<Line> lines = Break(paragraph, font, layoutRectangle.Width, space);
            for (int i = 0; i < lines.Count; i++)
            {
                if (y > 0 && y > lastTop) return;
                Draw(lines[i], font, brush, layoutRectangle, y, space, isLast: i == lines.Count - 1);
                y += font.GetHeight();
            }
        }
    }

    private sealed class Line
    {
        public List<(string Text, double Width)> Words { get; } = [];

        public double Width { get; set; }
    }

    private List<Line> Break(string paragraph, XFont font, double width, double space)
    {
        var line = new Line();
        var lines = new List<Line> { line };
        foreach (string word in paragraph.Split(' ', '\t'))
        {
            double wordWidth = _gfx.MeasureString(word, font).Width;
            double joined = line.Words.Count == 0 ? wordWidth : line.Width + space + wordWidth;
            if (line.Words.Count > 0 && joined > width)
            {
                lines.Add(line = new Line());
                joined = wordWidth;
            }

            line.Words.Add((word, wordWidth));
            line.Width = joined;
        }

        return lines;
    }

    private void Draw(Line line, XFont font, XBrush brush, XRect area, double y, double space, bool isLast)
    {
        double free = area.Width - line.Width;
        double top = area.Y + y;
        double x = area.X + Alignment switch
        {
            XParagraphAlignment.Center => free / 2,
            XParagraphAlignment.Right => free,
            _ => 0,
        };
        double gap = space;
        if (Alignment == XParagraphAlignment.Justify && !isLast && line.Words.Count > 1) gap += free / (line.Words.Count - 1);

        // One string for the line when its own spaces are as wide as they should be: smaller, and read back as one line.
        if (gap.Equals(_gfx.MeasureString(" ", font).Width))
        {
            _gfx.DrawString(string.Join(" ", line.Words.Select(w => w.Text)), font, brush, x, top, XStringFormats.TopLeft);
            return;
        }

        foreach ((string word, double width) in line.Words)
        {
            _gfx.DrawString(word, font, brush, x, top, XStringFormats.TopLeft);
            x += width + gap;
        }
    }
}
