using System.Globalization;
using PdfNetStack.Content;
using PdfNetStack.Filters;
using PdfNetStack.Imaging;
using PdfNetStack.Objects;
using PdfNetStack.Parsing;

namespace PdfNetStack.Optimization;

/// <summary>
/// Proves that two PDFs describe the same document: walks both object graphs in lockstep from
/// the trailer and compares every reachable value. Streams are compared by decoded content, so
/// a different compression of the same bytes is equal (and bytes carried over under the same
/// filters are equal without being decoded), while any change to page content, fonts,
/// images, annotations, metadata or structure is reported with its path. JPEG data is compared
/// by DCT coefficients, so a re-encoding of the same image is equal too, and bilevel images by
/// their pixels, so samples or Group 3 data coded again as Group 4 are equal. Lossy image changes are
/// accepted only where <see cref="VerificationRules.Images"/> allows them. The lossless structural
/// passes are accepted when <see cref="VerificationRules"/> allows them, each checked against an
/// analysis of the source: resource entries no content can name may be missing, content streams
/// may differ in layout but not in tokens, and a TrueType program may change where no glyph its
/// fonts show is affected.
/// </summary>
internal sealed class EquivalenceVerifier
{
    private static readonly HashSet<string> EncodingKeys = new(StringComparer.Ordinal) { "Length", "Filter", "DecodeParms", "DL" };

    private readonly PdfFile _a;
    private readonly PdfFile _b;
    private readonly HashSet<string> _ignoredSourceKeys;
    private static readonly HashSet<string> SizeKeys = new(StringComparer.Ordinal) { "Width", "Height" };

    private readonly long _decodeLimit;
    private readonly ImageAllowance _allowance;
    private readonly VerificationRules _rules;
    private readonly Lazy<ContentAnalysis?> _analysis;
    private readonly Lazy<Dictionary<int, HashSet<int>>> _fontPrograms;
    private readonly Lazy<Dictionary<int, FontSubsetter.Candidate>> _fontSubsets;
    private readonly Lazy<HashSet<(PdfDictionary, string)>> _taggable;
    private readonly Dictionary<string, HashSet<int>> _newTags = new(StringComparer.Ordinal);
    private readonly Lazy<HashSet<int>> _type1Programs;
    private readonly HashSet<int> _converted = [];

    // Set by the analysis, maybe on its own thread; read only once the analysis is in.
    private List<int> _sourceOrder = [];

    // The analysis of the source, run on a thread of its own while the walk goes on, when the
    // rules let any difference depend on it; null otherwise, and it then runs only if asked for.
    private readonly Task<ContentAnalysis?>? _background;
    private readonly CancellationTokenSource? _backgroundStop;

    // Resource entries missing from the output, to be proven unused once the analysis is in,
    // in walk order: each with where the walk was, to compare it as the walk would have.
    private readonly List<PruneCheck> _pruned = [];
    private readonly HashSet<(int, int)> _visited = new();
    private readonly Dictionary<int, int> _aToB = new();
    private readonly Dictionary<int, int> _bToA = new();
    private readonly Queue<(int A, int B, PathNode Path)> _pending = new();

    // Where the walk is: the object being compared and the keys and indexes from it down to the
    // value at hand. A path is only rendered when a difference is reported.
    private readonly List<Segment> _segments = [];
    private PathNode _node = PathNode.Trailer;
    private readonly List<StreamJob> _streams = new();
    private readonly Dictionary<(bool, int), byte[]?> _globals = new();

    // Output XObjects found without the /Name their source has, each with the path that found it.
    private readonly Dictionary<int, string> _unnamed = new();

    // /Name is required in PDF 1.0 only, so an output at that version keeps every one.
    private readonly bool _namesMayGo;

