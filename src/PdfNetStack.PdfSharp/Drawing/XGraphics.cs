using PdfSharp.Pdf;

namespace PdfSharp.Drawing;

/// <summary>
/// Draws on a page or a form. The origin is the top left corner and y points down. What is drawn is
/// written when the graphics is disposed or the document saved.
/// </summary>
public sealed class XGraphics : IDisposable
{
    private readonly CoreDrawing.PdfGraphics? _core;
    private readonly PdfDocument? _document;
    private readonly double _pageHeight;
    private readonly Stack<XMatrix> _saved = new();
    private XMatrix _transform;

    private XGraphics(CoreDrawing.PdfGraphics? core, PdfDocument? document, PdfPage? page, XSize size, XGraphicsUnit unit, XPageDirection direction)
    {
        if (direction != XPageDirection.Downwards) throw new NotSupportedException("Only XPageDirection.Downwards is supported.");
        _core = core;
        _document = document;
        _pageHeight = size.Height;
        PdfPage = page;
        PageUnit = unit;
        double scale = XUnit.PointsPer(unit);
        PageSize = new XSize(size.Width / scale, size.Height / scale);
        Transformer = new SpaceTransformer(this);
        if (scale != 1) core?.ScaleTransform(scale, scale);
    }

    /// <summary>The page drawn on, or null for a form or a measuring context.</summary>
    public PdfPage? PdfPage { get; }

    public XGraphicsUnit PageUnit { get; }

    public XPageDirection PageDirection => XPageDirection.Downwards;

    /// <summary>The size of the surface, in <see cref="PageUnit"/>.</summary>
    public XSize PageSize { get; }

    /// <summary>Kept for code that sets it: a PDF viewer decides how it smooths.</summary>
    public XSmoothingMode SmoothingMode { get; set; }

    /// <summary>The current transform from drawing coordinates to the surface.</summary>
    public XMatrix Transform => _transform;

    /// <summary>How many states are saved.</summary>
    public int GraphicsStateLevel => _saved.Count;

    public SpaceTransformer Transformer { get; }

    private PdfColorMode ColorMode => _document?.Options.ColorMode ?? PdfColorMode.Rgb;

    public static XGraphics FromPdfPage(PdfPage page) => FromPdfPage(page, XGraphicsPdfPageOptions.Append, XGraphicsUnit.Point, XPageDirection.Downwards);

    public static XGraphics FromPdfPage(PdfPage page, XGraphicsUnit unit) => FromPdfPage(page, XGraphicsPdfPageOptions.Append, unit, XPageDirection.Downwards);

    public static XGraphics FromPdfPage(PdfPage page, XPageDirection pageDirection) => FromPdfPage(page, XGraphicsPdfPageOptions.Append, XGraphicsUnit.Point, pageDirection);

    public static XGraphics FromPdfPage(PdfPage page, XGraphicsPdfPageOptions options) => FromPdfPage(page, options, XGraphicsUnit.Point, XPageDirection.Downwards);

    public static XGraphics FromPdfPage(PdfPage page, XGraphicsPdfPageOptions options, XPageDirection pageDirection) => FromPdfPage(page, options, XGraphicsUnit.Point, pageDirection);

    public static XGraphics FromPdfPage(PdfPage page, XGraphicsPdfPageOptions options, XGraphicsUnit unit) => FromPdfPage(page, options, unit, XPageDirection.Downwards);

    /// <exception cref="InvalidOperationException">The page is not in a document yet.</exception>
    public static XGraphics FromPdfPage(PdfPage page, XGraphicsPdfPageOptions options, XGraphicsUnit unit, XPageDirection pageDirection)
    {
        Compat.ThrowIfNull(page, nameof(page));
        Core.PdfPage core = page.Core ?? throw new InvalidOperationException("Add the page to a document before drawing on it.");
        if (options == XGraphicsPdfPageOptions.Replace) core.Dictionary.Remove("Contents");
        CoreDrawing.PdfGraphics graphics = core.CreateGraphics(
            options == XGraphicsPdfPageOptions.Prepend ? CoreDrawing.PdfGraphicsLayer.Background : CoreDrawing.PdfGraphicsLayer.Foreground);
        return new XGraphics(graphics, page.Owner, page, new XSize(core.Width, core.Height), unit, pageDirection);
    }

