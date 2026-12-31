namespace PdfSharp.Drawing;

/// <summary>
/// A shape made of figures. Lines, curves and arcs continue the current figure, joined to its end by
/// a line where they do not touch; closed shapes such as rectangles are figures of their own.
/// </summary>
public sealed class XGraphicsPath
{
    // Distance of the control points that makes a quarter of a circle of radius 1.
    private const double Kappa = 0.5522847498307936;

    private readonly List<Segment> _segments = [];
    private XPoint _end;
    private bool _open;

    private enum Kind
    {
        Move,
        Line,
        Curve,
        Close,
    }

    private readonly record struct Segment(Kind Kind, XPoint P1 = default, XPoint P2 = default, XPoint P3 = default);

    public XFillMode FillMode { get; set; }

    public XGraphicsPath Clone()
    {
        var copy = new XGraphicsPath { FillMode = FillMode, _end = _end, _open = _open };
        copy._segments.AddRange(_segments);
        return copy;
    }

    /// <summary>What follows starts a new figure; the current one stays open.</summary>
    public void StartFigure() => _open = false;

    public void CloseFigure()
    {
        if (_open) _segments.Add(new Segment(Kind.Close));
        _open = false;
    }

    public void AddLine(XPoint pt1, XPoint pt2)
    {
        Join(pt1);
        LineTo(pt2);
    }

    public void AddLine(double x1, double y1, double x2, double y2) => AddLine(new XPoint(x1, y1), new XPoint(x2, y2));

    public void AddLines(XPoint[] points)
    {
        Compat.ThrowIfNull(points, nameof(points));
        if (points.Length == 0) return;
        Join(points[0]);
        for (int i = 1; i < points.Length; i++) LineTo(points[i]);
    }

    public void AddBezier(XPoint pt1, XPoint pt2, XPoint pt3, XPoint pt4)
    {
        Join(pt1);
        CurveTo(pt2, pt3, pt4);
    }

    public void AddBezier(double x1, double y1, double x2, double y2, double x3, double y3, double x4, double y4) =>
        AddBezier(new XPoint(x1, y1), new XPoint(x2, y2), new XPoint(x3, y3), new XPoint(x4, y4));

    /// <summary>Adds connected curves: a start point, then two control points and an end point for each.</summary>
    public void AddBeziers(XPoint[] points)
    {
        Compat.ThrowIfNull(points, nameof(points));
        if (points.Length == 0) return;
        if (points.Length % 3 != 1) throw new ArgumentException("Bezier curves need 4, 7, 10... points.", nameof(points));
        Join(points[0]);
        for (int i = 1; i < points.Length; i += 3) CurveTo(points[i], points[i + 1], points[i + 2]);
    }

    /// <summary>Adds a smooth curve through the points (a cardinal spline).</summary>
    public void AddCurve(XPoint[] points) => AddCurve(points, 0.5);

    public void AddCurve(XPoint[] points, double tension)
    {
        Compat.ThrowIfNull(points, nameof(points));
        AddCurve(points, 0, points.Length - 1, tension);
    }

    /// <param name="points">Points of the whole curve.</param>
    /// <param name="offset">The point to start at.</param>
    /// <param name="numberOfSegments">How many pieces to draw from there.</param>
    /// <param name="tension">0 gives straight lines, 0.5 the usual curve.</param>
    public void AddCurve(XPoint[] points, int offset, int numberOfSegments, double tension)
    {
        Compat.ThrowIfNull(points, nameof(points));
        if (points.Length < 2) throw new ArgumentException("A curve needs two points or more.", nameof(points));
        if (offset < 0 || numberOfSegments < 1 || offset + numberOfSegments >= points.Length) throw new ArgumentOutOfRangeException(nameof(offset));
        Join(points[offset]);
        for (int i = offset; i < offset + numberOfSegments; i++) Spline(points, i, tension, closed: false);
    }

    public void AddClosedCurve(XPoint[] points) => AddClosedCurve(points, 0.5);

    public void AddClosedCurve(XPoint[] points, double tension)
    {
        Compat.ThrowIfNull(points, nameof(points));
        if (points.Length < 2) throw new ArgumentException("A closed curve needs two points or more.", nameof(points));
        StartFigure();
        Join(points[0]);
        for (int i = 0; i < points.Length; i++) Spline(points, i, tension, closed: true);
        CloseFigure();
    }

    /// <summary>Adds an arc of the ellipse in the rectangle. Angles in degrees, clockwise from the x axis, as seen from the center.</summary>
    public void AddArc(XRect rect, double startAngle, double sweepAngle) => AddArc(rect.X, rect.Y, rect.Width, rect.Height, startAngle, sweepAngle);