    private EquivalenceVerifier(PdfFile a, PdfFile b, VerificationRules rules, long decodeLimit, CancellationToken ct)
    {
        _a = a;
        _b = b;
        _rules = rules;
        _ignoredSourceKeys = new HashSet<string>(rules.IgnoredSourceKeys, StringComparer.Ordinal);
        _decodeLimit = decodeLimit;
        _allowance = rules.Images;
        _namesMayGo = rules.AllowXObjectNameRemoval
            && decimal.TryParse(b.HeaderVersion, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal version) && version > 1.0m;

        // The walk reads the source on this thread and the analysis reads it on another: both
        // only read, and the file parses objects under its own lock. Without a rule that needs
        // it, the source is analysed only once a difference asks for it.
        if (rules.AllowResourcePruning || rules.AllowContentCompaction || rules.AllowFontMerging || rules.AllowFontSubsetting || rules.AllowFontConversion)
        {
            _backgroundStop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            CancellationToken stop = _backgroundStop.Token;
            // A thread of its own: workers that need the result wait for it, and must not also
            // keep it from starting on a busy pool.
            _background = Task.Factory.StartNew(() => Analyze(stop), stop, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        _analysis = new Lazy<ContentAnalysis?>(() => _background is { } background ? background.GetAwaiter().GetResult() : Analyze(ct));
        _fontPrograms = new Lazy<Dictionary<int, HashSet<int>>>(() =>
            _analysis.Value is { } analysis ? FontProgramMerger.MergeablePrograms(_a, analysis, _decodeLimit) : new Dictionary<int, HashSet<int>>());

        // The programs a subset may replace, and the glyphs each must keep, from the source alone.
        _fontSubsets = new Lazy<Dictionary<int, FontSubsetter.Candidate>>(() =>
            _analysis.Value is { } analysis
                ? FontSubsetter.Plan(_a, analysis, _sourceOrder, PdfOptimizer.IsPdfA1(_a, _decodeLimit), _decodeLimit, ct).Where(p => p.Value.Skip is null).ToDictionary(p => p.Key, p => p.Value)
                : new Dictionary<int, FontSubsetter.Candidate>());
        _taggable = new Lazy<HashSet<(PdfDictionary, string)>>(() =>
            [.. _fontSubsets.Value.Values.SelectMany(c => c.Names).Select(n => (n.Dictionary, n.Key))]);
        _type1Programs = new Lazy<HashSet<int>>(() => _analysis.Value is { } analysis ? Type1Converter.Candidates(_a, analysis.References, _sourceOrder) : []);
    }

    private ContentAnalysis? Analyze(CancellationToken ct)
    {
        try
        {
            ObjectGraph graph = ObjectGraph.Collect(_a, stripThumbnails: false, stripPieceInfo: false, ct);
            _sourceOrder = graph.Order;
            return ContentAnalysis.Run(_a, graph.Order, _ignoredSourceKeys, _decodeLimit, ct);
        }
        catch (PdfFormatException)
        {
            return null;
        }
    }

    /// <param name="Node">The object the stream was reached in; with <paramref name="Relative"/>, its path.</param>
    /// <param name="Images">Source and output geometry, set when the image may have been resampled.</param>
    private sealed record StreamJob(PdfStream A, PdfStream B, int NumberA, PathNode Node, string Relative, List<FilterSpec>? FiltersA, List<FilterSpec>? FiltersB, (ImageGeometry A, ImageGeometry B)? Images)
    {
        public string Path => Node.Render() + Relative;

        /// <summary>Set for a bilevel image whose output is CCITT data, to be compared by pixels.</summary>
        public BilevelJob? Bilevel { get; init; }

        /// <summary>The decoded JBIG2Globals of the source and of the output, for a resampled JBIG2 image.</summary>
        public (byte[]? A, byte[]? B) Globals { get; init; }

        /// <summary>Set for a Type 1 program the output holds as CFF, to be compared glyph by glyph.</summary>
        public bool Type1AsCff { get; init; }
    }

    /// <summary>A bilevel image coded again, with the CCITT parameters the walk read from each side.</summary>
    /// <param name="Source">The source's parameters, or null when it is stored as samples.</param>
    /// <param name="Output">The output's parameters, or null when it is JBIG2 data.</param>
    private sealed record BilevelJob(int Width, int Height, CcittParameters? Source, CcittParameters? Output);

    public int ObjectsCompared { get; private set; }

    public int StreamsCompared { get; private set; }

    /// <param name="rules">The changes beyond re-encoding that the output may contain.</param>
    /// <returns>Null when equivalent, otherwise a description of the first difference found.</returns>
    public static string? Verify(PdfFile source, PdfFile output, VerificationRules rules, long decodeLimit, int parallelism, CancellationToken ct, out int objectsCompared)
    {
        // Encrypted files are walked decrypted; their protection must be the same as well.
        objectsCompared = 0;
        if (Security.EncryptionEquivalence.Find(source, output) is { } encryption) return encryption;

        var v = new EquivalenceVerifier(source, output, rules, decodeLimit, ct);
        try
        {
            string? difference = v.Run(parallelism, ct);
            objectsCompared = v.ObjectsCompared;
            return difference;
        }
        finally
        {
            v.StopBackground();
        }
    }

    /// <summary>Ends the background analysis when the walk ended without it, and waits for it to leave the files.</summary>
    private void StopBackground()
    {
        if (_background is null) return;
        _backgroundStop!.Cancel();
        try
        {
            _background.Wait();
        }
        catch (AggregateException)
        {
            // Its failure, if it mattered, was thrown where its result was asked for.
        }

        _backgroundStop.Dispose();
    }

    private string? Run(int parallelism, CancellationToken ct)
    {
        foreach (string key in new[] { "Root", "Info", "ID" })
        {
            string? d = CompareAt(key, _a.Trailer[key], _b.Trailer[key], 0);
            if (d is not null) return FirstPrunedDifference() ?? d;
        }

        int n = 0;
        while (_pending.Count > 0)
        {
            if ((++n & 1023) == 0) ct.ThrowIfCancellationRequested();
            (int a, int b, PathNode path) = _pending.Dequeue();
            _node = path;
            _segments.Clear();
            ObjectsCompared++;
            string? d = CompareResolved(_a.GetObject(a), _b.GetObject(b), 0, a, b);
            if (d is not null) return FirstPrunedDifference() ?? d;
        }

        // Entries the walk let go missing were decided in the walk before; then the XObject names
        // it let go, the new subset tags, and only then anything the stream data can show.
        string? pruned = FirstPrunedDifference();
        if (pruned is not null) return pruned;
        if (UnneededNameRemoval() is { } removed) return removed;
        if (CheckNewTags() is { } tagDifference) return tagDifference;

        // Filter parameters were resolved during the walk; stream content is compared in parallel.
        // Each comparison holds both sides decoded at once, so it takes a share of the same memory
        // budgets as the rewrite: per run and per process. Without that the proof, not the rewrite,
        // set the peak on image heavy files.
        var jobs = _streams;
        string? failure = null;
        var gate = new StreamRecompressor.MemoryGate(2 * _decodeLimit);
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = parallelism, CancellationToken = ct }, (job, state) =>
        {
            StreamRecompressor.MemoryGate.Share share = gate.Enter(StreamRecompressor.ExpectedDecodedSize(_a, job.A, _decodeLimit) + StreamRecompressor.ExpectedDecodedSize(_b, job.B, _decodeLimit), ct);
            string? d;
            try
            {
                d = CompareStreamData(job);
            }
            finally
            {
                gate.Exit(share);
            }

            if (d is not null)
            {
                Interlocked.CompareExchange(ref failure, d, null);
                state.Stop();
            }
        });

        StreamsCompared = jobs.Count;
        return failure;
    }

    private const int MaxPathLength = 256;

    /// <summary>One step down from the object being compared: a dictionary key, or an array index when the key is null.</summary>
    private readonly record struct Segment(string? Key, int Index);

    /// <summary>
    /// An object queued for comparison and how the walk reached it: the path of the object that
    /// referred to it and the steps from there. Rendering it gives the path the walk used to
    /// build eagerly for every value it compared.
    /// </summary>
    private sealed class PathNode(PathNode? parent, string relative, int number)
    {
        public static readonly PathNode Trailer = new(null, "trailer", -1);

