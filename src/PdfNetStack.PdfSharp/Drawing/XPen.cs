namespace PdfSharp.Drawing;

/// <summary>How lines are drawn.</summary>
public sealed class XPen
{
    private readonly bool _shared;
    private XColor _color;
    private double _width;
    private XLineJoin _lineJoin;
    private XLineCap _lineCap;
    private double _miterLimit = 10;
    private XDashStyle _dashStyle;
    private double _dashOffset;
    private double[] _dashPattern = [];

    public XPen(XColor color)
        : this(color, 1)
    {
    }

    public XPen(XColor color, double width)
    {
        _color = color;
        _width = width;
    }

    public XPen(XPen pen)
    {
        Compat.ThrowIfNull(pen, nameof(pen));
        _color = pen._color;
        _width = pen._width;
        _lineJoin = pen._lineJoin;
        _lineCap = pen._lineCap;
        _miterLimit = pen._miterLimit;
        _dashStyle = pen._dashStyle;
        _dashOffset = pen._dashOffset;
        _dashPattern = pen._dashPattern;
    }

    internal XPen(XColor color, double width, bool shared)
        : this(color, width) => _shared = shared;

    public XColor Color
    {
        get => _color;
        set => Set(ref _color, value);
    }

    public double Width
    {
        get => _width;
        set => Set(ref _width, value);
    }

    public XLineJoin LineJoin
    {
        get => _lineJoin;
        set => Set(ref _lineJoin, value);
    }

    public XLineCap LineCap
    {
        get => _lineCap;
        set => Set(ref _lineCap, value);
    }

    public double MiterLimit
    {
        get => _miterLimit;
        set => Set(ref _miterLimit, value);
    }

    public XDashStyle DashStyle
    {
        get => _dashStyle;
        set => Set(ref _dashStyle, value);
    }

    /// <summary>Where the pattern starts, in multiples of the width.</summary>
    public double DashOffset
    {
        get => _dashOffset;
        set => Set(ref _dashOffset, value);
    }

    /// <summary>Lengths of dashes and gaps in turn, in multiples of the width. Setting it makes the style custom.</summary>
    public double[] DashPattern
    {
        get => (double[])_dashPattern.Clone();
        set
        {
            Compat.ThrowIfNull(value, nameof(value));
            if (value.Any(v => !(v > 0))) throw new ArgumentException("Dashes and gaps must be longer than zero.", nameof(value));
            Set(ref _dashPattern, (double[])value.Clone());
            _dashStyle = XDashStyle.Custom;
        }
    }

    /// <summary>A copy that can be changed.</summary>
    public XPen Clone() => new(this);

    private void Set<T>(ref T field, T value)
    {
        if (_shared) throw new InvalidOperationException("The pens of XPens are shared. Use Clone() to get one you can change.");
        field = value;
    }

    internal CoreDrawing.PdfPen ToCore(Pdf.PdfColorMode mode)
    {
        double[] dashes = _dashStyle switch
        {
            XDashStyle.Dash => [3, 1],
            XDashStyle.Dot => [1, 1],
            XDashStyle.DashDot => [3, 1, 1, 1],
            XDashStyle.DashDotDot => [3, 1, 1, 1, 1, 1],
            XDashStyle.Custom => _dashPattern,
            _ => [],
        };
        double width = Math.Abs(_width);
        return new CoreDrawing.PdfPen(_color.ToCore(mode), width)
        {
            LineCap = (CoreDrawing.PdfLineCap)_lineCap,
            LineJoin = (CoreDrawing.PdfLineJoin)_lineJoin,
            MiterLimit = Math.Max(1, _miterLimit),
            DashPattern = width > 0 ? [.. dashes.Select(d => d * width)] : [],
            DashOffset = _dashOffset * width,
        };
    }
}