    public void AddArc(double x, double y, double width, double height, double startAngle, double sweepAngle)
    {
        double rx = width / 2, ry = height / 2;
        sweepAngle = Math.Max(-360, Math.Min(360, sweepAngle));
        double start = Parameter(startAngle, rx, ry);
        double sweep = Math.Abs(sweepAngle) == 360 ? sweepAngle * Math.PI / 180 : Parameter(startAngle + sweepAngle, rx, ry) - start;
        Arc(new XMatrix(rx, 0, 0, ry, x + rx, y + ry), start, sweep);
    }

    /// <summary>Adds the arc between two points of an ellipse of the given radii, turned by an angle in degrees, as an SVG path does.</summary>
    public void AddArc(XPoint point1, XPoint point2, XSize size, double rotationAngle, bool isLargeArc, XSweepDirection sweepDirection)
    {
        double rx = size.Width, ry = size.Height;
        if (rx == 0 || ry == 0 || point1 == point2)
        {
            AddLine(point1, point2);
            return;
        }

        // On the unit circle the arc is a chord and two candidate centers (SVG 1.1, F.6.5).
        XMatrix toEllipse = XMatrix.Scaling(rx, ry) * XMatrix.Rotation(rotationAngle);
        XMatrix toCircle = toEllipse;
        toCircle.Invert();
        XPoint a = toCircle.Transform(point1), b = toCircle.Transform(point2);
        XVector half = (b - a) / 2;
        double squared = half.LengthSquared;
        if (squared > 1)
        {
            // The radii do not reach: scale them up until they just do.
            double grow = Math.Sqrt(squared);
            toEllipse = XMatrix.Scaling(grow, grow) * toEllipse;
            (a, b, half, squared) = (a * (1 / grow), b * (1 / grow), half / grow, 1);
        }

        bool clockwise = sweepDirection == XSweepDirection.Clockwise;
        double height = Math.Sqrt(Math.Max(0, 1 - squared) / squared) * (isLargeArc == clockwise ? 1 : -1);
        XPoint center = a + half + new XVector(half.Y, -half.X) * height;
        double start = Math.Atan2(a.Y - center.Y, a.X - center.X);
        double sweep = Math.Atan2(b.Y - center.Y, b.X - center.X) - start;
        if (clockwise && sweep < 0) sweep += 2 * Math.PI;
        if (!clockwise && sweep > 0) sweep -= 2 * Math.PI;
        Arc(XMatrix.Translation(center.X, center.Y) * toEllipse, start, sweep);
    }

    public void AddRectangle(XRect rect) => AddRectangle(rect.X, rect.Y, rect.Width, rect.Height);

    public void AddRectangle(double x, double y, double width, double height) =>
        AddPolygon([new(x, y), new(x + width, y), new(x + width, y + height), new(x, y + height)]);

    public void AddRectangles(XRect[] rects)
    {
        Compat.ThrowIfNull(rects, nameof(rects));
        foreach (XRect rect in rects) AddRectangle(rect);
    }

    /// <summary>Adds a rectangle whose corners are quarters of an ellipse of the given width and height.</summary>
    public void AddRoundedRectangle(double x, double y, double width, double height, double ellipseWidth, double ellipseHeight)
    {
        double rx = Math.Min(ellipseWidth, width) / 2, ry = Math.Min(ellipseHeight, height) / 2;
        double right = x + width, bottom = y + height;
        double kx = rx * (1 - Kappa), ky = ry * (1 - Kappa);
        StartFigure();
        Join(new XPoint(right - rx, y));
        CurveTo(new XPoint(right - kx, y), new XPoint(right, y + ky), new XPoint(right, y + ry));
        LineTo(new XPoint(right, bottom - ry));
        CurveTo(new XPoint(right, bottom - ky), new XPoint(right - kx, bottom), new XPoint(right - rx, bottom));
        LineTo(new XPoint(x + rx, bottom));
        CurveTo(new XPoint(x + kx, bottom), new XPoint(x, bottom - ky), new XPoint(x, bottom - ry));
        LineTo(new XPoint(x, y + ry));
        CurveTo(new XPoint(x, y + ky), new XPoint(x + kx, y), new XPoint(x + rx, y));
        CloseFigure();
    }

    public void AddEllipse(XRect rect) => AddEllipse(rect.X, rect.Y, rect.Width, rect.Height);

    public void AddEllipse(double x, double y, double width, double height)
    {
        StartFigure();
        AddArc(x, y, width, height, 0, 360);
        CloseFigure();
    }

    public void AddPolygon(XPoint[] points)
    {
        StartFigure();
        AddLines(points);
        CloseFigure();
    }

    public void AddPie(XRect rect, double startAngle, double sweepAngle) => AddPie(rect.X, rect.Y, rect.Width, rect.Height, startAngle, sweepAngle);

    public void AddPie(double x, double y, double width, double height, double startAngle, double sweepAngle)
    {
        StartFigure();
        Join(new XPoint(x + width / 2, y + height / 2));
        AddArc(x, y, width, height, startAngle, sweepAngle);
        CloseFigure();
    }