        public string Render()
        {
            var chain = new List<PathNode>();
            for (PathNode? n = this; n is not null; n = n.Parent) chain.Add(n);
            string path = "";
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                PathNode n = chain[i];
                string full = path + n.Relative;

                // A path names where a difference is; past a few hundred characters, as down a
                // page tree nested thousands deep, the object's number names it as well.
                path = n.Number < 0 || full.Length <= MaxPathLength ? full : Compat.Format("object {0}", n.Number);
            }

            return path;
        }

        private PathNode? Parent { get; } = parent;

        private string Relative { get; } = relative;

        private int Number { get; } = number;
    }

    /// <summary>The steps below the object being compared, as the path writes them.</summary>
    private string Steps()
    {
        if (_segments.Count == 0) return "";
        var sb = new System.Text.StringBuilder();
        foreach (Segment segment in _segments)
        {
            if (segment.Key is { } key) sb.Append('/').Append(key);
            else sb.Append('[').Append(segment.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(']');
        }

        return sb.ToString();
    }

    /// <summary>The path of the value being compared, for a difference report.</summary>
    private string Here() => _node.Render() + Steps();

    private string? CompareAt(string key, PdfObject? a, PdfObject? b, int depth)
    {
        _segments.Add(new Segment(key, 0));
        string? d = Compare(a, b, depth);
        _segments.RemoveAt(_segments.Count - 1);
        return d;
    }

    private string? CompareAt(int index, PdfObject? a, PdfObject? b, int depth)
    {
        _segments.Add(new Segment(null, index));
        string? d = Compare(a, b, depth);
        _segments.RemoveAt(_segments.Count - 1);
        return d;
    }

    private string? Compare(PdfObject? a, PdfObject? b, int depth)
    {
        if (depth > PdfParser.MaxNesting) return Here() + ": nesting too deep to verify";

        if (a is PdfReference ra && b is PdfReference rb)
        {
            bool aExists = _a.Exists(ra.Number) && _a.GetObject(ra.Number) is not PdfNull;
            bool bExists = _b.Exists(rb.Number) && _b.GetObject(rb.Number) is not PdfNull;
            if (!aExists || !bExists)
            {
                return aExists == bExists ? null : Here() + ": reference resolves differently";
            }

            // Object identity: one source object must always land on the same output object, and
            // two source objects may share an output object only when merging them is harmless.
            if (_aToB.TryGetValue(ra.Number, out int mappedB) && mappedB != rb.Number)
            {
                return Here() + ": one source object maps to two output objects";
            }

            if (_bToA.TryGetValue(rb.Number, out int mappedA) && mappedA != ra.Number && !Mergeable(_b.GetObject(rb.Number)))
            {
                return Here() + ": two distinct source objects were merged into one";
            }

            _aToB[ra.Number] = rb.Number;
            _bToA.TryAdd(rb.Number, ra.Number);
            if (_visited.Add((ra.Number, rb.Number))) _pending.Enqueue((ra.Number, rb.Number, new PathNode(_node, Steps(), ra.Number)));
            return null;
        }

        return CompareResolved(_a.Resolve(a), _b.Resolve(b), depth);
    }

    private static bool Mergeable(PdfObject obj) => obj switch
    {
        PdfStream s => !Deduplicator.HasIdentity(s.Dictionary),
        PdfDictionary d => !Deduplicator.HasIdentity(d),
        _ => true,
    };

    /// <param name="numberA">Object number of <paramref name="a"/> when it is an indirect object, else -1.</param>
    /// <param name="numberB">Object number of <paramref name="b"/> when it is an indirect object, else -1.</param>
    private string? CompareResolved(PdfObject? a, PdfObject? b, int depth, int numberA = -1, int numberB = -1)
    {
        a ??= PdfNull.Instance;
        b ??= PdfNull.Instance;

        switch (a)
        {
            case PdfNull:
                return b is PdfNull ? null : Here() + ": null vs value";
            case PdfBoolean ab:
                return b is PdfBoolean bb && ab.Value == bb.Value ? null : Here() + ": boolean differs";
            case PdfNumber an:
                return b is PdfNumber bn && an.SameValue(bn) ? null : Here() + ": number differs";
            case PdfName aName:
                return b is PdfName bName && aName.Value == bName.Value ? null : Here() + ": name differs";
            case PdfString aStr:
                return b is PdfString bStr && aStr.Value.AsSpan().SequenceEqual(bStr.Value) ? null : Here() + ": string differs";
            case PdfArray aArr:
            {
                if (b is not PdfArray bArr) return Here() + ": array vs other";
                if (aArr.Count != bArr.Count) return Here() + $": array length {aArr.Count} vs {bArr.Count}";
                for (int i = 0; i < aArr.Count; i++)
                {
                    string? d = CompareAt(i, aArr[i], bArr[i], depth + 1);
                    if (d is not null) return d;
                }

                return null;
            }

            case PdfDictionary aDict:
                return b is PdfDictionary bDict ? CompareDictionaries(aDict, bDict, depth, -1, -1) : Here() + ": dictionary vs other";
            case PdfStream aStream:
            {
                if (b is not PdfStream bStream) return Here() + ": stream vs other";
                List<FilterSpec>? fa = SafeFilters(_a, aStream);
                List<FilterSpec>? fb = SafeFilters(_b, bStream);

                // A resampled image may change its size and its coding between raw samples and
                // JPEG; the data comparison proves the rest. Images the lossy pass never changes
                // must match exactly, whatever the allowance says.
                (ImageGeometry, ImageGeometry)? images = null;
                if (numberA >= 0 && _allowance.MayResample(numberA) && fa is not null && fb is not null
                    && LossyImages.MayResample(_a, aStream.Dictionary) && !LossyImages.HasMatteSoftMask(_a, aStream.Dictionary)
                    && LossyImages.Geometry(_a, aStream.Dictionary, fa) is { } ga
                    && ((ga is { Coding: ImageCoding.Raw, Components: 3, Bits: 8 } ? LossyImages.PaletteGeometry(_b, bStream.Dictionary, fb) : null) ?? LossyImages.Geometry(_b, bStream.Dictionary, fb)) is { } gb)
                {
                    // A soft mask with /Matte must keep its image's size (ISO 32000-1, 11.6.5.3).
                    bool resized = ga.Width != gb.Width || ga.Height != gb.Height;
                    if (resized && LossyImages.HasMatteSoftMask(_b, bStream.Dictionary)) return Here() + ": image with a /Matte soft mask changed size";

                    // The lossy pass changes a bilevel image only by reducing it, and never writes
                    // JPEG 2000 or JBIG2: at the same size these must match exactly (bilevel images
                    // by their pixels).
                    bool exact = !resized && (ga.Bits == 1 || (ga.Coding == gb.Coding && ga.Coding is ImageCoding.Jpx or ImageCoding.Jbig2));
                    if (!exact) images = (ga, gb);
                }

                // A JPEG 2000 image may leave /BitsPerComponent to its data; samples or a JPEG made from it state 8.
                bool bitsMayAppear = images is { Item1.Coding: ImageCoding.Jpx, Item2.Coding: not ImageCoding.Jpx };
                bool palette = images is { Item2.Palette: not null };
                string? d = CompareDictionaries(aStream.Dictionary, bStream.Dictionary, depth, numberA, numberB, isStream: true, sizeMayChange: images is not null, bitsMayAppear: bitsMayAppear, paletteAppears: palette);
                if (d is not null) return d;

                // A palette stands for samples in the source's own color space.
                if (palette)
                {
                    d = CompareAt("ColorSpace", aStream.Dictionary["ColorSpace"] ?? PdfNull.Instance, images!.Value.Item2.PaletteBase ?? PdfNull.Instance, depth + 1);
                    if (d is not null) return d;
                }

                BilevelJob? bilevel = null;
                (byte[]?, byte[]?) globals = default;
                if (fa is not null && fb is not null && images is null)
                {
                    var ka = fa.SkipWhile(f => StreamCodec.IsDecodable(f.Name)).ToList();
                    var kb = fb.SkipWhile(f => StreamCodec.IsDecodable(f.Name)).ToList();
                    bilevel = BilevelRecoding(aStream, ka, kb);

                    // Parameters of filters that stay encoded (JBIG2Globals, DCT settings) are part of
                    // the content, and may reference other objects, so they go through the full walk.
                    // Bilevel images coded again are compared by their pixels instead.
                    if (bilevel is null)
                    {
                        if (ka.Count != kb.Count) return Here() + ": encoded filter chain differs";
                        for (int i = 0; i < ka.Count; i++)
                        {
                            if (ka[i].Name != kb[i].Name) return Here() + ": encoded filter differs";
                            d = CompareAt("DecodeParms", ka[i].Parms ?? PdfNull.Instance, kb[i].Parms ?? PdfNull.Instance, depth + 1);
                            if (d is not null) return d;
                        }
                    }
                }
                else if (images is { } g && fa is not null && fb is not null)
                {
                    globals = (Globals(_a, fa, g.Item1), Globals(_b, fb, g.Item2));
                }

                _streams.Add(new StreamJob(aStream, bStream, numberA, _node, Steps(), fa, fb, images) { Bilevel = bilevel, Globals = globals, Type1AsCff = numberA >= 0 && _converted.Contains(numberA) });
                return null;
            }

            default:
                return Here() + ": unexpected object";
        }
    }

    /// <summary>
    /// A bilevel image the rules allow to be coded again, whose output is CCITT data with
    /// parameters every reader takes alike, or JBIG2 data with no JBIG2Globals, and whose source
    /// is samples or such CCITT data. Null when the encoded filters must be compared as they are.
    /// </summary>
    private BilevelJob? BilevelRecoding(PdfStream a, List<FilterSpec> ka, List<FilterSpec> kb)
    {
        if (!_rules.AllowBilevelRecoding || BilevelImages.Size(_a, a.Dictionary) is not { } size) return null;
        CcittParameters? outputParameters = null;
        bool jbig2 = kb is [{ Name: "JBIG2Decode" } j] && j.Parms is null or PdfNull;
        if (!jbig2 && (kb is not [{ Name: "CCITTFaxDecode" } output] || (outputParameters = BilevelImages.Parameters(output.Parms, size.Width, size.Height, _b.Resolve)) is null)) return null;
        if (ka.Count == 0) return new BilevelJob(size.Width, size.Height, null, outputParameters);
        return ka is [{ Name: "CCITTFaxDecode" } source] && BilevelImages.Parameters(source.Parms, size.Width, size.Height, _a.Resolve) is { } sourceParameters
            ? new BilevelJob(size.Width, size.Height, sourceParameters, outputParameters)
            : null;
    }

    /// <summary>The decoded JBIG2Globals of a JBIG2 image, read once per stream and side; null without them.</summary>
    private byte[]? Globals(PdfFile file, List<FilterSpec> filters, ImageGeometry geometry)
    {
        if (geometry.Coding != ImageCoding.Jbig2 || file.Resolve(filters[^1].Parms) is not PdfDictionary parms || parms["JBIG2Globals"] is not { } globals) return null;
        if (globals is not PdfReference r) return LossyImages.ReadGlobals(file, globals, _decodeLimit);
        var key = (file == _a, r.Number);
        if (!_globals.TryGetValue(key, out byte[]? data)) _globals[key] = data = LossyImages.ReadGlobals(file, r, _decodeLimit);
        return data;
    }

    /// <param name="numberA">Object number of the source stream whose dictionary this is, else -1.</param>
    /// <param name="numberB">Object number of the output stream whose dictionary this is, else -1.</param>
    /// <param name="bitsMayAppear">/BitsPerComponent 8 may be in the output only.</param>
    /// <param name="paletteAppears">The output is the source with a palette: its /ColorSpace and /BitsPerComponent are checked apart.</param>
    private string? CompareDictionaries(PdfDictionary a, PdfDictionary b, int depth, int numberA, int numberB, bool isStream = false, bool sizeMayChange = false, bool bitsMayAppear = false, bool paletteAppears = false)
    {
        // A merged or subset TrueType program has a new length; /Length1 describes the encoding of
        // the data. Decided only when the lengths differ, as it needs the source analysis.
        bool mergedProgram = isStream && numberA >= 0 &&
            _a.Resolve(a["Length1"]) is PdfNumber l1 && _b.Resolve(b["Length1"]) is PdfNumber l2 && !l1.SameValue(l2) &&
            ((_rules.AllowFontMerging && _fontPrograms.Value.ContainsKey(numberA)) || (_rules.AllowFontSubsetting && _fontSubsets.Value.ContainsKey(numberA)));

        // A Type 1 program written as CFF loses its Type 1 lengths and gains /Subtype /Type1C.
        bool converted = isStream && numberA >= 0 && _converted.Contains(numberA);

        // Inherited page attributes may move between tree nodes and pages. Nodes are not compared
        // on them; each page is compared on the values it ends up with.
        bool page = !isStream && _rules.AllowInheritedAttributes && a.GetName("Type") == "Page" && b.GetName("Type") == "Page";
        bool node = !isStream && _rules.AllowInheritedAttributes && a.GetName("Type") == "Pages" && b.GetName("Type") == "Pages";
        if (page)
        {
            foreach (string key in InheritedAttributes.Keys)
            {
                string? d = CompareAt(key, Effective(_a, a, key), Effective(_b, b, key), depth + 1);
                if (d is not null) return d;
            }
        }

        foreach (string key in a.Keys)
        {
            if (isStream && EncodingKeys.Contains(key)) continue;
            if (sizeMayChange && SizeKeys.Contains(key)) continue;
            if (paletteAppears && key is "ColorSpace" or "BitsPerComponent") continue;
            if (mergedProgram && key == "Length1") continue;
            if ((page || node) && Inheritable(key)) continue;
            if (_ignoredSourceKeys.Contains(key) && b[key] is null) continue;
            if (isStream && key == "Name" && b[key] is null && _namesMayGo && numberB >= 0 && Deduplicator.IsXObject(a))
            {
                // Proven once the walk has mapped every source object (see UnneededNameRemoval).
                _unnamed.TryAdd(numberB, Here() + "/Name");
                continue;
            }

            if (b[key] is null && _rules.AllowResourcePruning)
            {
                // A converted program's Type 1 lengths may go whatever the analysis says.
                if (converted && key is "Length1" or "Length2" or "Length3") continue;

                // Decided once the analysis is in; the walk goes on meanwhile. Nothing below lets
                // a missing entry go except a converted program's /FontFile, whose check needs the
                // analysis anyway: that one is decided here, in the order the walk always had.
                if (key != "FontFile")
                {
                    _pruned.Add(new PruneCheck(_node, [.. _segments], a, key, depth));
                    continue;
                }

                if (Unused(a, key)) continue;
            }

            if (key is "BaseFont" or "FontName" && SubsetTagged(a, b, key)) continue;
            if (converted && key is "Length1" or "Length2" or "Length3" && b[key] is null) continue;
            if (key == "FontFile" && b[key] is null && Type1AsCff(a, b) is { } program)
            {
                // The descriptor names the same program under /FontFile3; its data is proven glyph by glyph.
                _converted.Add(program);
                string? moved = CompareAt("FontFile", a[key], b["FontFile3"], depth + 1);
                if (moved is not null) return moved;
                continue;
            }

            string? d = CompareAt(key, a[key], b[key] ?? PdfNull.Instance, depth + 1);
            if (d is not null) return d;
        }

        foreach (string key in b.Keys)
        {
            if (isStream && EncodingKeys.Contains(key)) continue;
            if (sizeMayChange && SizeKeys.Contains(key)) continue;
            if (mergedProgram && key == "Length1") continue;
            if ((page || node) && Inheritable(key)) continue;
            if (a.ContainsKey(key)) continue;
            if (bitsMayAppear && key == "BitsPerComponent" && _b.Resolve(b[key]) is PdfNumber { IsInteger: true, IntegerValue: 8 }) continue;
            if (converted && key == "Subtype" && b.GetName(key) == "Type1C") continue;
            if (key == "FontFile3" && Type1AsCff(a, b) is not null) continue;
            if (_b.Resolve(b[key]) is not PdfNull) return Here() + "/" + key + ": key only in output";
        }

        return null;
    }

    /// <summary>
    /// The first output XObject that lost its /Name where the deduplicator would not have removed
    /// it: it removes the name only from an object that copies naming it differently were merged
    /// into, so that no copy is left with another copy's name. Null when every removal is one of those.
    /// </summary>
    private string? UnneededNameRemoval()
    {
        if (_unnamed.Count == 0) return null;
        var names = new Dictionary<int, List<PdfObject?>>();
        foreach (KeyValuePair<int, int> pair in _aToB)
        {
            if (!_unnamed.ContainsKey(pair.Value) || _a.GetObject(pair.Key) is not PdfStream source) continue;
            if (!names.TryGetValue(pair.Value, out List<PdfObject?>? copies)) names[pair.Value] = copies = [];
            copies.Add(_a.Resolve(source.Dictionary["Name"]));
        }

        foreach (KeyValuePair<int, string> unnamed in _unnamed)
        {
            if (!names.TryGetValue(unnamed.Key, out List<PdfObject?>? copies) || copies.TrueForAll(name => Deduplicator.SameName(copies[0], name)))
            {
                return unnamed.Value + ": removed although no differently named copies were merged";
            }
        }

        return null;
    }

    private static bool Inheritable(string key) => Array.IndexOf(InheritedAttributes.Keys, key) >= 0;

    /// <summary>
    /// True when the output name is the source name with a new subset tag, on a font, CIDFont or
    /// descriptor whose program the source analysis lets a subset replace (ISO 32000-1, 9.6.4).
    /// The tag is recorded so that two different programs are never shown to share one.
    /// </summary>
    private bool SubsetTagged(PdfDictionary a, PdfDictionary b, string key)
    {
        if (!_rules.AllowFontSubsetting || a[key] is not PdfName source || b[key] is not PdfName output) return false;
        if (source.Value == output.Value || FontSubsetter.HasTag(source.Value) || !FontSubsetter.HasTag(output.Value)) return false;
        if (output.Value.Length != source.Value.Length + 7 || !output.Value.EndsWith(source.Value, StringComparison.Ordinal)) return false;
        if (!_taggable.Value.Contains((a, key))) return false;
        string tag = output.Value[..6];
        if (!_newTags.TryGetValue(tag, out HashSet<int>? programs))
        {
            programs = [];
            _newTags[tag] = programs;
        }

        programs.Add(ProgramIn(_b, b, 0));
        return true;
    }

    /// <summary>The object number of the program behind a font, CIDFont or descriptor, or -1.</summary>
    private static int ProgramIn(PdfFile file, PdfDictionary d, int depth)
    {
        if (depth > 3) return -1;
        foreach (string key in new[] { "FontFile2", "FontFile3", "FontFile" })
        {
            if (d[key] is PdfReference r) return r.Number;
        }

        if (file.ResolveDictionary(d["FontDescriptor"]) is { } descriptor) return ProgramIn(file, descriptor, depth + 1);
        return file.Resolve(d["DescendantFonts"]) is PdfArray { Count: > 0 } kids && file.ResolveDictionary(kids[0]) is { } cid ? ProgramIn(file, cid, depth + 1) : -1;
    }

    /// <summary>
    /// The source program of a descriptor whose Type 1 /FontFile the output holds as /FontFile3
    /// CFF, when the source analysis allows that program to be converted; else null.
    /// </summary>
    private int? Type1AsCff(PdfDictionary a, PdfDictionary b) =>
        _rules.AllowFontConversion && a["FontFile"] is PdfReference source && a["FontFile3"] is null && b["FontFile"] is null &&
        b["FontFile3"] is PdfReference output && _b.GetObject(output.Number) is PdfStream cff && cff.Dictionary.GetName("Subtype") == "Type1C" &&
        AtLeastPdf12(_b) && _type1Programs.Value.Contains(source.Number)
            ? source.Number
            : null;

    /// <summary>FontFile3 /Type1C arrived with PDF 1.2; the catalog's /Version may raise the header's.</summary>
    private static bool AtLeastPdf12(PdfFile file)
    {
        static bool Ok(string? v) => decimal.TryParse(v, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out decimal d) && d >= 1.2m;
        return Ok(file.HeaderVersion) || Ok(file.ResolveDictionary(file.Trailer["Root"])?.GetName("Version"));
    }

    /// <summary>A new tag must not be one the source already uses, and must name one output program only.</summary>
    private string? CheckNewTags()
    {
        if (_newTags.Count == 0) return null;
        var existing = new HashSet<string>(StringComparer.Ordinal);
        foreach (int number in _sourceOrder)
        {
            if (_a.GetObject(number) is not PdfDictionary d) continue;
            foreach (string key in new[] { "BaseFont", "FontName" })
            {
                if (d.GetName(key) is { } name && FontSubsetter.HasTag(name)) existing.Add(name[..6]);
            }
        }

        foreach ((string tag, HashSet<int> programs) in _newTags)
        {
            if (existing.Contains(tag)) return $"subset tag {tag} is already used in the source";
            if (programs.Count != 1 || programs.Contains(-1)) return $"subset tag {tag} names more than one font program";
        }

        return null;
    }

    /// <summary>A page's value for an inheritable attribute: its own, or the nearest ancestor's.</summary>
    private static PdfObject Effective(PdfFile file, PdfDictionary page, string key)
    {
        PdfDictionary? d = page;
        var seen = new HashSet<PdfDictionary>();
        for (int depth = 0; d is not null && depth <= 64 && seen.Add(d); depth++)
        {
            if (d[key] is { } value && file.Resolve(value) is not PdfNull) return value;
            d = file.ResolveDictionary(d["Parent"]);
        }

        return PdfNull.Instance;
    }

    /// <summary>An entry of the source missing from the output, and where the walk met it.</summary>
    private sealed record PruneCheck(PathNode Node, Segment[] Steps, PdfDictionary Category, string Key, int Depth);

    /// <summary>
    /// The first entry missing from the output, in walk order, that the analysis does not prove
    /// unused, compared with nothing as the walk would have compared it there; null when all are.
    /// </summary>
    private string? FirstPrunedDifference()
    {
        foreach (PruneCheck check in _pruned)
        {
            if (Unused(check.Category, check.Key)) continue;
            _node = check.Node;
            _segments.Clear();
            _segments.AddRange(check.Steps);
            string? d = CompareAt(check.Key, check.Category[check.Key], PdfNull.Instance, check.Depth + 1);
            if (d is not null) return d;
        }

        _pruned.Clear();
        return null;
    }

    /// <summary>True when the source analysis proves no content can look <paramref name="key"/> up in <paramref name="category"/>.</summary>
    private bool Unused(PdfDictionary category, string key) =>
        _analysis.Value is { Complete: true } analysis &&
        analysis.PrunableCategories.TryGetValue(category, out HashSet<string>? used) &&
        ResourcePruner.MayRemove(used, key);

    private static List<FilterSpec>? SafeFilters(PdfFile file, PdfStream s)
    {
        try
        {
            List<FilterSpec> filters = StreamCodec.GetFilters(s.Dictionary, file.Resolve);
            for (int i = 0; i < filters.Count; i++)
            {
                PdfObject? p = file.Resolve(filters[i].Parms);
                if (p is PdfDictionary pd)
                {
                    var copy = new PdfDictionary(pd.Count);
                    for (int k = 0; k < pd.Count; k++)
                    {
                        (string key, PdfObject value) = pd.EntryAt(k);
                        copy.Set(key, value is PdfReference && file.Resolve(value) is PdfNumber num ? num : value);
                    }

                    p = copy;
                }

                filters[i] = filters[i] with { Parms = p };
            }

            return filters;
        }
        catch (StreamDecodeException)
        {
            return null;
        }
    }

    private string? CompareStreamData(StreamJob job)
    {
        (PdfStream a, PdfStream b, int numberA, List<FilterSpec>? fa, List<FilterSpec>? fb) = (job.A, job.B, job.NumberA, job.FiltersA, job.FiltersB);

        // Bytes carried over under the same filters decode alike, or fail alike: equal without
        // decoding either side. Images that may be resampled, bilevel images coded again and Type 1
        // programs held as CFF keep their own checks.
        if (job.Images is null && job.Bilevel is null && !job.Type1AsCff && a.EncodedLength == b.EncodedLength && SameFilterChain(fa, fb) && a.Data.Span.SequenceEqual(b.Data.Span)) return null;

        using DecodedStream? da = TryDecode(a, fa);
        using DecodedStream? db = TryDecode(b, fb);
        if (da is null || db is null)
        {
            // Undecodable data must have been carried over untouched, encoding and size included.
            if (job.Images is { } g && g.A != g.B) return job.Path + ": image size or coding changed on undecodable data";
            if (!a.Data.Span.SequenceEqual(b.Data.Span)) return job.Path + ": undecodable stream data changed";
            return SameFilterChain(fa, fb) ? null : job.Path + ": filter chain changed on undecodable stream";
        }

        if (job.Images is { } images)
        {
            // The dictionary walk let the size differ; only an image carried over whole, same
            // size, coding and data, or one the lossy proof accepts, may pass.
            bool unchanged = images.A == images.B && da.PendingPredictor == db.PendingPredictor
                && SameFilterChain(da.Remaining, db.Remaining) && da.Data.Span.SequenceEqual(db.Data.Span);
            if (unchanged) return null;

            // Each side must decode as its own dictionary says: samples, or one coded image.
            static bool Coded(DecodedStream d, ImageGeometry g) =>
                d.PendingPredictor is null && (g.Filter is { } codec ? d.Remaining is [{ } only] && only.Name == codec : d.Remaining.Count == 0);
            if (!Coded(da, images.A) || !Coded(db, images.B)) return job.Path + ": resampled image is not coded as its dictionary says";
            string? failure = _allowance.Proofs is { } proofs ? ProvenAtWrite(da, db, job, images.A, images.B, proofs)
                : LossyImages.Verify(da.Data.Span, images.A, job.Globals.A, db.Data.Span, images.B, job.Globals.B, _allowance.MinSsim, _decodeLimit, _a.Budget);
            return failure is null ? null : job.Path + ": " + failure;
        }

        if (job.Bilevel is { } bilevel) return CompareBilevel(da, db, bilevel, job);
        if (job.Type1AsCff)
        {
            if (da.PendingPredictor is not null || db.PendingPredictor is not null || da.Remaining.Count > 0 || db.Remaining.Count > 0) return job.Path + ": font program is not plain data";
            string? converted = Fonts.Type1.Type1ToCff.FindDifference(da.Data.ToArray(), db.Data.ToArray());
            return converted is null ? null : job.Path + ": Type 1 program as CFF: " + converted;
        }

        if (da.PendingPredictor != db.PendingPredictor) return job.Path + ": predictor differs";
        if (!SameFilterChain(da.Remaining, db.Remaining)) return job.Path + ": remaining filters differ";
        if (da.Data.Span.SequenceEqual(db.Data.Span)) return null;

        bool plain = da.PendingPredictor is null && da.Remaining.Count == 0;
        if (plain && numberA >= 0 && _rules.AllowContentCompaction && _analysis.Value is { } analysis && analysis.ContentStreams.Contains(numberA))
        {
            string? difference = ContentCompactor.FindDifference(da.Data, db.Data);
            return difference is null ? null : job.Path + ": content " + difference;
        }

        string? fontDifference = null;
        if (plain && numberA >= 0 && _rules.AllowFontSubsetting && _fontSubsets.Value.TryGetValue(numberA, out FontSubsetter.Candidate? subset))
        {
            fontDifference = subset.Cff
                ? FontSubsetter.FindCffDifference(da.Data.ToArray(), db.Data.ToArray(), subset.Glyphs)
                : TrueTypeGlyphs.FindSubsetDifference(da.Data.Span, db.Data.Span, subset.Glyphs);
            if (fontDifference is null) return null;
        }

        if (plain && numberA >= 0 && _rules.AllowFontMerging && _fontPrograms.Value.TryGetValue(numberA, out HashSet<int>? glyphs))
        {
            fontDifference = TrueTypeGlyphs.FindDifference(da.Data.Span, db.Data.Span, glyphs);
            if (fontDifference is null) return null;
        }

        if (fontDifference is not null) return job.Path + ": font program " + fontDifference;

        // Re-encoded JPEG data differs in bytes; equality is decided on its coefficients.
        if (da.PendingPredictor is null && da.Remaining is [{ Name: "DCTDecode" } dct])
        {
            bool requantize = numberA >= 0 && _allowance.MayRequantize(numberA);
            string? difference = JpegEquivalence.FindDifference(da.Data.Span, db.Data.Span, requantize, _decodeLimit);
            if (difference is null && requantize && _allowance.MinSsim is { } gate)
            {
                int? colorTransform = dct.Parms is PdfDictionary parms && parms["ColorTransform"] is PdfNumber { IsInteger: true } t && t.IntegerValue is 0 or 1
                    ? (int)t.IntegerValue
                    : null;
                if (_allowance.Proofs is { } proofs)
                {
                    if (!proofs.Contains(ImageProof.Requantized(da.Data.Span, colorTransform, db.Data.Span, gate))) difference = "requantized JPEG matches no check made when it was written";
                }
                else if (!LossyImages.RequantizationPasses(da.Data.Span, db.Data.Span, colorTransform, gate, _decodeLimit, _a.Budget))
                {
                    difference = "requantized JPEG is below the perceptual gate";
                }
            }

            return difference is null ? null : job.Path + ": " + difference;
        }

        return job.Path + ": decoded stream content differs";
    }

    /// <summary>
    /// Why a lossy change of the optimizer's own output is refused, or null: the change must be
    /// one an image may undergo (<see cref="LossyImages.Admissible"/>), and the check
    /// <see cref="LossyImages.Verify"/> would make must have passed when the image was written, on
    /// exactly these two images as this proof reads them. Nothing is decoded but the general
    /// filters, which the comparison has already undone.
    /// </summary>
    private string? ProvenAtWrite(DecodedStream da, DecodedStream db, StreamJob job, ImageGeometry a, ImageGeometry b, HashSet<string> proofs)
    {
        if (LossyImages.Admissible(a, b) is { } failure) return failure;
        string key = ImageProof.Resampled(a, ImageProof.Digest(da.Data.Span, a), job.Globals.A, b, ImageProof.Digest(db.Data.Span, b), job.Globals.B, _allowance.MinSsim);
        return proofs.Contains(key) ? null : "resampled image matches no check made when it was written";
    }

    /// <summary>
    /// A bilevel image whose output is CCITT or JBIG2 data: equal when both sides decode to the
    /// same pixels. A source that is not plain samples or flawless CCITT data must have been
    /// carried over as it was, and JBIG2 data counts only in the form every reader decodes alike.
    /// </summary>
    private string? CompareBilevel(DecodedStream da, DecodedStream db, BilevelJob bilevel, StreamJob job)
    {
        // Each side decodes as the walk read it: samples or CCITT data, nothing pending.
        if (da.PendingPredictor is not null || db.PendingPredictor is not null || da.Remaining.Count != (bilevel.Source is null ? 0 : 1) || db.Remaining.Count != 1)
        {
            return job.Path + ": bilevel image is not coded as its dictionary says";
        }

        if (bilevel.Output is not null && bilevel.Source == bilevel.Output && da.Data.Span.SequenceEqual(db.Data.Span)) return null;

        // Strict decoding: data a reader could take differently proves nothing.
        int width = bilevel.Width, height = bilevel.Height;
        byte[]? before = BilevelImages.Pixels(da.Data.Span, bilevel.Source, width, height, _decodeLimit);
        byte[]? after = bilevel.Output is null
            ? BilevelImages.Jbig2Pixels(db.Data.Span, width, height, _decodeLimit)
            : BilevelImages.Pixels(db.Data.Span, bilevel.Output, width, height, _decodeLimit);
        if (before is null) return job.Path + ": bilevel image changed but its source does not decode exactly";
        if (after is null) return job.Path + ": recoded bilevel image does not decode exactly";
        return BilevelImages.SamePixels(before, after, width, height) ? null : job.Path + ": bilevel image pixels differ";
    }

    private DecodedStream? TryDecode(PdfStream s, List<FilterSpec>? filters)
    {
        if (filters is null) return null;
        try
        {
            return StreamCodec.Decode(s.Data, filters, DecodeDepth.Full, _decodeLimit, static o => o, _a.Budget);
        }
        catch (StreamDecodeException)
        {
            return null;
        }
    }

    private static bool SameFilterChain(List<FilterSpec>? a, List<FilterSpec>? b)
    {
        if (a is null || b is null) return a is null && b is null;
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i].Name != b[i].Name) return false;
            if (!ShallowEqual(a[i].Parms, b[i].Parms)) return false;
        }

        return true;
    }

    // Referenced parameter objects were already compared by the graph walk; this check only
    // guards the decoded comparison against a filter chain that changed shape.
    private static bool ShallowEqual(PdfObject? a, PdfObject? b)
    {
        if (a is null or PdfNull) return b is null or PdfNull;
        if (b is null or PdfNull) return false;
        return (a, b) switch
        {
            (PdfNumber x, PdfNumber y) => x.SameValue(y),
            (PdfName x, PdfName y) => x.Value == y.Value,
            (PdfBoolean x, PdfBoolean y) => x.Value == y.Value,
            (PdfString x, PdfString y) => x.Value.AsSpan().SequenceEqual(y.Value),
            (PdfReference, PdfReference) => true,
            (PdfArray x, PdfArray y) => x.Count == y.Count && x.Items.Zip(y.Items, ShallowEqual).All(equal => equal),
            (PdfDictionary x, PdfDictionary y) => x.Count == y.Count && x.Keys.All(k => ShallowEqual(x[k], y[k])),
            _ => false,
        };
    }
}