    /// <summary>Draws into a form, which can then be placed with <see cref="DrawImage(XImage, double, double)"/>.</summary>
    public static XGraphics FromForm(XForm form)
    {
        Compat.ThrowIfNull(form, nameof(form));
        return new XGraphics(form.Form.CreateGraphics(), form.Document, null, form.Size, XGraphicsUnit.Point, XPageDirection.Downwards);
    }

    /// <summary>A surface for measuring text before there is a page. Drawing on it has no effect.</summary>
    public static XGraphics CreateMeasureContext(XSize size, XGraphicsUnit pageUnit, XPageDirection pageDirection) =>
        new(null, null, null, size, pageUnit, pageDirection);

    // ----- Lines and curves

    public void DrawLine(XPen pen, XPoint pt1, XPoint pt2) => DrawLine(pen, pt1.X, pt1.Y, pt2.X, pt2.Y);

    public void DrawLine(XPen pen, double x1, double y1, double x2, double y2) => Stroke(pen, p => p.AddLine(x1, y1, x2, y2));

    public void DrawLines(XPen pen, XPoint[] points) => Stroke(pen, p => p.AddLines(points));

    public void DrawLines(XPen pen, double x, double y, params double[] value)
    {
        Compat.ThrowIfNull(value, nameof(value));
        if (value.Length % 2 != 0) throw new ArgumentException("Points come in pairs of numbers.", nameof(value));
        DrawLines(pen, [new XPoint(x, y), .. Enumerable.Range(0, value.Length / 2).Select(i => new XPoint(value[2 * i], value[2 * i + 1]))]);
    }

    public void DrawBezier(XPen pen, XPoint pt1, XPoint pt2, XPoint pt3, XPoint pt4) => Stroke(pen, p => p.AddBezier(pt1, pt2, pt3, pt4));

    public void DrawBezier(XPen pen, double x1, double y1, double x2, double y2, double x3, double y3, double x4, double y4) =>
        Stroke(pen, p => p.AddBezier(x1, y1, x2, y2, x3, y3, x4, y4));

    public void DrawBeziers(XPen pen, XPoint[] points) => Stroke(pen, p => p.AddBeziers(points));

    public void DrawCurve(XPen pen, XPoint[] points) => DrawCurve(pen, points, 0.5);

    public void DrawCurve(XPen pen, XPoint[] points, double tension) => Stroke(pen, p => p.AddCurve(points, tension));

    public void DrawCurve(XPen pen, XPoint[] points, int offset, int numberOfSegments, double tension) =>
        Stroke(pen, p => p.AddCurve(points, offset, numberOfSegments, tension));

    public void DrawArc(XPen pen, XRect rect, double startAngle, double sweepAngle) => DrawArc(pen, rect.X, rect.Y, rect.Width, rect.Height, startAngle, sweepAngle);

    public void DrawArc(XPen pen, double x, double y, double width, double height, double startAngle, double sweepAngle) =>
        Stroke(pen, p => p.AddArc(x, y, width, height, startAngle, sweepAngle));

    // ----- Closed shapes

    public void DrawRectangle(XPen pen, XRect rect) => Stroke(pen, p => p.AddRectangle(rect));

    public void DrawRectangle(XPen pen, double x, double y, double width, double height) => Stroke(pen, p => p.AddRectangle(x, y, width, height));

    public void DrawRectangle(XBrush brush, XRect rect) => Fill(brush, p => p.AddRectangle(rect));

    public void DrawRectangle(XBrush brush, double x, double y, double width, double height) => Fill(brush, p => p.AddRectangle(x, y, width, height));

    public void DrawRectangle(XPen? pen, XBrush? brush, XRect rect) => Paint(pen, brush, p => p.AddRectangle(rect));

