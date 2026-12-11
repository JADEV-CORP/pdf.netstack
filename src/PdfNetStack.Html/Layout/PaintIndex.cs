namespace PdfNetStack.Html.Layout;

/// <summary>
/// What a laid out tree's subtrees cover, worked out once and shared by the painters of all its
/// pages. Each page's painter otherwise visits every box of the document, most of them on other
/// pages. A subtree is silent on a page when nothing in it reaches the page's band and painting it
/// would write nothing at all: no transform, overflow clip or stacking context in it, which write
/// graphics state even where nothing shows, and no list marker with inline boxes, which paint
/// wherever they are. The tree must not move while the index is in use.
/// </summary>
internal sealed class PaintIndex
{
    // Boxes with fewer children are scanned whole: a search would save next to nothing.
    private const int MinChildrenToSearch = 32;

    private readonly Dictionary<BoxFragment, (double Top, double Bottom, bool Quiet, bool Layered)> _subtrees = [];
    private readonly Dictionary<BoxFragment, List<Painter.Layer>?> _layers = [];
    private readonly Dictionary<BoxFragment, ChildBands> _children = [];

    /// <summary>Indexes every box in <paramref name="root"/>.</summary>
    public PaintIndex(BoxFragment root) => Box(root);

    /// <summary>The children handed to painters so far, so tests can check a page looks at the children near it, not all of them.</summary>
    public long Visits { get; private set; }

    /// <summary>
    /// The children of <paramref name="f"/> a page whose visible band runs from
    /// <paramref name="top"/> to <paramref name="bottom"/> has to look at, from First up to End:
    /// those before and after paint nothing there. A box with few children gets all of them.
    /// </summary>
    public (int First, int End) Children(BoxFragment f, double top, double bottom)
    {
        (int first, int end) = _children.TryGetValue(f, out ChildBands? bands) ? bands.Range(top, bottom) : (0, f.Children.Count);
        Visits += end - first;
        return (first, end);
    }

    /// <summary>
    /// True when painting <paramref name="f"/> on a page whose visible band runs from
    /// <paramref name="top"/> to <paramref name="bottom"/> writes nothing: every fragment in it
    /// misses the band and nothing in it writes graphics state.
    /// </summary>
    public bool Silent(BoxFragment f, double top, double bottom) =>
        _subtrees.TryGetValue(f, out var s) && s.Quiet && (s.Bottom < top || s.Top > bottom);

    /// <summary>Whether a box paints in its stacking context's layers rather than in tree order, found once.</summary>
    public bool Layered(BoxFragment f) => _subtrees.TryGetValue(f, out var s) ? s.Layered : Painter.Layered(f);

    /// <summary>The layered boxes of a stacking context, found once.</summary>
    public List<Painter.Layer>? Layers(BoxFragment root)
    {
        if (!_layers.TryGetValue(root, out List<Painter.Layer>? layers)) _layers[root] = layers = Painter.Layers(root);
        return layers;
    }

    // Math.Min and Math.Max carry a NaN through, and a NaN extent is never silent.
    private (double Top, double Bottom, bool Quiet) Box(BoxFragment f)
    {
        double top = f.Y, bottom = f.Bottom;
        bool quiet = !Painter.HasTransform(f.Style) && !Painter.Clips(f) && !Painter.FormsStackingContext(f);
        List<(double Top, double Bottom)>? bands = f.Children.Count >= MinChildrenToSearch ? new(f.Children.Count) : null;
        foreach (Fragment child in f.Children)
        {
            (double t, double b, bool q) = child switch
            {
                BoxFragment box => Box(box),
                LineFragment line => Line(line, marker: false),
                _ => (child.Y, child.Bottom, true),
            };
            bands?.Add(Band(child, t, b, q));
            (top, bottom, quiet) = (Math.Min(top, t), Math.Max(bottom, b), quiet && q);
        }

        if (bands is not null) _children[f] = new ChildBands(bands);

        if (f.Marker is LineFragment marker)
        {
            (double t, double b, bool q) = Line(marker, marker: true);
            (top, bottom, quiet) = (Math.Min(top, t), Math.Max(bottom, b), quiet && q);
        }

        _subtrees[f] = (top, bottom, quiet, Painter.Layered(f));
        return (top, bottom, quiet);
    }

    /// <summary>
    /// Where a child can paint, as the painter's loop over a box's children tests it: a box by its
    /// subtree unless it is layered (painted elsewhere) or writes graphics state wherever it is,
    /// a line by its own line box.
    /// </summary>
    private (double Top, double Bottom) Band(Fragment child, double top, double bottom, bool quiet)
    {
        (double, double) everywhere = (double.NegativeInfinity, double.PositiveInfinity);
        (double, double) nowhere = (double.PositiveInfinity, double.NegativeInfinity);
        return child switch
        {
            // A NaN extent is never silent.
            BoxFragment box when _subtrees[box].Layered => nowhere,
            BoxFragment => quiet && !double.IsNaN(top) && !double.IsNaN(bottom) ? (top, bottom) : everywhere,

            // A line with a NaN edge is never visible.
            LineFragment line => double.IsNaN(line.Y) || double.IsNaN(line.Bottom) ? nowhere : (line.Y, line.Bottom),
            _ => nowhere,
        };
    }

    private (double Top, double Bottom, bool Quiet) Line(LineFragment line, bool marker)
    {
        double top = line.Y, bottom = line.Bottom;
        bool quiet = true;
        foreach (Fragment item in line.Items)
        {
            (double t, double b, bool q) = item switch
            {
                BoxFragment box => Box(box),
                InlineFragment => (item.Y, item.Bottom, !marker),
                _ => (item.Y, item.Bottom, true),
            };
            (top, bottom, quiet) = (Math.Min(top, t), Math.Max(bottom, b), quiet && q);
        }

        return (top, bottom, quiet);
    }

    /// <summary>
    /// The bands of a box's children in tree order, for a binary search: how far down children 0
    /// to i reach, and how far up children i to the last start. Both only grow with i.
    /// </summary>
    private sealed class ChildBands
    {
        private readonly double[] _reach;
        private readonly double[] _start;

        public ChildBands(List<(double Top, double Bottom)> bands)
        {
            _reach = new double[bands.Count];
            _start = new double[bands.Count];
            double reach = double.NegativeInfinity, start = double.PositiveInfinity;
            for (int i = 0; i < bands.Count; i++) _reach[i] = reach = Math.Max(reach, bands[i].Bottom);
            for (int i = bands.Count - 1; i >= 0; i--) _start[i] = start = Math.Min(start, bands[i].Top);
        }

        /// <summary>The children from the first that reaches <paramref name="top"/> up to the first after which all start below <paramref name="bottom"/>.</summary>
        public (int First, int End) Range(double top, double bottom)
        {
            // A NaN band fails every test, which the painter reads as paint for a box: look at all.
            if (double.IsNaN(top) || double.IsNaN(bottom)) return (0, _reach.Length);
            int first = 0, high = _reach.Length;
            while (first < high)
            {
                int middle = first + ((high - first) / 2);
                if (_reach[middle] >= top) high = middle;
                else first = middle + 1;
            }

            int end = first;
            high = _start.Length;
            while (end < high)
            {
                int middle = end + ((high - end) / 2);
                if (_start[middle] > bottom) high = middle;
                else end = middle + 1;
            }

            return (first, end);
        }
    }
}
