using System.Collections;
using PdfNetStack.Documents;
using PdfNetStack.Objects;

namespace PdfNetStack;

/// <summary>One page of a <see cref="PdfDocument"/>.</summary>
public sealed partial class PdfPage
{
    private PdfAnnotationCollection? _annotations;

    internal PdfPage(PdfDocument owner, int number, PdfDictionary dictionary)
    {
        Owner = owner;
        Number = number;
        Dictionary = dictionary;
        owner.RegisterPage(number);
    }

    internal PdfDocument Owner { get; }

    internal int Number { get; }

    /// <summary>
    /// The page dictionary (ISO 32000-1, 7.7.3.3), for features the high level API does not cover.
    /// Inherited attributes (resources, boxes, rotation) are already copied onto it.
    /// </summary>
    public PdfDictionary Dictionary { get; }

    /// <summary>The document this page belongs to.</summary>
    public PdfDocument Document => Owner;

    /// <summary>Zero based position in the document, or -1 once removed.</summary>
    public int Index => Owner.Pages.IndexOf(this);

    /// <summary>The page boundary. Defaults to US Letter when the file does not define one.</summary>
    public PdfRectangle MediaBox
    {
        get => PdfRectangle.From(Dictionary["MediaBox"], Owner.Resolve) ?? PdfRectangle.Letter;
        set => Dictionary.Set("MediaBox", value.ToArray());
    }

    /// <summary>The visible region. Defaults to the media box.</summary>
    public PdfRectangle CropBox
    {
        get => PdfRectangle.From(Dictionary["CropBox"], Owner.Resolve) ?? MediaBox;
        set => Dictionary.Set("CropBox", value.ToArray());
    }

    /// <summary>Media box width in points.</summary>
    public double Width => MediaBox.Width;

    /// <summary>Media box height in points.</summary>
    public double Height => MediaBox.Height;

    /// <summary>Clockwise rotation applied when displaying: 0, 90, 180 or 270.</summary>
    public int Rotation
    {
        get
        {
            int r = Owner.Resolve(Dictionary["Rotate"]) is PdfNumber { IsInteger: true } n ? (int)(n.IntegerValue % 360) : 0;
            return ((r % 360) + 360) % 360 / 90 * 90;
        }

        set
        {
            if (value % 90 != 0) throw new ArgumentOutOfRangeException(nameof(value), "Rotation must be a multiple of 90.");
            int normalized = ((value % 360) + 360) % 360;
            if (normalized == 0) Dictionary.Remove("Rotate");
            else Dictionary.Set("Rotate", PdfNumber.FromInteger(normalized));
        }
    }

    /// <summary>
    /// Starts drawing on this page. Coordinates are points from the top left of the media box,
    /// y down. Dispose the result, or save the document, to write the drawing.
    /// </summary>
    /// <param name="layer">Draw over the existing content, or underneath it.</param>
    public Drawing.PdfGraphics CreateGraphics(Drawing.PdfGraphicsLayer layer = Drawing.PdfGraphicsLayer.Foreground)
    {
        if (Index < 0) throw new InvalidOperationException("The page was removed from its document.");
        return new Drawing.PdfGraphics(this, layer);
    }

    /// <summary>Rotates the page clockwise by <paramref name="degrees"/>, a multiple of 90.</summary>
    public void Rotate(int degrees) => Rotation = Rotation + degrees;

    /// <summary>The page's annotations: links, notes, markup and form widgets. Add new ones here.</summary>
    public PdfAnnotationCollection Annotations => _annotations ??= new PdfAnnotationCollection(this);

    /// <summary>Number of annotations (links, notes, form widgets) on the page.</summary>
    public int AnnotationCount => Owner.Resolve(Dictionary["Annots"]) is PdfArray a ? a.Count : 0;

    /// <summary>
    /// The images the page draws, in drawing order, with where each lands: image XObjects
    /// (inside forms too) and inline images. Damaged content is read as far as it goes.
    /// </summary>
    /// <exception cref="PdfLimitExceededException">The call ran past PdfLimits.Timeout.</exception>
    public IReadOnlyList<PdfPageImage> GetImages() => GetImages(CancellationToken.None);

