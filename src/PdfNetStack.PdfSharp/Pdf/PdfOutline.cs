using System.Collections;
using PdfSharp.Drawing;

namespace PdfSharp.Pdf;

/// <summary>A bookmark. Its own bookmarks are in <see cref="Outlines"/>.</summary>
public sealed class PdfOutline
{
    private PdfOutlineCollection? _outlines;

    public PdfOutline()
        : this(new Core.PdfOutline(""))
    {
    }

    public PdfOutline(string title, PdfPage destinationPage)
        : this(title, destinationPage, false)
    {
    }

    public PdfOutline(string title, PdfPage destinationPage, bool opened)
        : this(title, destinationPage, opened, PdfOutlineStyle.Regular)
    {
    }

    public PdfOutline(string title, PdfPage destinationPage, bool opened, PdfOutlineStyle style)
        : this(title, destinationPage, opened, style, XColor.Empty)
    {
    }

    public PdfOutline(string title, PdfPage destinationPage, bool opened, PdfOutlineStyle style, XColor textColor)
        : this(new Core.PdfOutline(title))
    {
        DestinationPage = destinationPage;
        Opened = opened;
        Style = style;
        TextColor = textColor;
    }

    internal PdfOutline(Core.PdfOutline core, PdfDocument? document = null)
    {
        Core = core;
        Document = document;
    }

    internal Core.PdfOutline Core { get; }

    internal PdfDocument? Document { get; }

    private CoreObjects.PdfDictionary Extra => Core.Extra ??= new CoreObjects.PdfDictionary();

    private double? _left, _top, _zoom;
    private PdfPage? _page;

    public string Title
    {
        get => Core.Title;
        set => Core.Title = value;
    }

    public bool Opened
    {
        get => Core.IsOpen;
        set => Core.IsOpen = value;
    }

    public PdfPage? DestinationPage
    {
        get => _page ?? (Core.Destination is { Index: >= 0 } page ? Document?.Pages[page.Index] : null);
        set
        {
            _page = value;
            Core.Destination = value?.Core;
            SetDestination();
        }
    }

    /// <summary>What the viewer shows of the page. <see cref="PdfPageDestinationType.Xyz"/>, the default, keeps its zoom.</summary>
    public PdfPageDestinationType PageDestinationType
    {
        get;
        set
        {
            field = value;
            SetDestination();
        }
    }

    /// <summary>The x coordinate to show at the left, in page coordinates; null leaves it as it is.</summary>
    public double? Left
    {
        get => _left;
        set
        {
            _left = value;
            SetDestination();
        }
    }

    /// <summary>The y coordinate to show at the top, in page coordinates, from the bottom of the page; null leaves it as it is.</summary>
    public double? Top
    {
        get => _top;
        set
        {
            _top = value;
            SetDestination();
        }
    }

    /// <summary>The zoom, 1 for actual size; null leaves it as it is.</summary>
    public double? Zoom
    {
        get => _zoom;
        set
        {
            _zoom = value;
            SetDestination();
        }
    }

    public PdfOutlineStyle Style
    {
        get => (PdfOutlineStyle)(int)((Core.Extra?["F"] ?? Core.Original?["F"]) is CoreObjects.PdfNumber n ? n.IntegerValue & 3 : 0);
        set => Extra.Set("F", CoreObjects.PdfNumber.FromInteger((int)value));
    }

    public XColor TextColor
    {
        get => (Core.Extra?["C"] ?? Core.Original?["C"]) is CoreObjects.PdfArray { Count: 3 } c
            ? XColor.FromArgb(Component(c[0]), Component(c[1]), Component(c[2]))
            : XColor.Empty;
        set
        {
            if (value.IsEmpty) Core.Extra?.Remove("C");
            else Extra.Set("C", CoreObjects.PdfArray.Of(value.R / 255.0, value.G / 255.0, value.B / 255.0));
        }
    }