/// <summary>What the verifier accepts beyond a different encoding of the same streams.</summary>
internal sealed record VerificationRules
{
    /// <summary>Keys allowed to exist only in the source, for opt-in stripping.</summary>
    public IReadOnlyCollection<string> IgnoredSourceKeys { get; init; } = [];

    /// <summary>
    /// Lossy image changes to accept, by source object number: requantization, proven exactly,
    /// and resampling or conversion to JPEG, proven by SSIM. Everything else about such an image
    /// must still match. With a gate, requantized images must also meet it. None by default.
    /// </summary>
    public ImageAllowance Images { get; init; } = ImageAllowance.None;

    /// <summary>Resource entries no content can name may be missing from the output.</summary>
    public bool AllowResourcePruning { get; init; }

    /// <summary>Content streams may be laid out differently if they read as the same tokens.</summary>
    public bool AllowContentCompaction { get; init; }

    /// <summary>TrueType programs of identity mapped composite fonts may change where no shown glyph is affected.</summary>
    public bool AllowFontMerging { get; init; }

    /// <summary>
    /// TrueType and CFF programs whose usage the source analysis lists in full may lose the glyphs
    /// no reader can draw, and their fonts' names may gain a subset tag.
    /// </summary>
    public bool AllowFontSubsetting { get; init; }

    /// <summary>Type 1 programs may become CFF programs that draw and hint every glyph the same way.</summary>
    public bool AllowFontConversion { get; init; }

    /// <summary>Inheritable page attributes may move from page tree nodes onto the pages that inherit them.</summary>
    public bool AllowInheritedAttributes { get; init; }

    /// <summary>Bilevel images stored as samples or CCITT data may be coded again as CCITT data with the same pixels.</summary>
    public bool AllowBilevelRecoding { get; init; }

    /// <summary>An XObject may lose its /Name, which readers ignore after PDF 1.0, when the deduplicator merged copies that named it differently.</summary>
    public bool AllowXObjectNameRemoval { get; init; }

    /// <summary>Every lossless structural change the optimizer makes, and no lossy image change.</summary>
    public static VerificationRules Lossless { get; } = new()
    {
        AllowResourcePruning = true,
        AllowContentCompaction = true,
        AllowFontMerging = true,
        AllowFontSubsetting = true,
        AllowFontConversion = true,
        AllowInheritedAttributes = true,
        AllowBilevelRecoding = true,
        AllowXObjectNameRemoval = true,
    };
}