    /// <summary>
    /// The images the page draws, as <see cref="GetImages()"/> finds them, stopping when
    /// <paramref name="cancellationToken"/> fires.
    /// </summary>
    /// <param name="cancellationToken">Observed while the content is read: before each stream is decoded and every few hundred operators.</param>
    /// <exception cref="OperationCanceledException">Cancelled before the content was read.</exception>
    /// <exception cref="PdfLimitExceededException">The call ran past PdfLimits.Timeout.</exception>
    public IReadOnlyList<PdfPageImage> GetImages(CancellationToken cancellationToken)
    {
        var finder = new PdfPageImage.Finder(Owner) { Cancellation = cancellationToken };
        finder.Run(this);
        return finder.Images;
    }

    /// <summary>
    /// The page's text in reading order: lines top to bottom, words separated by a space, lines by
    /// a line feed. Damaged content and fonts are read as far as they go.
    /// </summary>
    /// <remarks>
    /// Lines follow each run of text's own baseline, so rotated text and vertical writing read in
    /// order too. Columns of prose read one after the other: blocks of at least three lines of a
    /// dozen characters, separated by a gutter of an em or more. Narrower or shorter side by side
    /// text, such as a table, reads row by row. A character the font gives no Unicode value for
    /// reads as U+FFFD; see
    /// <see cref="GetLetters()"/> for what is decoded. <see cref="ExtractText(CancellationToken)"/>
    /// stops a long read when asked.
    /// </remarks>
    /// <example>
    /// <code>
    /// PdfDocument doc = PdfDocument.Open("report.pdf");
    /// foreach (PdfPage page in doc.Pages)
    /// {
    ///     Console.WriteLine(page.ExtractText());
    /// }
    ///
    /// // Words with where they are, for search or redaction.
    /// foreach (PdfWord word in doc.Pages[0].GetWords())
    /// {
    ///     Console.WriteLine($"{word.Text}: {word.Bounds}");
    /// }
    /// </code>
    /// </example>
    /// <exception cref="PdfLimitExceededException">The call ran past PdfLimits.Timeout.</exception>
    public string ExtractText() => ExtractText(CancellationToken.None);

