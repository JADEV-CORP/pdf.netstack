namespace PdfSharp.Drawing;

/// <summary>A rectangle given by its top left corner and size, y pointing down.</summary>
public struct XRect : IEquatable<XRect>, IFormattable
{
    private double _width;
    private double _height;

    public XRect(double x, double y, double width, double height)
    {
        if (width < 0 || height < 0) throw new ArgumentException("Width and height cannot be negative.");
        X = x;
        Y = y;
        _width = width;
        _height = height;
    }

    /// <summary>The smallest rectangle holding both points.</summary>
    public XRect(XPoint point1, XPoint point2)
        : this(Math.Min(point1.X, point2.X), Math.Min(point1.Y, point2.Y), Math.Abs(point1.X - point2.X), Math.Abs(point1.Y - point2.Y))
    {
    }

    public XRect(XPoint point, XVector vector)
        : this(point, point + vector)
    {
    }

    public XRect(XPoint location, XSize size)
        : this(size)
    {
        if (size.IsEmpty) return;
        X = location.X;
        Y = location.Y;
    }

    public XRect(XSize size) => this = size.IsEmpty ? Empty : new XRect(0, 0, size.Width, size.Height);

    /// <summary>The rectangle that holds nothing, not even a point. It is not the rectangle 0, 0, 0, 0.</summary>
    public static XRect Empty { get; } = new()
    {
        X = double.PositiveInfinity,
        Y = double.PositiveInfinity,
        _width = double.NegativeInfinity,
        _height = double.NegativeInfinity,
    };

    public readonly bool IsEmpty => _width < 0;

    public double X { readonly get; set; }

    public double Y { readonly get; set; }

    public double Width
    {
        readonly get => _width;
        set => _width = value >= 0 ? value : throw new ArgumentException("Width cannot be negative.", nameof(value));
    }

    public double Height
    {
        readonly get => _height;
        set => _height = value >= 0 ? value : throw new ArgumentException("Height cannot be negative.", nameof(value));
    }

    public XPoint Location
    {
        readonly get => new(X, Y);
        set => (X, Y) = (value.X, value.Y);
    }

    public XSize Size
    {
        readonly get => IsEmpty ? XSize.Empty : new XSize(_width, _height);
        set => this = value.IsEmpty ? Empty : new XRect(X, Y, value.Width, value.Height);
    }

    public readonly double Left => X;

    public readonly double Top => Y;

    public readonly double Right => IsEmpty ? double.NegativeInfinity : X + _width;

    public readonly double Bottom => IsEmpty ? double.NegativeInfinity : Y + _height;

    public readonly XPoint TopLeft => new(Left, Top);

    public readonly XPoint TopRight => new(Right, Top);

    public readonly XPoint BottomLeft => new(Left, Bottom);

    public readonly XPoint BottomRight => new(Right, Bottom);

    public readonly XPoint Center => new(X + _width / 2, Y + _height / 2);

    public static XRect FromLTRB(double left, double top, double right, double bottom) => new(left, top, right - left, bottom - top);

    public static XRect Parse(string source)
    {
        double[] v = Numbers.Parse(source, 4);
        return new XRect(v[0], v[1], v[2], v[3]);
    }

    public readonly bool Contains(XPoint point) => Contains(point.X, point.Y);

    public readonly bool Contains(double x, double y) => !IsEmpty && x >= X && x <= Right && y >= Y && y <= Bottom;

    public readonly bool Contains(XRect rect) =>
        !IsEmpty && !rect.IsEmpty && X <= rect.X && Y <= rect.Y && Right >= rect.Right && Bottom >= rect.Bottom;

    public readonly bool IntersectsWith(XRect rect) =>
        !IsEmpty && !rect.IsEmpty && rect.Left <= Right && rect.Right >= Left && rect.Top <= Bottom && rect.Bottom >= Top;

    public void Intersect(XRect rect)
    {
        if (!IntersectsWith(rect))
        {
            this = Empty;
            return;
        }

        double left = Math.Max(Left, rect.Left), top = Math.Max(Top, rect.Top);
        this = new XRect(left, top, Math.Max(0, Math.Min(Right, rect.Right) - left), Math.Max(0, Math.Min(Bottom, rect.Bottom) - top));
    }