    /// <summary>Not supported, as in PDFsharp's Core build. <see cref="Capabilities.IsAvailable.GlyphsToPathFrom"/> tells so.</summary>
    public void AddString(string s, XFontFamily family, XFontStyleEx style, double emSize, XRect layoutRect, XStringFormat format) =>
        throw new NotSupportedException("Text cannot be added to a path. Check Capabilities.IsAvailable.GlyphsToPathFrom first, or draw it with DrawString.");

    /// <inheritdoc cref="AddString(string, XFontFamily, XFontStyleEx, double, XRect, XStringFormat)"/>
    public void AddString(string s, XFontFamily family, XFontStyleEx style, double emSize, XPoint origin, XStringFormat format) =>
        AddString(s, family, style, emSize, new XRect(origin, new XSize()), format);

    /// <summary>Adds the figures of another path.</summary>
    /// <param name="path">The path to copy from.</param>
    /// <param name="connect">True to join its first figure to the current one with a line.</param>
    public void AddPath(XGraphicsPath path, bool connect)
    {
        Compat.ThrowIfNull(path, nameof(path));
        Segment[] added = [.. path._segments];
        if (added.Length == 0) return;
        if (connect && _open) added[0] = added[0] with { Kind = Kind.Line };
        _segments.AddRange(added);
        (_end, _open) = (path._end, path._open);
    }

    internal CoreDrawing.PdfPath ToCore(XFillMode? fillMode = null)
    {
        var path = new CoreDrawing.PdfPath
        {
            FillRule = (fillMode ?? FillMode) == XFillMode.Alternate ? CoreDrawing.PdfFillRule.EvenOdd : CoreDrawing.PdfFillRule.NonZero,
        };
        foreach (Segment s in _segments)
        {
            _ = s.Kind switch
            {
                Kind.Move => path.MoveTo(s.P1.X, s.P1.Y),
                Kind.Line => path.LineTo(s.P1.X, s.P1.Y),
                Kind.Curve => path.CurveTo(s.P1.X, s.P1.Y, s.P2.X, s.P2.Y, s.P3.X, s.P3.Y),
                _ => path.Close(),
            };
        }

        return path;
    }

    /// <summary>Continues the figure at a point, or starts one there.</summary>
    private void Join(XPoint point)
    {
        if (!_open) _segments.Add(new Segment(Kind.Move, point));
        else if (point != _end) _segments.Add(new Segment(Kind.Line, point));
        _end = point;
        _open = true;
    }

    private void LineTo(XPoint point)
    {
        _segments.Add(new Segment(Kind.Line, point));
        _end = point;
    }

    private void CurveTo(XPoint control1, XPoint control2, XPoint point)
    {
        _segments.Add(new Segment(Kind.Curve, control1, control2, point));
        _end = point;
    }

    private void Spline(XPoint[] points, int i, double tension, bool closed)
    {
        int n = points.Length;
        XPoint from = points[i], to = points[(i + 1) % n];
        XPoint before = i > 0 ? points[i - 1] : closed ? points[n - 1] : from;
        XPoint after = i + 2 < n ? points[i + 2] : closed ? points[(i + 2) % n] : to;
        CurveTo(from + (to - before) * (tension / 3), to - (after - from) * (tension / 3), to);
    }

    /// <summary>
    /// The angle on the unit circle that an ellipse stretches to <paramref name="degrees"/>. The two
    /// agree at every quarter turn, so the turn is kept and only the position within it changes.
    /// </summary>
    private static double Parameter(double degrees, double rx, double ry)
    {
        double angle = degrees * Math.PI / 180;
        if (rx == ry || rx == 0 || ry == 0) return angle;
        double parameter = Math.Atan2(rx * Math.Sin(angle), ry * Math.Cos(angle));
        return parameter + 2 * Math.PI * Math.Round((angle - parameter) / (2 * Math.PI));
    }

    /// <summary>Adds an arc of the unit circle, placed by a matrix. Angles in radians.</summary>
    private void Arc(XMatrix matrix, double start, double sweep)
    {
        // A quarter turn or less per curve keeps the error under 0.03% of the radius.
        int pieces = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 2) - 1e-9));
        double step = sweep / pieces, k = 4.0 / 3 * Math.Tan(step / 4);
        Join(matrix.Transform(new XPoint(Math.Cos(start), Math.Sin(start))));
        for (int i = 0; i < pieces; i++)
        {
            double a = start + i * step, b = a + step;
            double cosA = Math.Cos(a), sinA = Math.Sin(a), cosB = Math.Cos(b), sinB = Math.Sin(b);
            CurveTo(
                matrix.Transform(new XPoint(cosA - k * sinA, sinA + k * cosA)),
                matrix.Transform(new XPoint(cosB + k * sinB, sinB - k * cosB)),
                matrix.Transform(new XPoint(cosB, sinB)));
        }
    }
}