    public void DrawRectangle(XPen? pen, XBrush? brush, double x, double y, double width, double height) =>
        Paint(pen, brush, p => p.AddRectangle(x, y, width, height));

    public void DrawRectangles(XPen pen, XRect[] rectangles) => Stroke(pen, p => p.AddRectangles(rectangles));

    public void DrawRectangles(XBrush brush, XRect[] rectangles) => Fill(brush, p => p.AddRectangles(rectangles), XFillMode.Winding);

    public void DrawRectangles(XPen? pen, XBrush? brush, XRect[] rectangles) => Paint(pen, brush, p => p.AddRectangles(rectangles), XFillMode.Winding);

    public void DrawRoundedRectangle(XPen pen, XRect rect, XSize ellipseSize) =>
        DrawRoundedRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height, ellipseSize.Width, ellipseSize.Height);

    public void DrawRoundedRectangle(XPen pen, double x, double y, double width, double height, double ellipseWidth, double ellipseHeight) =>
        Stroke(pen, p => p.AddRoundedRectangle(x, y, width, height, ellipseWidth, ellipseHeight));

    public void DrawRoundedRectangle(XBrush brush, XRect rect, XSize ellipseSize) =>
        DrawRoundedRectangle(brush, rect.X, rect.Y, rect.Width, rect.Height, ellipseSize.Width, ellipseSize.Height);

    public void DrawRoundedRectangle(XBrush brush, double x, double y, double width, double height, double ellipseWidth, double ellipseHeight) =>
        Fill(brush, p => p.AddRoundedRectangle(x, y, width, height, ellipseWidth, ellipseHeight));

    public void DrawRoundedRectangle(XPen? pen, XBrush? brush, XRect rect, XSize ellipseSize) =>
        DrawRoundedRectangle(pen, brush, rect.X, rect.Y, rect.Width, rect.Height, ellipseSize.Width, ellipseSize.Height);

    public void DrawRoundedRectangle(XPen? pen, XBrush? brush, double x, double y, double width, double height, double ellipseWidth, double ellipseHeight) =>
        Paint(pen, brush, p => p.AddRoundedRectangle(x, y, width, height, ellipseWidth, ellipseHeight));

    public void DrawEllipse(XPen pen, XRect rect) => Stroke(pen, p => p.AddEllipse(rect));

    public void DrawEllipse(XPen pen, double x, double y, double width, double height) => Stroke(pen, p => p.AddEllipse(x, y, width, height));

    public void DrawEllipse(XBrush brush, XRect rect) => Fill(brush, p => p.AddEllipse(rect));

    public void DrawEllipse(XBrush brush, double x, double y, double width, double height) => Fill(brush, p => p.AddEllipse(x, y, width, height));

    public void DrawEllipse(XPen? pen, XBrush? brush, XRect rect) => Paint(pen, brush, p => p.AddEllipse(rect));

    public void DrawEllipse(XPen? pen, XBrush? brush, double x, double y, double width, double height) =>
        Paint(pen, brush, p => p.AddEllipse(x, y, width, height));

    public void DrawPolygon(XPen pen, XPoint[] points) => Stroke(pen, p => p.AddPolygon(points));

    public void DrawPolygon(XBrush brush, XPoint[] points, XFillMode fillmode) => Fill(brush, p => p.AddPolygon(points), fillmode);

    public void DrawPolygon(XPen? pen, XBrush? brush, XPoint[] points, XFillMode fillmode) => Paint(pen, brush, p => p.AddPolygon(points), fillmode);

    public void DrawPie(XPen pen, XRect rect, double startAngle, double sweepAngle) => Stroke(pen, p => p.AddPie(rect, startAngle, sweepAngle));

    public void DrawPie(XPen pen, double x, double y, double width, double height, double startAngle, double sweepAngle) =>
        Stroke(pen, p => p.AddPie(x, y, width, height, startAngle, sweepAngle));

    public void DrawPie(XBrush brush, XRect rect, double startAngle, double sweepAngle) => Fill(brush, p => p.AddPie(rect, startAngle, sweepAngle));

    public void DrawPie(XBrush brush, double x, double y, double width, double height, double startAngle, double sweepAngle) =>
        Fill(brush, p => p.AddPie(x, y, width, height, startAngle, sweepAngle));

    public void DrawPie(XPen? pen, XBrush? brush, XRect rect, double startAngle, double sweepAngle) =>
        Paint(pen, brush, p => p.AddPie(rect, startAngle, sweepAngle));

    public void DrawPie(XPen? pen, XBrush? brush, double x, double y, double width, double height, double startAngle, double sweepAngle) =>
        Paint(pen, brush, p => p.AddPie(x, y, width, height, startAngle, sweepAngle));

    public void DrawClosedCurve(XPen pen, XPoint[] points) => DrawClosedCurve(pen, points, 0.5);

    public void DrawClosedCurve(XPen pen, XPoint[] points, double tension) => Stroke(pen, p => p.AddClosedCurve(points, tension));

    public void DrawClosedCurve(XBrush brush, XPoint[] points) => DrawClosedCurve(brush, points, XFillMode.Alternate, 0.5);

    public void DrawClosedCurve(XBrush brush, XPoint[] points, XFillMode fillmode) => DrawClosedCurve(brush, points, fillmode, 0.5);

    public void DrawClosedCurve(XBrush brush, XPoint[] points, XFillMode fillmode, double tension) =>
        Fill(brush, p => p.AddClosedCurve(points, tension), fillmode);

    public void DrawClosedCurve(XPen? pen, XBrush? brush, XPoint[] points) => DrawClosedCurve(pen, brush, points, XFillMode.Alternate, 0.5);

    public void DrawClosedCurve(XPen? pen, XBrush? brush, XPoint[] points, XFillMode fillmode) => DrawClosedCurve(pen, brush, points, fillmode, 0.5);

    public void DrawClosedCurve(XPen? pen, XBrush? brush, XPoint[] points, XFillMode fillmode, double tension) =>
        Paint(pen, brush, p => p.AddClosedCurve(points, tension), fillmode);

    public void DrawPath(XPen pen, XGraphicsPath path)
    {
        Compat.ThrowIfNull(pen, nameof(pen));
        DrawPath(pen, null, path);
    }

    public void DrawPath(XBrush brush, XGraphicsPath path)
    {
        Compat.ThrowIfNull(brush, nameof(brush));
        DrawPath(null, brush, path);
    }

    public void DrawPath(XPen? pen, XBrush? brush, XGraphicsPath path)
    {
        Compat.ThrowIfNull(path, nameof(path));
        if (pen is null && brush is null) throw new ArgumentNullException(nameof(pen), "A pen or a brush is needed.");
        _core?.DrawPath(pen?.ToCore(ColorMode), brush?.ToCore(ColorMode), path.ToCore());
    }

    private void Stroke(XPen pen, Action<XGraphicsPath> build)
    {
        Compat.ThrowIfNull(pen, nameof(pen));
        Paint(pen, null, build);
    }

    private void Fill(XBrush brush, Action<XGraphicsPath> build, XFillMode fillMode = XFillMode.Alternate)
    {
        Compat.ThrowIfNull(brush, nameof(brush));
        Paint(null, brush, build, fillMode);
    }

    private void Paint(XPen? pen, XBrush? brush, Action<XGraphicsPath> build, XFillMode fillMode = XFillMode.Alternate)
    {
        var path = new XGraphicsPath { FillMode = fillMode };
        build(path);
        DrawPath(pen, brush, path);
    }

    // ----- Text

    /// <summary>Draws a line of text from a point on its baseline.</summary>
    public void DrawString(string s, XFont font, XBrush brush, XPoint point) => DrawString(s, font, brush, new XRect(point.X, point.Y, 0, 0), XStringFormats.Default);

    public void DrawString(string s, XFont font, XBrush brush, XPoint point, XStringFormat format) => DrawString(s, font, brush, new XRect(point.X, point.Y, 0, 0), format);

    public void DrawString(string s, XFont font, XBrush brush, double x, double y) => DrawString(s, font, brush, new XRect(x, y, 0, 0), XStringFormats.Default);

    public void DrawString(string s, XFont font, XBrush brush, double x, double y, XStringFormat format) => DrawString(s, font, brush, new XRect(x, y, 0, 0), format);

    public void DrawString(string s, XFont font, XBrush brush, XRect layoutRectangle) => DrawString(s, font, brush, layoutRectangle, XStringFormats.Default);

    /// <summary>Draws one line of text placed in a rectangle. It is not wrapped: see <see cref="Layout.XTextFormatter"/>.</summary>
    public void DrawString(string s, XFont font, XBrush brush, XRect layoutRectangle, XStringFormat format)
    {
        Compat.ThrowIfNull(s, nameof(s));
        Compat.ThrowIfNull(font, nameof(font));
        Compat.ThrowIfNull(brush, nameof(brush));
        format ??= XStringFormats.Default;
        if (s.Length == 0 || _core is null) return;

        TextRun run = TextRun.Create(s, font);
        double x = layoutRectangle.X + format.Alignment switch
        {
            XStringAlignment.Center => (layoutRectangle.Width - run.Width) / 2,
            XStringAlignment.Far => layoutRectangle.Width - run.Width,
            _ => 0,
        };

        // The center of a line is half of three quarters of its ascent above the baseline: about half the capitals.
        double y = layoutRectangle.Y + format.LineAlignment switch
        {
            XLineAlignment.Near => font.Ascent,
            XLineAlignment.Center => layoutRectangle.Height / 2 + font.Ascent * 3 / 4 / 2,
            XLineAlignment.Far => layoutRectangle.Height - font.Descent,
            _ => 0,
        };
        DrawRun(_core, run, s, font, brush, x, y);
    }

    private void DrawRun(CoreDrawing.PdfGraphics core, TextRun run, string text, XFont font, XBrush brush, double x, double y)
    {
        CoreDrawing.PdfBrush fill = brush.ToCore(ColorMode);
        CoreDrawing.PdfPen? outline = font.SimulatesBold && brush is XSolidBrush solid
            ? new CoreDrawing.PdfPen(solid.Color.ToCore(ColorMode), TextRun.BoldWidth * font.Size)
            : null;
        if (font.SimulatesItalic)
        {
            // Slanted by the sine of 20 degrees around the baseline.
            const double slant = 0.342;
            using (core.Save())
            {
                core.MultiplyTransform(new CoreDrawing.PdfMatrix(1, 0, -slant, 1, slant * y, 0));
                core.DrawGlyphs(run.Glyphs, font.Core, font.Size, outline, fill, x, y, text);
            }
        }
        else
        {
            core.DrawGlyphs(run.Glyphs, font.Core, font.Size, outline, fill, x, y, text);
        }

        XFontMetrics m = font.Metrics;
        if (font.Underline)
        {
            core.DrawRectangle(null, fill, x, y - font.Scale(m.UnderlinePosition), run.Width, font.Scale(m.UnderlineThickness));
        }

        if (font.Strikeout)
        {
            core.DrawRectangle(null, fill, x, y - font.Scale(m.StrikethroughPosition), run.Width, font.Scale(m.StrikethroughThickness));
        }
    }

    /// <summary>The size of a line of text: its width, and the font's ascent and descent.</summary>
    public XSize MeasureString(string text, XFont font)
    {
        Compat.ThrowIfNull(text, nameof(text));
        Compat.ThrowIfNull(font, nameof(font));
        return text.Length == 0 ? new XSize(0, 0) : new XSize(TextRun.Create(text, font).Width, font.Ascent + font.Descent);
    }

    public XSize MeasureString(string text, XFont font, XStringFormat stringFormat) => MeasureString(text, font);

    // ----- Images and forms

    public void DrawImage(XImage image, XPoint point) => DrawImage(image, point.X, point.Y);

    /// <summary>Draws an image at its own size.</summary>
    public void DrawImage(XImage image, double x, double y)
    {
        Compat.ThrowIfNull(image, nameof(image));
        DrawImage(image, x, y, image.PointWidth, image.PointHeight);
    }

    public void DrawImage(XImage image, XRect rect) => DrawImage(image, rect.X, rect.Y, rect.Width, rect.Height);

    public void DrawImage(XImage image, double x, double y, double width, double height)
    {
        Compat.ThrowIfNull(image, nameof(image));
        if (_core is not null && _document is not null && width != 0 && height != 0) image.Draw(_core, _document, x, y, width, height);
    }

    /// <summary>Draws the whole image in <paramref name="destRect"/>. As in PDFsharp, <paramref name="srcRect"/> does not crop: clip for that.</summary>
    public void DrawImage(XImage image, XRect destRect, XRect srcRect, XGraphicsUnit srcUnit) => DrawImage(image, destRect);

    // ----- State, transform and clip

    public XGraphicsState Save()
    {
        _core?.Save();
        _saved.Push(_transform);
        return new XGraphicsState(_saved.Count);
    }

    /// <summary>Returns to a saved state, and forgets the ones saved after it.</summary>
    public void Restore(XGraphicsState state)
    {
        Compat.ThrowIfNull(state, nameof(state));
        if (state.Level > _saved.Count) throw new ArgumentException("The state was restored already.", nameof(state));
        while (_saved.Count >= state.Level) Restore();
    }

    public void Restore()
    {
        if (_saved.Count == 0) throw new InvalidOperationException("Restore without a matching Save.");
        _core?.Restore();
        _transform = _saved.Pop();
    }

    public XGraphicsContainer BeginContainer() => new(Save());

    /// <summary>Saves the state and maps <paramref name="srcrect"/> onto <paramref name="dstrect"/>.</summary>
    public XGraphicsContainer BeginContainer(XRect dstrect, XRect srcrect, XGraphicsUnit unit)
    {
        if (unit != XGraphicsUnit.Point) throw new ArgumentException("The unit must be XGraphicsUnit.Point.", nameof(unit));
        XGraphicsContainer container = BeginContainer();
        TranslateTransform(dstrect.X, dstrect.Y);
        ScaleTransform(dstrect.Width / srcrect.Width, dstrect.Height / srcrect.Height);
        TranslateTransform(-srcrect.X, -srcrect.Y);
        return container;
    }

    public void EndContainer(XGraphicsContainer container)
    {
        Compat.ThrowIfNull(container, nameof(container));
        Restore(container.State);
    }

    public void TranslateTransform(double dx, double dy) => MultiplyTransform(XMatrix.Translation(dx, dy));

    public void TranslateTransform(double dx, double dy, XMatrixOrder order) => MultiplyTransform(XMatrix.Translation(dx, dy), order);

    public void ScaleTransform(double scaleX, double scaleY) => MultiplyTransform(XMatrix.Scaling(scaleX, scaleY));

    public void ScaleTransform(double scaleX, double scaleY, XMatrixOrder order) => MultiplyTransform(XMatrix.Scaling(scaleX, scaleY), order);

    public void ScaleTransform(double scaleXY) => ScaleTransform(scaleXY, scaleXY);

    public void ScaleTransform(double scaleXY, XMatrixOrder order) => ScaleTransform(scaleXY, scaleXY, order);

    public void ScaleAtTransform(double scaleX, double scaleY, double centerX, double centerY) =>
        MultiplyTransform(XMatrix.About(XMatrix.Scaling(scaleX, scaleY), centerX, centerY));

    public void ScaleAtTransform(double scaleX, double scaleY, XPoint center) => ScaleAtTransform(scaleX, scaleY, center.X, center.Y);

    /// <summary>Turns what follows, clockwise, by an angle in degrees.</summary>
    public void RotateTransform(double angle) => MultiplyTransform(XMatrix.Rotation(angle));

    public void RotateTransform(double angle, XMatrixOrder order) => MultiplyTransform(XMatrix.Rotation(angle), order);

    public void RotateAtTransform(double angle, XPoint point) => RotateAtTransform(angle, point, XMatrixOrder.Prepend);

    public void RotateAtTransform(double angle, XPoint point, XMatrixOrder order) =>
        MultiplyTransform(XMatrix.About(XMatrix.Rotation(angle), point.X, point.Y), order);

    /// <summary>Slants what follows by angles in degrees, unlike <see cref="XMatrix.ShearPrepend"/>, which takes factors.</summary>
    public void ShearTransform(double shearX, double shearY) => MultiplyTransform(XMatrix.Skewing(shearX, shearY));

    /// <inheritdoc cref="ShearTransform(double, double)"/>
    public void ShearTransform(double shearX, double shearY, XMatrixOrder order) => MultiplyTransform(XMatrix.Skewing(shearX, shearY), order);

    public void SkewAtTransform(double shearX, double shearY, double centerX, double centerY) =>
        MultiplyTransform(XMatrix.About(XMatrix.Skewing(shearX, shearY), centerX, centerY));

    public void SkewAtTransform(double shearX, double shearY, XPoint center) => SkewAtTransform(shearX, shearY, center.X, center.Y);

    public void MultiplyTransform(XMatrix matrix) => MultiplyTransform(matrix, XMatrixOrder.Prepend);

    public void MultiplyTransform(XMatrix matrix, XMatrixOrder order)
    {
        // PDFsharp draws an appended transform as if it were prepended, and only Transform reports
        // the difference. Pages made with it look the way their authors saw them, so this does too.
        _transform = order == XMatrixOrder.Append ? _transform * matrix : matrix * _transform;
        _core?.MultiplyTransform(matrix.Core);
    }

    public void IntersectClip(XRect rect)
    {
        var path = new XGraphicsPath();
        path.AddRectangle(rect);
        IntersectClip(path);
    }

    /// <summary>Limits what follows to the inside of a path, until the state is restored.</summary>
    public void IntersectClip(XGraphicsPath path)
    {
        Compat.ThrowIfNull(path, nameof(path));
        _core?.IntersectClip(path.ToCore());
    }

    /// <summary>Kept for code that calls it: comments are not written.</summary>
    public void WriteComment(string comment)
    {
    }

    /// <summary>Writes the drawing to its page or form.</summary>
    public void Dispose() => _core?.Dispose();

    /// <summary>Converts drawing coordinates to those of the PDF page: points from the bottom left corner, y up.</summary>
    public class SpaceTransformer
    {
        private readonly XGraphics _graphics;

        internal SpaceTransformer(XGraphics graphics) => _graphics = graphics;

        public XPoint WorldToDefaultPage(XPoint point)
        {
            XPoint onPage = _graphics._transform.Transform(point) * XUnit.PointsPer(_graphics.PageUnit);
            return new XPoint(onPage.X, _graphics._pageHeight - onPage.Y);
        }

        /// <summary>The bounds of the rectangle on the page. Its X and Y are the bottom left corner, as <see cref="PdfRectangle"/> takes them.</summary>
        public XRect WorldToDefaultPage(XRect rect)
        {
            var bounds = new XRect(WorldToDefaultPage(rect.TopLeft), WorldToDefaultPage(rect.BottomRight));
            bounds.Union(new XRect(WorldToDefaultPage(rect.TopRight), WorldToDefaultPage(rect.BottomLeft)));
            return bounds;
        }
    }
}

/// <summary>A state saved by <see cref="XGraphics.Save"/>.</summary>
public sealed class XGraphicsState
{
    internal XGraphicsState(int level) => Level = level;

    internal int Level { get; }
}

/// <summary>A container opened by <see cref="XGraphics.BeginContainer()"/>.</summary>
public sealed class XGraphicsContainer
{
    internal XGraphicsContainer(XGraphicsState state) => State = state;

    internal XGraphicsState State { get; }
}