    public static XRect Intersect(XRect rect1, XRect rect2)
    {
        rect1.Intersect(rect2);
        return rect1;
    }

    public void Union(XRect rect)
    {
        if (rect.IsEmpty) return;
        if (IsEmpty)
        {
            this = rect;
            return;
        }

        double left = Math.Min(Left, rect.Left), top = Math.Min(Top, rect.Top);
        this = new XRect(left, top, Math.Max(Right, rect.Right) - left, Math.Max(Bottom, rect.Bottom) - top);
    }

    public void Union(XPoint point) => Union(new XRect(point, point));

    public static XRect Union(XRect rect1, XRect rect2)
    {
        rect1.Union(rect2);
        return rect1;
    }

    public static XRect Union(XRect rect, XPoint point)
    {
        rect.Union(point);
        return rect;
    }

    public void Offset(XVector offsetVector) => Offset(offsetVector.X, offsetVector.Y);

    public void Offset(double offsetX, double offsetY)
    {
        if (IsEmpty) throw new InvalidOperationException("An empty rectangle has no position.");
        X += offsetX;
        Y += offsetY;
    }

    public static XRect Offset(XRect rect, XVector offsetVector) => Offset(rect, offsetVector.X, offsetVector.Y);

    public static XRect Offset(XRect rect, double offsetX, double offsetY)
    {
        rect.Offset(offsetX, offsetY);
        return rect;
    }

    public void Inflate(XSize size) => Inflate(size.Width, size.Height);

    /// <summary>Moves each edge outward, or inward for negative values. Shrinking past nothing gives <see cref="Empty"/>.</summary>
    public void Inflate(double width, double height)
    {
        if (IsEmpty) throw new InvalidOperationException("An empty rectangle cannot grow.");
        double w = _width + 2 * width, h = _height + 2 * height;
        this = w < 0 || h < 0 ? Empty : new XRect(X - width, Y - height, w, h);
    }

    public static XRect Inflate(XRect rect, XSize size) => Inflate(rect, size.Width, size.Height);

    public static XRect Inflate(XRect rect, double width, double height)
    {
        rect.Inflate(width, height);
        return rect;
    }

    /// <summary>The bounds of the rectangle after a transform.</summary>
    public static XRect Transform(XRect rect, XMatrix matrix)
    {
        if (rect.IsEmpty) return rect;
        var bounds = new XRect(matrix.Transform(rect.TopLeft), matrix.Transform(rect.BottomRight));
        bounds.Union(new XRect(matrix.Transform(rect.TopRight), matrix.Transform(rect.BottomLeft)));
        return bounds;
    }

    public void Transform(XMatrix matrix) => this = Transform(this, matrix);

    public void Scale(double scaleX, double scaleY) => Transform(new XMatrix(scaleX, 0, 0, scaleY, 0, 0));

    public static XRect operator +(XRect rect, XPoint point) => new(rect.X + point.X, rect.Y + point.Y, rect.Width, rect.Height);

    public static XRect operator -(XRect rect, XPoint point) => new(rect.X - point.X, rect.Y - point.Y, rect.Width, rect.Height);

    public static bool operator ==(XRect left, XRect right) => left.Equals(right);

    public static bool operator !=(XRect left, XRect right) => !left.Equals(right);

    public static bool Equals(XRect rect1, XRect rect2) => rect1.Equals(rect2);

    public readonly bool Equals(XRect other) =>
        X.Equals(other.X) && Y.Equals(other.Y) && _width.Equals(other._width) && _height.Equals(other._height);

    public override readonly bool Equals(object? obj) => obj is XRect r && Equals(r);

    public override readonly int GetHashCode() => (X, Y, _width, _height).GetHashCode();

    public override readonly string ToString() => ToString(null);

    public readonly string ToString(IFormatProvider? provider) => IsEmpty ? "Empty" : Numbers.Format(provider, X, Y, _width, _height);

    readonly string IFormattable.ToString(string? format, IFormatProvider? provider) => ToString(provider);
}
