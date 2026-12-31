namespace PdfSharp.Pdf.Advanced;

/// <summary>The content streams of a page, in the order they are drawn.</summary>
public sealed class PdfContents : PdfArray
{
    private readonly PdfPage _page;

    internal PdfContents(PdfPage page, CoreObjects.PdfArray streams)
        : base(page.Owner, streams, null) => _page = page;

    /// <summary>The page's content streams as a list that writes through, even when the page has a single stream or none.</summary>
    internal static PdfContents Of(PdfPage page)
    {
        CoreObjects.PdfDictionary dictionary = page.CoreDictionary;
        CoreObjects.PdfObject? contents = dictionary["Contents"];
        if (page.Owner?.Core.Resolve(contents) is CoreObjects.PdfArray streams) return new PdfContents(page, streams);
        streams = contents is null ? new CoreObjects.PdfArray() : CoreObjects.PdfArray.Of([contents]);
        dictionary.Set("Contents", streams);
        return new PdfContents(page, streams);
    }

    /// <summary>Adds an empty stream drawn after the others.</summary>
    public PdfContent AppendContent() => Insert(Elements.Count);

    /// <summary>Adds an empty stream drawn before the others.</summary>
    public PdfContent PrependContent() => Insert(0);

    /// <summary>Joins the streams into one, which becomes the page's content.</summary>
    public PdfContent CreateSingleContent()
    {
        using var joined = new MemoryStream();
        for (int i = 0; i < Elements.Count; i++)
        {
            if (Elements.GetDictionary(i)?.Stream?.UnfilteredValue is not { } data) continue;
            joined.Write(data, 0, data.Length);

            // A stream may end in the middle of a line, never of a token.
            joined.WriteByte((byte)'\n');
        }

        Elements.Clear();
        PdfContent content = AppendContent();
        content.Stream!.Value = joined.ToArray();
        return content;
    }

    private PdfContent Insert(int index)
    {
        var content = new PdfContent(_page.Owner);
        Elements.Insert(index, content);
        return content;
    }
}

/// <summary>One content stream.</summary>
public sealed class PdfContent : PdfDictionary
{
    public PdfContent(PdfDocument document)
        : base(document) => CreateStream([]);
}
