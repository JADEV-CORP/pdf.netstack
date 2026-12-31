using System.Collections;
using PdfNetStack.Documents;
using PdfSharp.Drawing;

namespace PdfSharp.Pdf.Annotations;

/// <summary>How an annotation behaves.</summary>
[Flags]
public enum PdfAnnotationFlags
{
    Invisible = 1,
    Hidden = 2,
    Print = 4,
    NoZoom = 8,
    NoRotate = 16,
    NoView = 32,
    ReadOnly = 64,
    Locked = 128,
    ToggleNoView = 256,
}

/// <summary>A note, link or stamp on a page.</summary>
public class PdfAnnotation : PdfDictionary
{
    private protected PdfAnnotation(string subtype)
    {
        Elements.SetName("/Type", "/Annot");
        Elements.SetName("/Subtype", subtype);
        Elements.SetString("/NM", Guid.NewGuid().ToString("D"));
        Elements.SetDateTime("/M", DateTime.Now);
    }

    internal PdfAnnotation(PdfDocument document, CoreObjects.PdfDictionary core, CoreObjects.PdfReference? reference)
        : base(document, core, null, reference)
    {
    }

    public PdfAnnotationFlags Flags
    {
        get => (PdfAnnotationFlags)Elements.GetInteger("/F");
        set => Elements.SetInteger("/F", (int)value);
    }

    /// <summary>Where the annotation is, in page coordinates.</summary>
    public PdfRectangle Rectangle
    {
        get => Elements.GetRectangle("/Rect");
        set => Elements.SetRectangle("/Rect", value);
    }

    /// <summary>The title of its window: by custom the author.</summary>
    public string Title
    {
        get => Elements.GetString("/T");
        set => Elements.SetString("/T", value);
    }

    public string Subject
    {
        get => Elements.GetString("/Subj");
        set => Elements.SetString("/Subj", value);
    }

    public string Contents
    {
        get => Elements.GetString("/Contents");
        set => Elements.SetString("/Contents", value);
    }

    public XColor Color
    {
        get => Elements.GetArray("/C") is { Elements.Count: 3 } c
            ? XColor.FromArgb(Component(c, 0), Component(c, 1), Component(c, 2))
            : XColors.Black;
        set => Elements["/C"] = new PdfArray(null!, new PdfReal(value.R / 255.0), new PdfReal(value.G / 255.0), new PdfReal(value.B / 255.0));
    }

    private static int Component(PdfArray color, int index) => (int)Math.Round(255 * Math.Max(0, Math.Min(1, color.Elements.GetReal(index))));

    /// <summary>From 0, invisible, to 1.</summary>
    public double Opacity
    {
        get => Elements.ContainsKey("/CA") ? Elements.GetReal("/CA") : 1;
        set => Elements.SetReal("/CA", value is >= 0 and <= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The opacity goes from 0 to 1."));
    }

    /// <summary>What the annotation still needs from the page it is added to.</summary>
    private protected virtual void Complete(PdfPage page)
    {
    }

    internal void AddTo(PdfPage page)
    {
        Complete(page);
        MakeIndirect(page.Owner);
    }
}

/// <summary>A note, shown as an icon that opens.</summary>
public sealed class PdfTextAnnotation : PdfAnnotation
{
    public PdfTextAnnotation()
        : base("/Text")
    {
    }

    /// <summary>Whether the note is open at first.</summary>
    public bool Open
    {
        get => Elements.GetBoolean("/Open");
        set => Elements.SetBoolean("/Open", value);
    }

    public PdfTextAnnotationIcon Icon
    {
        get => Enum.TryParse(PdfName.RemoveSlash(Elements.GetName("/Name")), out PdfTextAnnotationIcon icon) ? icon : PdfTextAnnotationIcon.NoIcon;
        set
        {
            if (value == PdfTextAnnotationIcon.NoIcon) Elements.Remove("/Name");
            else Elements.SetName("/Name", value.ToString());
        }
    }
}

/// <summary>The icon of a note.</summary>
public enum PdfTextAnnotationIcon
{
    NoIcon = 0,
    Comment = 1,
    Help = 2,
    Insert = 3,
    Key = 4,
    NewParagraph = 5,
    Note = 6,
    Paragraph = 7,
}

/// <summary>A stamp with one of the standard texts.</summary>
public sealed class PdfRubberStampAnnotation : PdfAnnotation
{
    public PdfRubberStampAnnotation()
        : base("/Stamp") => Color = XColors.Yellow;

    public PdfRubberStampAnnotationIcon Icon
    {
        get => Enum.TryParse(PdfName.RemoveSlash(Elements.GetName("/Name")), out PdfRubberStampAnnotationIcon icon) ? icon : PdfRubberStampAnnotationIcon.NoIcon;
        set
        {
            if (value == PdfRubberStampAnnotationIcon.NoIcon) Elements.Remove("/Name");
            else Elements.SetName("/Name", value.ToString());
        }
    }
}

/// <summary>The text of a stamp.</summary>
public enum PdfRubberStampAnnotationIcon
{
    NoIcon = 0,
    Approved = 1,
    AsIs = 2,
    Confidential = 3,
    Departmental = 4,
    Draft = 5,
    Experimental = 6,
    Expired = 7,
    Final = 8,
    ForComment = 9,
    ForPublicRelease = 10,
    NotApproved = 11,
    NotForPublicRelease = 12,
    Sold = 13,
    TopSecret = 14,
}

/// <summary>A link to a page, a file or the web.</summary>
public sealed class PdfLinkAnnotation : PdfAnnotation
{
    private int _page;
    private XPoint? _point;