    private static int Component(CoreObjects.PdfObject value) => value is CoreObjects.PdfNumber n ? (int)Math.Round(255 * Math.Max(0, Math.Min(1, n.ToDouble()))) : 0;

    public bool HasChildren => Core.Children.Count > 0;

    public PdfOutlineCollection Outlines => _outlines ??= new PdfOutlineCollection(Core.Children, Document);

    private void SetDestination()
    {
        if (_page?.Core is not { } page) return;
        CoreObjects.PdfObject left = Number(_left), top = Number(_top);
        CoreObjects.PdfObject[] view = PageDestinationType switch
        {
            PdfPageDestinationType.Xyz => [left, top, Number(_zoom)],
            PdfPageDestinationType.FitH or PdfPageDestinationType.FitBH => [top],
            PdfPageDestinationType.FitV or PdfPageDestinationType.FitBV => [left],
            PdfPageDestinationType.FitR => throw new NotSupportedException("A bookmark to a rectangle is not supported. Use Xyz with Left and Top."),
            _ => [],
        };
        string type = PageDestinationType == PdfPageDestinationType.Xyz ? "XYZ" : PageDestinationType.ToString();
        Extra.Set("Dest", CoreObjects.PdfArray.Of([new CoreObjects.PdfReference(page.Number, 0), new CoreObjects.PdfName(type), .. view]));
    }

    private static CoreObjects.PdfObject Number(double? value) => value is { } v ? CoreObjects.PdfNumber.FromDouble(v) : CoreObjects.PdfNull.Instance;
}

/// <summary>The bookmarks of a document, or under another bookmark.</summary>
public sealed class PdfOutlineCollection : IList<PdfOutline>
{
    private readonly IList<Core.PdfOutline> _core;
    private readonly PdfDocument? _document;
    private readonly Dictionary<Core.PdfOutline, PdfOutline> _known = [];

    internal PdfOutlineCollection(IList<Core.PdfOutline> core, PdfDocument? document) => (_core, _document) = (core, document);

    public int Count => _core.Count;

    public bool IsReadOnly => false;

    public PdfOutline this[int index]
    {
        get => Wrap(_core[index]);
        set => _core[index] = Know(value);
    }

    private PdfOutline Wrap(Core.PdfOutline core) => _known.TryGetValue(core, out PdfOutline? outline) ? outline : _known[core] = new PdfOutline(core, _document);

    private Core.PdfOutline Know(PdfOutline outline)
    {
        Compat.ThrowIfNull(outline, nameof(outline));
        _known[outline.Core] = outline;
        return outline.Core;
    }

    public PdfOutline Add(string title, PdfPage destinationPage) => Added(new PdfOutline(title, destinationPage));

    public PdfOutline Add(string title, PdfPage destinationPage, bool opened) => Added(new PdfOutline(title, destinationPage, opened));

    public PdfOutline Add(string title, PdfPage destinationPage, bool opened, PdfOutlineStyle style) => Added(new PdfOutline(title, destinationPage, opened, style));

    public PdfOutline Add(string title, PdfPage destinationPage, bool opened, PdfOutlineStyle style, XColor textColor) =>
        Added(new PdfOutline(title, destinationPage, opened, style, textColor));

    private PdfOutline Added(PdfOutline outline)
    {
        Add(outline);
        return outline;
    }

    public void Add(PdfOutline outline) => _core.Add(Know(outline));

    public void Insert(int index, PdfOutline outline) => _core.Insert(index, Know(outline));

    public int IndexOf(PdfOutline item) => item is null ? -1 : _core.IndexOf(item.Core);

    public bool Contains(PdfOutline item) => IndexOf(item) >= 0;

    public bool Remove(PdfOutline item) => item is not null && _core.Remove(item.Core);

    public void RemoveAt(int index) => _core.RemoveAt(index);

    public void Clear() => _core.Clear();

    public void CopyTo(PdfOutline[] array, int arrayIndex)
    {
        foreach (PdfOutline outline in this) array[arrayIndex++] = outline;
    }

    public IEnumerator<PdfOutline> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