    /// <summary>
    /// The page's text in reading order, as <see cref="ExtractText()"/> reads it, stopping when
    /// <paramref name="cancellationToken"/> fires. Suits servers that bound the time a request may take.
    /// </summary>
    /// <param name="cancellationToken">Observed while the content is read and while the lines are laid out.</param>
    /// <exception cref="OperationCanceledException">Cancelled before the text was read.</exception>
    /// <exception cref="PdfLimitExceededException">The call ran past PdfLimits.Timeout.</exception>
    public string ExtractText(CancellationToken cancellationToken)
    {
        Text.Extraction.TextExtractor extractor = ReadLetters(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        // Laying out the lines counts against the same deadline as reading them.
        return Text.Extraction.TextLayout.Text(extractor.Letters, extractor.CheckLimits);
    }

    /// <summary>
    /// The glyphs the page draws, in content order, with their text, box, baseline and font. Text
    /// inside form XObjects is included. Coordinates are in default user space, before /Rotate.
    /// </summary>
    /// <remarks>
    /// Text comes from the font's /ToUnicode map, else from its encoding and glyph names (Adobe
    /// Glyph List, uniXXXX and uXXXX names), else from an embedded TrueType program's cmap. Spans
    /// marked with /ActualText are one letter holding that text. Composite fonts with a predefined
    /// CJK CMap other than Identity-H, Identity-V and the Unicode CMaps rely on /ToUnicode for their
    /// text and use the default width for spacing. At most 500,000 letters are read per page.
    /// </remarks>
    /// <exception cref="PdfLimitExceededException">The call ran past PdfLimits.Timeout.</exception>
    public IReadOnlyList<PdfLetter> GetLetters() => GetLetters(CancellationToken.None);

    /// <summary>
    /// The glyphs the page draws, as <see cref="GetLetters()"/> reads them, stopping when
    /// <paramref name="cancellationToken"/> fires.
    /// </summary>
    /// <param name="cancellationToken">Observed while the content is read: before each stream is decoded and every few hundred operators.</param>
    /// <exception cref="OperationCanceledException">Cancelled before the content was read.</exception>
    /// <exception cref="PdfLimitExceededException">The call ran past PdfLimits.Timeout.</exception>
    public IReadOnlyList<PdfLetter> GetLetters(CancellationToken cancellationToken) => ReadLetters(cancellationToken).Letters;

    /// <summary>Walks the content for its letters; the extractor keeps the call's deadline for the work that follows.</summary>
    private Text.Extraction.TextExtractor ReadLetters(CancellationToken cancellationToken)
    {
        var extractor = new Text.Extraction.TextExtractor(Owner) { Cancellation = cancellationToken };
        extractor.Run(this);
        return extractor;
    }

    /// <summary>
    /// The page's words in reading order, as <see cref="ExtractText()"/> reads them: letters on one
    /// line, split at space characters and at gaps wider than 0.15 times the font size.
    /// </summary>
    /// <exception cref="PdfLimitExceededException">The call ran past PdfLimits.Timeout.</exception>
    public IReadOnlyList<PdfWord> GetWords() => GetWords(CancellationToken.None);

    /// <summary>
    /// The page's words in reading order, as <see cref="GetWords()"/> finds them, stopping when
    /// <paramref name="cancellationToken"/> fires.
    /// </summary>
    /// <param name="cancellationToken">Observed while the content is read and while the lines are laid out.</param>
    /// <exception cref="OperationCanceledException">Cancelled before the words were read.</exception>
    /// <exception cref="PdfLimitExceededException">The call ran past PdfLimits.Timeout.</exception>
    public IReadOnlyList<PdfWord> GetWords(CancellationToken cancellationToken)
    {
        Text.Extraction.TextExtractor extractor = ReadLetters(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return [.. Text.Extraction.TextLayout.Lines(extractor.Letters, extractor.CheckLimits).SelectMany(line => line)];
    }
}

/// <summary>The ordered pages of a document.</summary>
public sealed class PdfPageCollection : IReadOnlyList<PdfPage>
{
    private readonly PdfDocument _owner;
    private readonly List<PdfPage> _pages = new();

    internal PdfPageCollection(PdfDocument owner) => _owner = owner;

    /// <inheritdoc />
    public int Count => _pages.Count;

    /// <inheritdoc />
    public PdfPage this[int index] => _pages[index];

    /// <summary>Position of a page, or -1.</summary>
    public int IndexOf(PdfPage page) => _pages.IndexOf(page);

    internal void Attach(PdfPage page) => _pages.Add(page);

    /// <summary>Appends a blank page.</summary>
    public PdfPage Add(PdfRectangle mediaBox) => Insert(_pages.Count, mediaBox);

    /// <summary>Inserts a blank page at <paramref name="index"/>.</summary>
    public PdfPage Insert(int index, PdfRectangle mediaBox)
    {
        Compat.ThrowIfGreaterThan((uint)index, (uint)_pages.Count, nameof(index));
        if (mediaBox.Width <= 0 || mediaBox.Height <= 0) throw new ArgumentException("Page size must be positive.", nameof(mediaBox));
        var dict = new PdfDictionary();
        dict.Set("Type", new PdfName("Page"));
        dict.Set("MediaBox", mediaBox.ToArray());
        dict.Set("Resources", new PdfDictionary());
        var page = new PdfPage(_owner, _owner.Add(dict), dict);
        _pages.Insert(index, page);
        return page;
    }

    /// <summary>Removes the page at <paramref name="index"/>. Links and bookmarks pointing to it become empty.</summary>
    public void RemoveAt(int index) => _pages.RemoveAt(index);

    /// <summary>Removes a page. Returns false when it is not in this document.</summary>
    public bool Remove(PdfPage page) => _pages.Remove(page);

    /// <summary>Moves a page to a new position.</summary>
    public void Move(int fromIndex, int toIndex)
    {
        PdfPage page = _pages[fromIndex];
        _pages.RemoveAt(fromIndex);
        _pages.Insert(toIndex, page);
    }

    /// <summary>
    /// Copies pages, from this or another document, to the end of this document, or to
    /// <paramref name="index"/>. Links between pages copied in the same call keep working; links to
    /// pages that are not copied become empty. Returns the new pages.
    /// </summary>
    /// <param name="pages">The pages to copy.</param>
    /// <param name="index">Where to insert them; null appends.</param>
    /// <exception cref="ArgumentNullException"><paramref name="pages"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="pages"/> holds a null page.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative or past the last page.</exception>
    /// <exception cref="InvalidOperationException">
    /// A page comes from another document that does not permit copying its content
    /// (<see cref="PdfPermissions.CopyContent"/>) and was not opened with the owner password.
    /// </exception>
    public IReadOnlyList<PdfPage> Import(IEnumerable<PdfPage> pages, int? index = null) => Import(pages, index, CancellationToken.None);

    /// <summary>
    /// Copies pages, from this or another document, as <see cref="Import(IEnumerable{PdfPage}, int?)"/>
    /// does, stopping when <paramref name="cancellationToken"/> fires. Returns the new pages.
    /// </summary>
    /// <param name="pages">The pages to copy.</param>
    /// <param name="index">Where to insert them; null appends.</param>
    /// <param name="cancellationToken">
    /// Observed while <paramref name="pages"/> is read, and while pages and the objects they use are
    /// copied. When it fires, no page is added and the document's form and structure tree are as
    /// they were, and the objects copied so far are removed. With pages from several documents,
    /// those are copied one document at a time, and the form fields and structure elements of
    /// documents copied before the token fired stay, tied to no page: discard the document then.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="pages"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="pages"/> holds a null page.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative or past the last page.</exception>
    /// <exception cref="InvalidOperationException">
    /// A page comes from another document that does not permit copying its content
    /// (<see cref="PdfPermissions.CopyContent"/>) and was not opened with the owner password.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancelled before the pages were added, even with no page to copy.</exception>
    public IReadOnlyList<PdfPage> Import(IEnumerable<PdfPage> pages, int? index, CancellationToken cancellationToken)
    {
        Compat.ThrowIfNull(pages, nameof(pages));
        cancellationToken.ThrowIfCancellationRequested();

        // The sequence may be lazy and long: each page read is a moment to stop.
        var source = new List<PdfPage>();
        foreach (PdfPage page in pages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            source.Add(page ?? throw new ArgumentException("The pages to import hold a null page.", nameof(pages)));
        }

        int at = index ?? _pages.Count;
        Compat.ThrowIfGreaterThan((uint)at, (uint)_pages.Count, nameof(index));

        // Import per source document, so links between pages of one source resolve, then restore
        // the caller's order. A page listed twice is copied twice, by the same call, so a failure
        // takes back every copy of the source.
        var copies = new Dictionary<PdfPage, Queue<PdfPage>>();
        foreach (IGrouping<PdfDocument, PdfPage> group in source.GroupBy(p => p.Owner))
        {
            List<PdfPage> originals = [.. group];
            IReadOnlyList<PdfPage> imported = _owner.ImporterFor(group.Key).Import(originals, cancellationToken);
            for (int i = 0; i < originals.Count; i++)
            {
                if (!copies.TryGetValue(originals[i], out Queue<PdfPage>? queue)) copies[originals[i]] = queue = new Queue<PdfPage>();
                queue.Enqueue(imported[i]);
            }
        }

        var ordered = source.Select(p => copies[p].Dequeue()).ToList();
        _pages.InsertRange(at, ordered);
        return ordered;
    }

    /// <summary>Removes every page.</summary>
    public void Clear() => _pages.Clear();

    /// <inheritdoc />
    public IEnumerator<PdfPage> GetEnumerator() => _pages.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