    private PdfLinkAnnotation(PdfRectangle rect)
        : base("/Link")
    {
        Rectangle = rect ?? throw new ArgumentNullException(nameof(rect));
        Elements["/Border"] = new PdfArray(null!, new PdfInteger(0), new PdfInteger(0), new PdfInteger(0));
    }

    /// <summary>A link to a page of the document, numbered from 1.</summary>
    public static PdfLinkAnnotation CreateDocumentLink(PdfRectangle rect, int destinationPage, XPoint? point = null)
    {
        if (destinationPage < 1) throw new ArgumentException("The page number is counted from 1.", nameof(destinationPage));
        return new PdfLinkAnnotation(rect) { _page = destinationPage, _point = point };
    }

    public static PdfLinkAnnotation CreateDocumentLink(PdfRectangle rect, string destinationName) =>
        WithAction(rect, "/GoTo", action => action.Elements.SetString("/D", destinationName));

    public static PdfLinkAnnotation CreateDocumentLink(PdfRectangle rect, string documentPath, string destinationName, bool? newWindow = null) =>
        WithAction(rect, "/GoToR", action =>
        {
            action.Elements.SetString("/F", documentPath);
            action.Elements.SetString("/D", destinationName);
            if (newWindow is { } value) action.Elements.SetBoolean("/NewWindow", value);
        });

    /// <summary>A link to a PDF file attached to the document, or to a named destination in it: "file name\destination".</summary>
    public static PdfLinkAnnotation CreateEmbeddedDocumentLink(PdfRectangle rect, string destinationPath, bool? newWindow = null) =>
        EmbeddedLink(rect, null, destinationPath, newWindow);

    /// <summary>A link to a PDF file attached to another document, or to a named destination in it.</summary>
    public static PdfLinkAnnotation CreateEmbeddedDocumentLink(PdfRectangle rect, string documentPath, string destinationPath, bool? newWindow = null) =>
        EmbeddedLink(rect, documentPath, destinationPath, newWindow);

    private static PdfLinkAnnotation EmbeddedLink(PdfRectangle rect, string? documentPath, string destinationPath, bool? newWindow)
    {
        Compat.ThrowIfNullOrEmpty(destinationPath, nameof(destinationPath));
        return WithAction(rect, "/GoToE", action =>
        {
            // ISO 32000-1, 12.6.4.4: each step down is a target dictionary; the last part of the path is the destination.
            string[] steps = destinationPath.Split('\\');
            if (documentPath is not null) action.Elements.SetString("/F", documentPath);
            action.Elements.SetString("/D", steps[steps.Length - 1]);
            if (newWindow is { } value) action.Elements.SetBoolean("/NewWindow", value);
            PdfDictionary? target = null;
            for (int i = steps.Length - 2; i >= 0; i--)
            {
                var step = new PdfDictionary();
                step.Elements.SetName("/R", steps[i] == ".." ? "/P" : "/C");
                if (steps[i] != "..") step.Elements.SetString("/N", steps[i]);
                if (target is not null) step.Elements["/T"] = target;
                target = step;
            }

            if (target is not null) action.Elements["/T"] = target;
        });
    }

    public static PdfLinkAnnotation CreateWebLink(PdfRectangle rect, string url) =>
        WithAction(rect, "/URI", action => action.Elements.SetString("/URI", url));

    public static PdfLinkAnnotation CreateFileLink(PdfRectangle rect, string fileName) =>
        WithAction(rect, "/Launch", action =>
        {
            var file = new PdfDictionary();
            file.Elements.SetName("/Type", "/Filespec");
            file.Elements.SetString("/F", fileName);
            action.Elements["/F"] = file;
        });

    private static PdfLinkAnnotation WithAction(PdfRectangle rect, string type, Action<PdfDictionary> fill)
    {
        var action = new PdfDictionary();
        action.Elements.SetName("/S", type);
        fill(action);
        var link = new PdfLinkAnnotation(rect);
        link.Elements["/A"] = action;
        return link;
    }

    private protected override void Complete(PdfPage page)
    {
        // The page linked to may be added later, so it is looked up when the document is saved.
        if (_page > 0) page.Owner.AddPageLink(this, _page, _point);
    }
}

/// <summary>The annotations of a page.</summary>
public sealed class PdfAnnotations : IEnumerable<PdfAnnotation>
{
    private readonly PdfPage _page;

    internal PdfAnnotations(PdfPage page) => _page = page;

    private PdfArray? Items => _page.Elements.GetArray("/Annots");

    /// <summary>The annotations as an array of references.</summary>
    public PdfArray.ArrayElements Elements => (Items ?? new PdfArray(_page.Owner)).Elements;

    public int Count => Items?.Elements.Count ?? 0;

    public PdfAnnotation this[int index]
    {
        get
        {
            PdfDictionary item = Items?.Elements.GetDictionary(index) ?? throw new ArgumentOutOfRangeException(nameof(index));
            return new PdfAnnotation(_page.Owner, item.CoreDictionary, item.CoreReference);
        }
    }

    public void Add(PdfAnnotation annotation)
    {
        Compat.ThrowIfNull(annotation, nameof(annotation));
        if (_page.Core is null) throw new InvalidOperationException("Add the page to a document before its annotations.");
        annotation.AddTo(_page);
        if (Items is null) _page.Elements["/Annots"] = new PdfArray();
        Items!.Elements.Add(annotation);
    }

    public void Remove(PdfAnnotation annotation)
    {
        Compat.ThrowIfNull(annotation, nameof(annotation));
        for (int i = Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(Items!.Elements.GetDictionary(i)?.CoreDictionary, annotation.CoreDictionary)) Items.Elements.RemoveAt(i);
        }
    }

    public void Clear() => _page.Elements.Remove("/Annots");

    public IEnumerator<PdfAnnotation> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
