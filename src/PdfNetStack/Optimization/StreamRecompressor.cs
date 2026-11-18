using System.IO.Compression;
using PdfNetStack.Content;
using PdfNetStack.Filters;
using PdfNetStack.Imaging;
using PdfNetStack.Objects;
using PdfNetStack.Parsing;
using PdfNetStack.Writing;

namespace PdfNetStack.Optimization;

/// <summary>What the JPEG pass may do. Null quality keeps every image lossless.</summary>
/// <param name="Quality">Requantization target, or null.</param>
/// <param name="Progressive">Also try progressive coding.</param>
/// <param name="MinSsim">The perceptual gate for requantization, or null for none.</param>
internal readonly record struct JpegSettings(int? Quality, bool Progressive = false, double? MinSsim = null);

/// <summary>zlib at a level, optionally followed by the exhaustive encoder on data that is final.</summary>
internal readonly record struct Flate(CompressionLevel Level, bool Exhaustive, CancellationToken Cancellation = default)
{
    /// <param name="capacity">The output length a ranking pass measured, or -1.</param>
    public byte[] Encode(ReadOnlySpan<byte> data, long capacity = -1) => StreamCodec.Deflate(data, Level, Exhaustive, capacity, Cancellation);

    /// <summary>
    /// <see cref="Encode(ReadOnlySpan{byte}, long)"/>, or null when the result would be longer than
    /// <paramref name="maxLength"/>. zlib stops as soon as it passes the limit; the exhaustive
    /// encoder, which can come in a few percent under zlib, always runs to the end.
    /// </summary>
    /// <param name="capacity">The output length a ranking pass measured, or -1.</param>
    public byte[]? EncodeWithin(ReadOnlySpan<byte> data, long maxLength, long capacity = -1)
    {
        if (Exhaustive)
        {
            byte[] whole = Encode(data, capacity);
            return whole.Length <= maxLength ? whole : null;
        }

        return StreamCodec.DeflateWithin(data, Level, maxLength, capacity);
    }

    /// <summary>
    /// What <paramref name="write"/> writes, <paramref name="length"/> bytes, deflated as it is
    /// written; the exhaustive encoder needs it whole, so only then is it held.
    /// </summary>
    /// <param name="capacity">The output length a ranking pass measured, or -1.</param>
    public byte[] Encode(Action<Stream> write, long length, long capacity)
    {
        if (!Exhaustive) return StreamCodec.Deflate(write, length, Level, capacity);
        using var whole = new PooledWriteStream((int)Math.Min(Compat.MaxArrayLength, Math.Max(256, length)));
        write(whole);
        return StreamCodec.Deflate(whole.WrittenSpan, Level, Exhaustive, capacity, Cancellation);
    }
}

/// <summary>Streams whose encoding changed, and what the image passes did.</summary>
/// <param name="RequantizedObjects">Source object numbers of the JPEG images that were requantized.</param>
internal sealed record RecompressionCounts(int Streams, int JpegImages, HashSet<int> RequantizedObjects)
{
    public int JpegRequantized => RequantizedObjects.Count;

    /// <summary>Source object numbers of images that were downsampled or converted to JPEG.</summary>
    public HashSet<int> ResampledObjects { get; init; } = [];

    public int Downsampled { get; init; }

    public int ConvertedToJpeg { get; init; }

    public int Quantized { get; init; }

    /// <summary>Images kept as they were because every lossy candidate failed the perceptual gate.</summary>
    public int KeptByGate { get; init; }

    /// <summary>Content streams rewritten by <see cref="ContentCompactor"/>.</summary>
    public int Compacted { get; init; }

    /// <summary>Bilevel images re-encoded as CCITT Group 4 with the same pixels.</summary>
    public int Group4 { get; init; }

    /// <summary>Bilevel images re-encoded as JBIG2 with the same pixels.</summary>
    public int Jbig2 { get; init; }

    /// <summary>
    /// The keys of the lossy image checks that passed (<see cref="ImageProof"/>), when the scope
    /// asked for them: the proof of the output finds a changed image's check here.
    /// </summary>
    public HashSet<string> ImageProofs { get; init; } = [];

    /// <summary>
    /// For each stream that was decoded, a hash of what it holds: the bytes left after the
    /// decodable layers, the predictor still to undo and the filters still to apply, or the
    /// final encoding when the image passes changed the image. Streams with equal hashes decode
    /// to the same content whatever their encoding.
    /// </summary>
    public Dictionary<int, byte[]> ContentHashes { get; init; } = [];
}

/// <summary>Which streams the recompressor works on and what it may do with them.</summary>
/// <param name="Recompress">Re-encode streams in general.</param>
/// <param name="Compact">Content streams to compact; they are processed even when <paramref name="Recompress"/> is off.</param>
/// <param name="Skip">Streams another pass has already encoded.</param>
/// <param name="HashContent">Record <see cref="RecompressionCounts.ContentHashes"/>.</param>
internal sealed record RecompressionScope(bool Recompress, HashSet<int> Compact, HashSet<int> Skip, bool HashContent)
{
    /// <summary>Everything, as the optimizer did before the structural passes.</summary>
    public static RecompressionScope All { get; } = new(true, [], [], false);

    /// <summary>
    /// Leave unfiltered metadata streams unfiltered. PDF/A-1 forbids a filter on every metadata
    /// stream (ISO 19005-1, 6.7.2); later PDF/A parts and plain PDF allow one, and an XMP packet
    /// compresses like any other text.
    /// </summary>
    public bool KeepMetadataUnfiltered { get; init; }

    /// <summary>Record <see cref="RecompressionCounts.ImageProofs"/>, for a proof to come.</summary>
    public bool Prove { get; init; }
}

/// <summary>
/// Re-encodes streams. Text based encodings (ASCIIHex, ASCII85) are removed, LZW and RunLength
/// become Flate, Flate is recompressed at the configured level, and raw 8-bit or lower images get
/// PNG prediction when it helps. JPEG images are re-encoded at the coefficient level, losslessly
/// unless a quality is set. Bilevel images stored as samples or as CCITT Group 3 may become CCITT
/// Group 4 or JBIG2 with the same pixels. Content streams may also be compacted. A new encoding is
/// kept only when it is smaller. JPX and JBIG2 data, and CCITT data other than Group 3, is decoded
/// only by the lossy image pass.
/// </summary>
internal static class StreamRecompressor
{
    private const int FlateOverhead = 19; // "/Filter/FlateDecode"

    /// <param name="exhaustive">Also run the exhaustive Flate encoder on each stream's winning data.</param>
    /// <param name="group4">Try CCITT Group 4 on bilevel images.</param>
    /// <param name="jbig2">With <paramref name="group4"/>, also try JBIG2 on bilevel images.</param>
    /// <param name="images">The lossy image pass, or null to leave image samples alone.</param>
    public static RecompressionCounts Run(PdfFile file, ObjectGraph graph, RecompressionScope scope, CompressionLevel level, bool exhaustive, bool imagePredictors, bool group4, bool jbig2, JpegSettings? jpeg, ImageSettings? images, long decodeLimit, int parallelism, CancellationToken ct)
    {
        Work work = Prepare(file, graph, scope, level, exhaustive, imagePredictors, group4, jbig2, jpeg, images, decodeLimit, ct);

        // Largest first, handed out one at a time, so one big image never runs alone at the end.
        int[] schedule = Enumerable.Range(0, work.Count).OrderByDescending(i => work.Streams[i].EncodedLength).ToArray();
        var partitioner = System.Collections.Concurrent.Partitioner.Create(schedule, System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering);
        Parallel.ForEach(partitioner, new ParallelOptions { MaxDegreeOfParallelism = parallelism, CancellationToken = ct }, i =>
        {
            if (work.Execute(i, reportHash: true, ct) is { } result) work.Apply(work.Streams[i], result);
        });

        return work.Counts();
    }

    /// <summary>
    /// Plans the work for every stream in scope without doing it. Each stream can then be
    /// recompressed on its own and in any order, as the streaming optimizer does, a batch at a time.
    /// </summary>
    /// <param name="jbig2">With <paramref name="group4"/>, also try JBIG2 on bilevel images.</param>
    public static Work Prepare(PdfFile file, ObjectGraph graph, RecompressionScope scope, CompressionLevel level, bool exhaustive, bool imagePredictors, bool group4, bool jbig2, JpegSettings? jpeg, ImageSettings? images, long decodeLimit, CancellationToken ct)
    {
        var streams = new List<PdfStream>();
        var numbers = new List<int>();
        foreach (int number in graph.Order)
        {
            if (file.GetObject(number) is not PdfStream s || scope.Skip.Contains(number)) continue;
            if (!scope.Recompress && !scope.Compact.Contains(number)) continue;
            streams.Add(s);
            numbers.Add(number);
        }

        // Without recompression only content streams are touched, and only by compaction.
        if (!scope.Recompress)
        {
            jpeg = null;
            images = null;
            group4 = false;
        }

        // Pages of one document usually share their JBIG2Globals; each is decoded once.
        var globals = new Dictionary<int, byte[]?>();
        byte[]? Globals(PdfObject? reference)
        {
            if (reference is not PdfReference r) return LossyImages.ReadGlobals(file, reference, decodeLimit);
            if (!globals.TryGetValue(r.Number, out byte[]? data)) globals[r.Number] = data = LossyImages.ReadGlobals(file, r, decodeLimit);
            return data;
        }

        // Pre-resolve everything a worker may need so that workers never touch the parser.
        HashSet<int> masks = jpeg?.Quality is null && images is null ? [] : SoftMaskTargets(file, streams);
        Dictionary<int, PlacedSize> placed = images is not { Downsamples: true }
            ? []
            : ImagePlacement.Measure(file, graph, [.. numbers.Where((n, i) => streams[i].Dictionary.GetName("Subtype") == "Image")], decodeLimit, ct);
        var plans = new Plan?[streams.Count];
        for (int i = 0; i < streams.Count; i++)
        {
            bool mask = masks.Contains(numbers[i]);
            JpegSettings? settings = jpeg is { } j && mask ? j with { Quality = null } : jpeg;
            plans[i] = Prepare(file, streams[i], settings, mask ? null : images, placed.TryGetValue(numbers[i], out PlacedSize size) ? size : null, group4, jbig2, scope.KeepMetadataUnfiltered, decodeLimit, Globals)
                is { } plan ? plan with { Recompress = scope.Recompress, Compact = scope.Compact.Contains(numbers[i]) } : null;
        }

        return new Work(streams, numbers, plans, new Flate(level, exhaustive, ct), imagePredictors, decodeLimit, scope.HashContent) { Budget = file.Budget, Prove = scope.Prove };
    }

    /// <summary>
    /// The planned recompression of a set of streams, and the tally of what it did. Any stream
    /// can be done on its own and from any thread; the tally is safe to update concurrently.
    /// </summary>
    internal sealed class Work
    {
        // Below this a stream is admitted for this much, so small streams that claim too little
        // are not decoded again and again for a few bytes.
        private const long MinAdmitted = 64 << 10;

        private readonly Plan?[] _plans;
        private readonly Flate _flate;
        private readonly bool _imagePredictors;
        private readonly long _decodeLimit;
        private readonly bool _hashContent;
        private readonly Dictionary<int, int> _index;
        private readonly bool[] _requantized;
        private readonly byte[]?[] _hashes;
        private readonly LossyKind[] _lossyKinds;
        private readonly HashSet<string> _proofs = [];
        private int _changed, _jpegImages, _keptByGate, _compacted, _group4, _jbig2;

        // Recompressing a stream takes a few times its decoded size in memory, and the lossy pass
        // several times an image's samples; workers share a budget of twice the decode limit, so a
        // document of large images cannot multiply that by the number of threads. The process's
        // own budget bounds concurrent optimizations together (MemoryGate.ProcessBudget). What a
        // stream decodes to is only known by decoding it, so a stream is admitted for what its
        // dictionary leads to expect and decoded no further than that (see Admitted). Its bytes
        // as the file holds them are read whole first, whatever they decode to, so they are
        // admitted on top.
        private readonly MemoryGate _gate;

        internal Work(List<PdfStream> streams, List<int> numbers, Plan?[] plans, Flate flate, bool imagePredictors, long decodeLimit, bool hashContent)
        {
            Streams = streams;
            Numbers = numbers;
            _plans = plans;
            _flate = flate;
            _imagePredictors = imagePredictors;
            _decodeLimit = decodeLimit;
            _hashContent = hashContent;
            _index = new Dictionary<int, int>(numbers.Count);
            for (int i = 0; i < numbers.Count; i++) _index[numbers[i]] = i;
            _requantized = new bool[streams.Count];
            _hashes = new byte[]?[streams.Count];
            _lossyKinds = new LossyKind[streams.Count];
            _gate = new MemoryGate(2 * decodeLimit);
        }

        public int Count => Streams.Count;

        /// <summary>The memory the workers on this work's streams share.</summary>
        internal MemoryGate Gate => _gate;

        /// <summary>The budget every decode is charged to: the source file's.</summary>
        public ResourceBudget? Budget { get; init; }

        /// <summary>Record the key of every lossy image check that passes.</summary>
        public bool Prove { get; init; }

        /// <summary>The streams in scope, as the file holds them.</summary>
        public List<PdfStream> Streams { get; }

        /// <summary>The object number of each stream.</summary>
        public List<int> Numbers { get; }

        /// <summary>The index of the stream with object number <paramref name="number"/>, or -1.</summary>
        public int IndexOf(int number) => _index.TryGetValue(number, out int i) ? i : -1;

        /// <summary>True when stream <paramref name="i"/> has work planned.</summary>
        public bool IsPlanned(int i) => _plans[i] is not null;

        /// <summary>
        /// Recompresses stream <paramref name="i"/> and tallies what the passes did. Returns the
        /// new encoding, or null when the stream stays as it is. Nothing is applied.
        /// </summary>
        /// <param name="reportHash">Record the stream's content hash, when the scope asks for hashes.</param>
        internal Result? Execute(int i, bool reportHash, CancellationToken ct)
        {
            Plan? plan = _plans[i];
            if (plan is null) return null;
            Result? result;
            bool rejected;
            for (long admitted = Admitted(plan); ; admitted = Larger(admitted))
            {
                // Its bytes, then its decoded data and two working copies, or what the lossy pass holds for an image.
                long work = plan.Image is { } image ? Math.Max(LossyImages.Footprint(image), 3 * admitted) : 3 * admitted;
                MemoryGate.Share weight = _gate.Enter(Streams[i].EncodedLength + work, ct);
                try
                {
                    result = Recompress(Streams[i], plan, _flate, _imagePredictors, admitted, _decodeLimit, Budget,
                        reportHash && _hashContent ? hash => _hashes[i] = hash : null, Prove ? Proved : null, out rejected);
                    break;
                }
                catch (StreamDecodeException e) when (e.IsLimit && admitted < _decodeLimit)
                {
                    // It decodes to more than it was admitted for: it waits for room for more.
                }
                finally
                {
                    _gate.Exit(weight);
                }
            }

            if (rejected) Interlocked.Increment(ref _keptByGate);
            if (result is null) return null;
            if (result.Jpeg) Interlocked.Increment(ref _jpegImages);
            if (result.Compacted) Interlocked.Increment(ref _compacted);
            if (result.Group4) Interlocked.Increment(ref _group4);
            if (result.Jbig2) Interlocked.Increment(ref _jbig2);
            _requantized[i] = result.Requantized;
            _lossyKinds[i] = result.Lossy;
            return result;
        }

        private void Proved(string key)
        {
            lock (_proofs) _proofs.Add(key);
        }

        /// <summary>Gives <paramref name="target"/> a new encoding: its data, filters and, for a resampled image, its size.</summary>
        internal void Apply(PdfStream target, Result result)
        {
            PdfDictionary d = target.Dictionary;
            target.Data = result.Data;
            d.Remove("DL");
            if ((result.Lossy & LossyKind.Downsampled) != 0)
            {
                d.Set("Width", PdfNumber.FromInteger(result.Width));
                d.Set("Height", PdfNumber.FromInteger(result.Height));
            }

            // A JPEG 2000 image may leave its depth to the data; samples and JPEG must state it.
            if (result.SetsBits) d.Set("BitsPerComponent", PdfNumber.FromInteger(8));

            if (result.ColorSpace is not null)
            {
                d.Set("ColorSpace", result.ColorSpace);
                d.Set("BitsPerComponent", PdfNumber.FromInteger(result.PaletteBits));
            }

            if (result.Filter is null)
            {
                d.Remove("Filter");
                d.Remove("DecodeParms");
            }
            else
            {
                d.Set("Filter", result.Filter);
                if (result.DecodeParms is null) d.Remove("DecodeParms");
                else d.Set("DecodeParms", result.DecodeParms);
            }

            Interlocked.Increment(ref _changed);
        }

        /// <summary>
        /// Stream <paramref name="i"/> with its new encoding, as a new stream with a copy of the
        /// dictionary, or null when it stays as it is. The stream the file holds is not changed,
        /// so its data stays where it is, in the file.
        /// </summary>
        public PdfStream? Rewritten(int i, CancellationToken ct)
        {
            if (Execute(i, reportHash: false, ct) is not { } result) return null;
            PdfDictionary source = Streams[i].Dictionary;
            var copy = new PdfDictionary(source.Count);
            for (int k = 0; k < source.Count; k++)
            {
                (string key, PdfObject value) = source.EntryAt(k);
                copy.Set(key, value);
            }

            var rewritten = new PdfStream(copy, ReadOnlyMemory<byte>.Empty);
            Apply(rewritten, result);
            return rewritten;
        }

        /// <summary>
        /// A key for stream <paramref name="i"/> such that two streams with equal keys and equal
        /// dictionaries, encoding entries aside, recompress to the same content: a hash of what the
        /// stream decodes to through its general filters, the predictor and filters still to
        /// apply, and what the plan may do to it. Costs one decode and no encoding, so the
        /// streaming optimizer can find duplicates before it writes anything. Null when the stream
        /// has no plan or its data does not decode; such a stream is compared by its bytes.
        /// </summary>
        public byte[]? ContentKey(int i, CancellationToken ct)
        {
            if (_plans[i] is not { } plan) return null;
            for (long admitted = Admitted(plan); ; admitted = Larger(admitted))
            {
                // Only its bytes and the decoded data are held, less than the whole recompression takes.
                MemoryGate.Share weight = _gate.Enter(Streams[i].EncodedLength + admitted, ct);
                try
                {
                    DecodedStream decoded;
                    try
                    {
                        decoded = StreamCodec.Decode(Streams[i].Data, plan.Filters, DecodeDepth.CompressionOnly, admitted, static o => o, Budget);
                    }
                    catch (StreamDecodeException e) when (e.IsLimit && admitted < _decodeLimit)
                    {
                        continue;
                    }
                    catch (StreamDecodeException)
                    {
                        return null;
                    }

                    using (decoded)
                    {
                        byte[] content = ContentHash(decoded.Data.Span, decoded.PendingPredictor, decoded.Remaining);

                        // Whether the stream may be compacted, requantized or resampled, and to what size.
                        string what = FormattableString.Invariant($"{plan.Compact}|{plan.Recompress}|{plan.Jpeg?.Quality}|{plan.Image?.Target}|{plan.Image?.MayConvert}|{plan.Image?.PaletteBase is not null}");
                        return Compat.Sha256([.. content, .. System.Text.Encoding.ASCII.GetBytes(what)]);
                    }
                }
                finally
                {
                    _gate.Exit(weight);
                }
            }
        }

        /// <summary>
        /// The decoded bytes a stream is first admitted for: what its dictionary leads to expect,
        /// at least <see cref="MinAdmitted"/>. /DL, an image's size and a compression ratio are
        /// claims, so the stream is decoded no further than that; one that decodes to more is
        /// admitted again for four times as much (<see cref="Larger"/>), up to the decode limit.
        /// A stream whose claim holds decodes once; one that lies pays a decode per step and
        /// waits for the memory it really takes.
        /// </summary>
        private long Admitted(Plan plan) => Math.Min(_decodeLimit, Math.Max(MinAdmitted, plan.ExpectedDecoded));

        private long Larger(long admitted) => Math.Min(_decodeLimit, 4 * admitted);

        /// <summary>
        /// The tally so far. Given the representative of each object the deduplicator merged,
        /// a merged object counts as requantized or resampled when its representative was, which
        /// is what the output holds for it.
        /// </summary>
        public RecompressionCounts Counts(IReadOnlyDictionary<int, int>? representative = null)
        {
            var requantizedObjects = new HashSet<int>();
            var resampledObjects = new HashSet<int>();
            var contentHashes = new Dictionary<int, byte[]>();
            for (int i = 0; i < Count; i++)
            {
                if (_requantized[i]) requantizedObjects.Add(Numbers[i]);
                if (_lossyKinds[i] != LossyKind.None) resampledObjects.Add(Numbers[i]);
                if (_hashes[i] is { } hash) contentHashes[Numbers[i]] = hash;
            }

            if (representative is not null)
            {
                foreach (KeyValuePair<int, int> pair in representative)
                {
                    if (pair.Value == pair.Key) continue;
                    if (requantizedObjects.Contains(pair.Value)) requantizedObjects.Add(pair.Key);
                    if (resampledObjects.Contains(pair.Value)) resampledObjects.Add(pair.Key);
                }
            }

            return new RecompressionCounts(_changed, _jpegImages, requantizedObjects)
            {
                ResampledObjects = resampledObjects,
                Downsampled = _lossyKinds.Count(k => (k & LossyKind.Downsampled) != 0),
                ConvertedToJpeg = _lossyKinds.Count(k => (k & LossyKind.ConvertedToJpeg) != 0),
                Quantized = _lossyKinds.Count(k => (k & LossyKind.Quantized) != 0),
                KeptByGate = _keptByGate,
                Compacted = _compacted,
                Group4 = _group4,
                Jbig2 = _jbig2,
                ContentHashes = contentHashes,
                ImageProofs = Proofs(),
            };
        }

        private HashSet<string> Proofs()
        {
            lock (_proofs) return [.. _proofs];
        }
    }

    /// <summary>
    /// A budget of bytes shared by the workers of one run, inside a budget shared by every run in
    /// the process. A worker waits until its share fits beside the others in both; a share larger
    /// than a whole budget is cut to it, so it runs, alone. Each budget is charged with the whole
    /// request, cut to that budget only: a request cut to its run's budget still holds all its
    /// bytes in the process's. Both are taken and given back under one lock, so a worker never
    /// holds one while it waits for the other.
    /// </summary>
    internal sealed class MemoryGate
    {
        private static readonly object Lock = new();
        private static readonly Pool ProcessPool = new(AvailableHalf());
        private readonly long _budget;
        private readonly Pool _process;
        private long _inUse;

        public MemoryGate(long budget)
            : this(budget, ProcessPool)
        {
        }

        /// <param name="process">The budget shared with other runs, the process's own unless a test gives one.</param>
        internal MemoryGate(long budget, Pool process)
        {
            _budget = budget;
            _process = process;
        }

        /// <summary>
        /// Working memory all concurrent optimizations may hold at once: half of what the runtime
        /// reports available, a container's limit included, as for the default worker count.
        /// Without that figure (.NET Standard 2.0) only each run's own budget applies.
        /// </summary>
        internal static long ProcessBudget => ProcessPool.Budget;

        /// <returns>The share taken from each budget, to give back to <see cref="Exit"/>.</returns>
        public Share Enter(long bytes, CancellationToken ct)
        {
            long requested = Math.Max(0, bytes);
            if (requested == 0) return default;
            long share = Math.Min(requested, _budget);
            long processShare = Math.Min(requested, _process.Budget);
            lock (Lock)
            {
                while ((_inUse > 0 && _inUse + share > _budget) || (_process.InUse > 0 && _process.InUse + processShare > _process.Budget))
                {
                    ct.ThrowIfCancellationRequested();
                    Monitor.Wait(Lock, 100);
                }

                _inUse += share;
                _process.InUse += processShare;
            }

            return new Share(share, processShare);
        }

        public void Exit(Share share)
        {
            if (share.Run == 0 && share.Process == 0) return;
            lock (Lock)
            {
                _inUse -= share.Run;
                _process.InUse -= share.Process;
                Monitor.PulseAll(Lock);
            }
        }

        private static long AvailableHalf()
        {
#if NET8_0_OR_GREATER
            long available = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            return available > 0 ? available / 2 : long.MaxValue;
#else
            return long.MaxValue;
#endif
        }

        /// <summary>What a worker took from its run's budget and from the process's.</summary>
        internal readonly record struct Share(long Run, long Process);

        /// <summary>A budget shared by several runs; its use changes only under the gate's lock.</summary>
        internal sealed class Pool(long budget)
        {
            public long Budget { get; } = budget;

            public long InUse { get; set; }
        }
    }

    /// <param name="Jpeg">Set for a JPEG image the JPEG pass may re-encode.</param>
    /// <param name="Image">Set for an image the lossy image pass may change, with <paramref name="Images"/>.</param>
    /// <param name="Recompress">Re-encoding is allowed; without it only a compacted content stream may replace the data.</param>
    /// <param name="Compact">The stream is a content stream to compact.</param>
    internal sealed record Plan(List<FilterSpec> Filters, int OriginalOverhead, PredictorParams? ImageLayout, JpegPlan? Jpeg, ImagePlan? Image, ImageSettings? Images, bool Recompress = true, bool Compact = false)
    {
        /// <summary>Set for a bilevel image that may become Group 4.</summary>
        public BilevelPlan? Bilevel { get; init; }

        /// <summary>
        /// Bytes the stream should decode to, from its dictionary (see <see cref="DecodedSize"/>).
        /// A claim, not a bound: work on it holds the stream's bytes and about three times that,
        /// its decoded data and two working copies.
        /// </summary>
        public long ExpectedDecoded { get; init; }
    }

    /// <summary>A bilevel image the Group 4 pass may re-encode.</summary>
    /// <param name="Ccitt">The parameters of Group 3 data, or null for samples.</param>
    /// <param name="Jbig2">JBIG2 may be tried as well.</param>
    internal sealed record BilevelPlan(int Width, int Height, CcittParameters? Ccitt, bool Jbig2);

    /// <param name="Quality">Requantization target, or null to stay lossless.</param>
    /// <param name="ColorTransform">The DCTDecode /ColorTransform parameter, when present.</param>
    /// <param name="Components">Components the image's color space has; the JPEG must match.</param>
    /// <param name="Progressive">Also try progressive coding.</param>
    /// <param name="MinSsim">The perceptual gate for requantization, or null.</param>
    internal sealed record JpegPlan(int? Quality, int? ColorTransform, int Components, bool Progressive, double? MinSsim);

    internal sealed record Result(ReadOnlyMemory<byte> Data, PdfObject? Filter, PdfObject? DecodeParms, bool Jpeg = false, bool Requantized = false, bool Compacted = false)
    {
        public LossyKind Lossy { get; init; }

        public int Width { get; init; }

        public int Height { get; init; }

        /// <summary>The image is now CCITT Group 4 with the same pixels.</summary>
        public bool Group4 { get; init; }

        /// <summary>The image is now JBIG2 with the same pixels.</summary>
        public bool Jbig2 { get; init; }

        /// <summary>The image needs /BitsPerComponent 8, which its dictionary leaves out.</summary>
        public bool SetsBits { get; init; }

        /// <summary>The Indexed color space of a quantized image, or null.</summary>
        public PdfObject? ColorSpace { get; init; }

        /// <summary>Bits per index of a quantized image.</summary>
        public int PaletteBits { get; init; }
    }

    /// <summary>
    /// Images that serve as another image's soft mask or explicit mask. Their samples are opacity,
    /// where requantization artifacts show as halos, so they only ever get the lossless pass.
    /// </summary>
    private static HashSet<int> SoftMaskTargets(PdfFile file, List<PdfStream> streams)
    {
        var targets = new HashSet<int>();
        foreach (PdfStream s in streams)
        {
            if (s.Dictionary.GetName("Subtype") != "Image") continue;
            if (s.Dictionary["SMask"] is PdfReference soft) targets.Add(soft.Number);
            if (s.Dictionary["Mask"] is PdfReference hard) targets.Add(hard.Number);
        }

        return targets;
    }

    /// <param name="keepMetadataUnfiltered">See <see cref="RecompressionScope.KeepMetadataUnfiltered"/>.</param>
    private static Plan? Prepare(PdfFile file, PdfStream stream, JpegSettings? jpeg, ImageSettings? images, PlacedSize? placed, bool group4, bool jbig2, bool keepMetadataUnfiltered, long decodeLimit, Func<PdfObject?, byte[]?> globals)
    {
        PdfDictionary d = stream.Dictionary;

        // External file data lives outside the PDF.
        if (d["F"] is not null) return null;

        List<FilterSpec> filters;
        try
        {
            filters = StreamCodec.GetFilters(d, file.Resolve);
        }
        catch (StreamDecodeException)
        {
            return null;
        }

        // What the encoding entries take now: a new encoding must pay for its own.
        var probe = new ByteSink(64);
        var serializer = new PdfSerializer(r => r.Number);
        if (d["Filter"] is { } fo)
        {
            PdfSerializer.WriteName(probe, "Filter");
            serializer.Write(probe, fo);
        }

        if (d["DecodeParms"] is { } dp)
        {
            PdfSerializer.WriteName(probe, "DecodeParms");
            serializer.Write(probe, dp);
        }

        JpegPlan? jpegPlan = jpeg is { } settings ? JpegPlanFor(file, d, filters, settings) : null;
        ImagePlan? imagePlan = images is null ? null : LossyImages.PlanFor(file, d, filters, images, jpegPlan is not null, placed, stream.EncodedLength + probe.Length, globals);
        BilevelPlan? bilevel = group4 ? BilevelPlanFor(file, d, filters, jbig2) : null;
        if (filters.Count > 0 && !StreamCodec.IsDecodable(filters[0].Name) && jpegPlan is null && imagePlan is null && bilevel?.Ccitt is null) return null;
        if (filters.Exists(f => f.Name == "Crypt")) return null;

        // Resolve predictor parameters now; workers must not call back into the parser.
        var resolved = new List<FilterSpec>(filters.Count);
        foreach (FilterSpec f in filters)
        {
            PdfObject? p = file.Resolve(f.Parms);
            if (p is PdfDictionary pd) p = ResolveShallow(file, pd);
            if (f.Name is "FlateDecode" or "LZWDecode" && !HasRebuildableParms(p as PdfDictionary)) return null;
            resolved.Add(f with { Parms = p });
        }

        if (keepMetadataUnfiltered && filters.Count == 0 && d.GetName("Type") == "Metadata") return null;

        PredictorParams? layout = ImageLayout(file, d);
        return new Plan(resolved, probe.Length, layout, jpegPlan, imagePlan, images)
        {
            Bilevel = bilevel,
            ExpectedDecoded = DecodedSize(file, d, layout, resolved, stream.EncodedLength, decodeLimit),
        };
    }

    /// <summary>
    /// A plan for a bilevel image (<see cref="BilevelImages.Size"/>) stored as samples under
    /// general filters, or as Group 3 data with parameters every reader takes alike. Null otherwise.
    /// </summary>
    private static BilevelPlan? BilevelPlanFor(PdfFile file, PdfDictionary d, List<FilterSpec> filters, bool jbig2)
    {
        if (BilevelImages.Size(file, d) is not { } size) return null;
        bool coded = filters.Count > 0 && !StreamCodec.IsDecodable(filters[^1].Name);
        for (int i = 0; i < filters.Count - (coded ? 1 : 0); i++)
        {
            if (!StreamCodec.IsDecodable(filters[i].Name)) return null;
        }

        if (!coded) return new BilevelPlan(size.Width, size.Height, null, jbig2);
        if (filters[^1].Name != "CCITTFaxDecode") return null;
        return BilevelImages.Parameters(filters[^1].Parms, size.Width, size.Height, file.Resolve) is { K: >= 0 } ccitt
            ? new BilevelPlan(size.Width, size.Height, ccitt, jbig2)
            : null;
    }

    /// <summary>
    /// A plan for an image whose last filter is DCTDecode under nothing but decodable layers, with
    /// 8 bits per component and a color space whose component count is known. Null otherwise.
    /// </summary>
    private static JpegPlan? JpegPlanFor(PdfFile file, PdfDictionary d, List<FilterSpec> filters, JpegSettings settings)
    {
        if (filters.Count == 0 || filters[^1].Name != "DCTDecode") return null;
        for (int i = 0; i < filters.Count - 1; i++)
        {
            if (!StreamCodec.IsDecodable(filters[i].Name)) return null;
        }

        if (d.GetName("Subtype") != "Image") return null;
        if (file.Resolve(d["ImageMask"]) is PdfBoolean { Value: true }) return null;
        if (IntOf(file, d["BitsPerComponent"]) != 8) return null;

        // DCT data under a palette is invalid PDF; its samples are indices, so leave it alone.
        PdfObject? colorSpace = file.Resolve(d["ColorSpace"]);
        PdfObject? family = colorSpace is PdfArray { Count: > 0 } array ? file.Resolve(array[0]) : colorSpace;
        if (family is PdfName { Value: "Indexed" or "I" }) return null;
        int components = ColorComponents(file, colorSpace, 0);
        if (components is < 1 or > 4) return null;

        int? colorTransform = file.Resolve(filters[^1].Parms) is PdfDictionary parms &&
            file.Resolve(parms["ColorTransform"]) is PdfNumber { IsInteger: true } ct && ct.IntegerValue is 0 or 1
                ? (int)ct.IntegerValue
                : null;
        // A color key mask matches exact sample values, which requantization would move.
        int? quality = LossyImages.HasColorKey(file, d) ? null : settings.Quality;
        return new JpegPlan(quality, colorTransform, components, settings.Progressive, settings.MinSsim);
    }

    /// <summary>
    /// The recompressor rebuilds Flate and LZW parameters from their parsed values. That is only
    /// faithful when every key is a known predictor key holding a valid integer; anything else
    /// (a real, a reference, an unknown key, an invalid predictor) leaves the stream untouched.
    /// </summary>
    private static bool HasRebuildableParms(PdfDictionary? parms)
    {
        if (parms is null) return true;
        for (int i = 0; i < parms.Count; i++)
        {
            (string key, PdfObject value) = parms.EntryAt(i);
            if (value is PdfNull) continue;
            if (key is not ("Predictor" or "Colors" or "BitsPerComponent" or "Columns" or "EarlyChange")) return false;
            if (value is not PdfNumber { IsInteger: true } n || n.IntegerValue is < 0 or > int.MaxValue) return false;
        }

        PredictorParams p = StreamCodec.ReadPredictor(parms, static o => o);
        return p.Predictor <= 1 || p.IsValid;
    }

    private static PdfDictionary ResolveShallow(PdfFile file, PdfDictionary d)
    {
        var copy = new PdfDictionary(d.Count);
        for (int i = 0; i < d.Count; i++)
        {
            (string k, PdfObject v) = d.EntryAt(i);
            copy.Set(k, v is PdfReference && file.Resolve(v) is PdfNumber n ? n : v);
        }

        return copy;
    }

    /// <summary>
    /// What a stream decodes to, as far as its dictionary tells before decoding: an image's
    /// samples with a PNG predictor's byte per row, or the length /DL states; otherwise four times
    /// its encoded length, about what Flate achieves on content and fonts. A stream with no filter
    /// to decode is its own bytes, so it never counts as less than those. Never more than the
    /// decode limit. A file can state anything here, so this is an estimate, never trusted as a bound.
    /// </summary>
    private static long DecodedSize(PdfFile file, PdfDictionary d, PredictorParams? layout, List<FilterSpec> filters, int encodedLength, long decodeLimit)
    {
        long size = layout is { RowBytes: > 0 } rows && IntOf(file, d["Height"]) is > 0 and var height
            ? (long)(rows.RowBytes + 1) * height
            : IntOf(file, d["DL"]) is > 0 and var stated ? stated : 4L * encodedLength;
        if (filters.Count == 0 || !StreamCodec.IsDecodable(filters[0].Name)) size = Math.Max(size, encodedLength);
        return Math.Min(size, decodeLimit);
    }

    /// <summary>
    /// What <paramref name="stream"/> is expected to decode to, by the same estimate as the rewrite's
    /// own work, so the proof can hold its decoding to the same memory budgets.
    /// </summary>
    internal static long ExpectedDecodedSize(PdfFile file, PdfStream stream, long decodeLimit)
    {
        List<FilterSpec> filters;
        try
        {
            filters = StreamCodec.GetFilters(stream.Dictionary, file.Resolve);
        }
        catch (StreamDecodeException)
        {
            // The comparison reports a chain it cannot read; until then it counts as its own bytes.
            filters = [];
        }

        return DecodedSize(file, stream.Dictionary, ImageLayout(file, stream.Dictionary), filters, stream.EncodedLength, decodeLimit);
    }

    /// <summary>Row layout of a raw image, used to try PNG prediction. Null when not applicable.</summary>
    private static PredictorParams? ImageLayout(PdfFile file, PdfDictionary d)
    {
        if (d.GetName("Subtype") != "Image") return null;
        int width = IntOf(file, d["Width"]);
        int height = IntOf(file, d["Height"]);
        if (width <= 0 || height <= 0) return null;

        bool mask = file.Resolve(d["ImageMask"]) is PdfBoolean { Value: true };
        int bpc = mask ? 1 : IntOf(file, d["BitsPerComponent"]);
        if (bpc is not (1 or 2 or 4 or 8)) return null;
        int colors = mask ? 1 : ColorComponents(file, d["ColorSpace"], 0);
        if (colors is < 1 or > 4) return null;
        return new PredictorParams(15, colors, bpc, width) with { };
    }

    private static int ColorComponents(PdfFile file, PdfObject? cs, int depth)
    {
        if (depth > 8) return 0;
        PdfObject? resolved = file.Resolve(cs);
        switch (resolved)
        {
            case PdfName n:
                return n.Value switch
                {
                    "DeviceGray" or "G" or "CalGray" => 1,
                    "DeviceRGB" or "RGB" or "CalRGB" or "Lab" => 3,
                    "DeviceCMYK" or "CMYK" => 4,
                    "Indexed" or "I" => 1,
                    _ => 0,
                };
            case PdfArray a when a.Count > 0 && file.Resolve(a[0]) is PdfName family:
                switch (family.Value)
                {
                    case "Indexed" or "I" or "Separation":
                        return 1;
                    case "CalGray":
                        return 1;
                    case "CalRGB" or "Lab":
                        return 3;
                    case "ICCBased" when a.Count > 1 && file.Resolve(a[1]) is PdfStream icc:
                        return IntOf(file, icc.Dictionary["N"]);
                    case "DeviceN" when a.Count > 1 && file.Resolve(a[1]) is PdfArray names:
                        return names.Count;
                    default:
                        return ColorComponents(file, family, depth + 1);
                }

            default:
                return 0;
        }
    }

    private static int IntOf(PdfFile file, PdfObject? o) =>
        file.Resolve(o) is PdfNumber { IsInteger: true } n && n.IntegerValue is > 0 and < int.MaxValue ? (int)n.IntegerValue : 0;

    /// <param name="admitted">The decoded bytes the stream was admitted for; past them it is not decoded.</param>
    /// <param name="prove">Takes the key of each lossy image check that passes (<see cref="ImageProof"/>), or null.</param>
    /// <exception cref="StreamDecodeException">
    /// With <see cref="StreamDecodeException.IsLimit"/>: the stream decodes past <paramref name="admitted"/>,
    /// or is a JPEG whose frame holds more samples than that, and <paramref name="admitted"/> is less than <paramref name="decodeLimit"/>.
    /// </exception>
    private static Result? Recompress(PdfStream stream, Plan plan, Flate level, bool imagePredictors, long admitted, long decodeLimit, ResourceBudget? budget, Action<byte[]>? reportHash, Action<string>? prove, out bool rejected)
    {
        rejected = false;

        // Read once: data still in the file is read again on every access.
        ReadOnlyMemory<byte> data = stream.Data;
        int originalCost = data.Length + plan.OriginalOverhead;
        DecodedStream decoded;
        try
        {
            decoded = StreamCodec.Decode(data, plan.Filters, DecodeDepth.CompressionOnly, admitted, static o => o, budget);
        }
        catch (StreamDecodeException e) when (!e.IsLimit || admitted >= decodeLimit)
        {
            return null;
        }

        using (decoded)
        {
            byte[]? compacted = plan.Compact && decoded.Remaining.Count == 0 && decoded.PendingPredictor is null
                ? ContentCompactor.Compact(decoded.Data)
                : null;
            bool gateRejected = false;
            Result? result = compacted is not null
                ? ChooseCompacted(compacted, originalCost, level)
                : plan.Recompress ? Reencode(out gateRejected) : null;
            rejected = gateRejected;

            // Streams merge only when their final content is the same: compacted content is hashed
            // as compacted, a re-encoded or resampled image as its new encoding.
            if (reportHash is not null)
            {
                reportHash(result is { Jpeg: true } || result?.Lossy is not (null or LossyKind.None)
                    ? FinalHash(result!)
                    : ContentHash(compacted is not null && result is not null ? compacted : decoded.Data.Span, decoded.PendingPredictor, decoded.Remaining));
            }

            return result;
        }

        Result? Reencode(out bool gate)
        {
            Result? best = Choose(decoded, plan, originalCost, level, imagePredictors, admitted, decodeLimit, budget, prove, out gate);
            if (plan.Image is null || plan.Images is null) return best;

            // Lossy candidates must beat the best lossless (or requantized) encoding by a clear margin.
            int bestCost = best is null ? originalCost : best.Data.Length + Overhead(best.Filter, best.DecodeParms);
            Result? lossy = ChooseLossy(decoded, plan.Image, plan.Images, bestCost, level, imagePredictors, decodeLimit, budget, prove, out bool lossyRejected);
            gate |= lossyRejected && lossy is null;
            return lossy ?? best;
        }
    }

    private static byte[] ContentHash(ReadOnlySpan<byte> content, PredictorParams? predictor, List<FilterSpec> remaining)
    {
        var header = new ByteSink(64);
        var serializer = new PdfSerializer(r => r.Number) { KeepGenerations = true };
        if (predictor is { } p) serializer.Write(header, StreamCodec.PredictorDictionary(p));
        header.Write((byte)'|');
        foreach (FilterSpec f in remaining)
        {
            PdfSerializer.WriteName(header, f.Name);
            if (f.Parms is not null) serializer.Write(header, f.Parms);
        }

        header.Write((byte)'|');
        header.Write(Compat.Sha256(content));
        return Compat.Sha256(header.WrittenSpan);
    }

    /// <summary>A hash of a result's encoded data and the filters it is written with.</summary>
    private static byte[] FinalHash(Result result)
    {
        var header = new ByteSink(64);
        var serializer = new PdfSerializer(r => r.Number) { KeepGenerations = true };
        header.Write((byte)'F');
        if (result.Filter is not null) serializer.Write(header, result.Filter);
        header.Write((byte)'|');
        if (result.DecodeParms is not null) serializer.Write(header, result.DecodeParms);
        header.Write((byte)'|');
        header.Write(Compat.Sha256(result.Data.Span));
        return Compat.Sha256(header.WrittenSpan);
    }

    /// <summary>A compacted content stream, Flate encoded or plain, whichever beats the original.</summary>
    private static Result? ChooseCompacted(byte[] compacted, int originalCost, Flate flate)
    {
        byte[] deflated = flate.Encode(compacted);
        if (deflated.Length + FlateOverhead < Math.Min(originalCost, compacted.Length))
        {
            return new Result(deflated, new PdfName("FlateDecode"), null, Compacted: true);
        }

        return compacted.Length < originalCost ? new Result(compacted, null, null, Compacted: true) : null;
    }

    /// <param name="budget">The run's budget: charged for the pixels decoded, and lends decoder workspaces.</param>
    /// <param name="prove">Takes the key of the winner's check, or null.</param>
    private static Result? ChooseLossy(DecodedStream decoded, ImagePlan image, ImageSettings settings, int bestCost, Flate level, bool imagePredictors, long decodeLimit, ResourceBudget? budget, Action<string>? prove, out bool rejected)
    {
        rejected = false;
        ReadOnlyMemory<byte> data = decoded.Data;
        BoundedBuffer? unpredicted = null;
        try
        {
            if (image.Coding != ImageCoding.Raw)
            {
                if (decoded.PendingPredictor is not null || decoded.Remaining is not [{ } only] || only.Name != LossyImages.Filter(image.Coding)) return null;
            }
            else
            {
                if (decoded.Remaining.Count > 0) return null;
                if (decoded.PendingPredictor is { } pending)
                {
                    if (!Predictors.TryDecode(data.Span, pending, decodeLimit, out unpredicted, budget)) return null;
                    data = unpredicted!.Memory;
                }
            }

            if (image.Target is null && bestCost < LossyImages.MinWorthwhileCost) return null;

            // The plan's size is the most pixels about to be decoded: the decoders refuse a JPEG or
            // a JPEG 2000 image larger than that at its header, before its pixels are allocated.
            budget?.ChargeImagePixels((long)image.Width * image.Height);

            // The smallest candidate under the limit whose coded data is confirmed to decode as made.
            int limit = (int)(bestCost * LossyImages.RequiredGain);
            List<LossyCandidate> candidates = LossyImages.Candidates(data.Span, image, settings, level, imagePredictors, decodeLimit, limit, budget, out rejected);
            LossyCandidate? winner = candidates
                .Select(c => (Candidate: c, Cost: c.Data.Length + Overhead(c.Filter, c.DecodeParms) + ColorSpaceCost(c.ColorSpace)))
                .Where(c => c.Cost < limit)
                .OrderBy(c => c.Cost)
                .Select(c => c.Candidate)
                .FirstOrDefault(c => LossyImages.Confirmed(c, decodeLimit));
            if (winner is null) return null;
            if (prove is not null)
            {
                // The check the proof would make has passed on exactly these images, or holds by
                // construction for an output that decodes to the reference itself.
                byte[] source = ImageProof.Digest(data.Span, image.Geometry);
                byte[] output = ImageProof.Digest(winner.Plain ?? winner.Data, winner.Output);
                prove(ImageProof.Resampled(image.Geometry, source, image.Globals, winner.Output, output, null, settings.MinSsim));
            }

            return new Result(winner.Data, winner.Filter, winner.DecodeParms, Jpeg: image.Jpeg)
            {
                Lossy = winner.Kind,
                Width = winner.Width,
                Height = winner.Height,
                SetsBits = image.NeedsBits,
                ColorSpace = winner.ColorSpace,
                PaletteBits = winner.PaletteBits,
            };
        }
        finally
        {
            unpredicted?.Dispose();
        }
    }

    /// <summary>Bytes an Indexed color space takes in the dictionary, its lookup table above all.</summary>
    private static int ColorSpaceCost(PdfObject? colorSpace)
    {
        if (colorSpace is null) return 0;
        var probe = new ByteSink(1024);
        new PdfSerializer(r => r.Number).Write(probe, colorSpace);
        return probe.Length;
    }

    /// <summary>Bytes the /Filter and /DecodeParms entries take in the dictionary.</summary>
    private static int Overhead(PdfObject? filter, PdfObject? parms)
    {
        if (filter is null) return 0;
        var probe = new ByteSink(64);
        var serializer = new PdfSerializer(r => r.Number);
        PdfSerializer.WriteName(probe, "Filter");
        serializer.Write(probe, filter);
        if (parms is not null)
        {
            PdfSerializer.WriteName(probe, "DecodeParms");
            serializer.Write(probe, parms);
        }

        return probe.Length;
    }

    /// <param name="admitted">The decoded bytes the stream was admitted for (see <see cref="Recompress"/>).</param>
    /// <param name="prove">Takes the key of a requantization that passed the gate, or null.</param>
    private static Result? Choose(DecodedStream decoded, Plan plan, int originalCost, Flate flate, bool imagePredictors, long admitted, long decodeLimit, ResourceBudget? budget, Action<string>? prove, out bool rejected)
    {
        rejected = false;
        if (decoded.LayersDecoded == 0 && plan.Filters.Count > 0 && plan.Jpeg is null && plan.Bilevel?.Ccitt is null) return null;

        CompressionLevel level = flate.Level;
        Result? best = null;
        int bestCost = originalCost;

        // Candidates that point into the pooled decode buffer are copied only if they win.
        void Consider(ReadOnlyMemory<byte> data, PdfObject? filter, PdfObject? parms, bool borrowed = false, bool jpeg = false, bool requantized = false, bool group4 = false, bool jbig2 = false)
        {
            int cost = data.Length + Overhead(filter, parms);
            if (cost < bestCost)
            {
                bestCost = cost;
                best = new Result(borrowed ? data.ToArray() : data, filter, parms, jpeg, requantized) { Group4 = group4, Jbig2 = jbig2 };
            }
        }

        // The same pixels as Group 4 or JBIG2, from packed rows; nothing when they could not be
        // had exactly. JBIG2 data that would win is decoded first, as the proof will decode it:
        // it is kept only when it gives back every pixel.
        void ConsiderGroup4(byte[]? rows)
        {
            if (rows is null || plan.Bilevel is not { } b) return;
            if (BilevelImages.Group4(rows, b.Width, b.Height, bestCost) is { } g4) Consider(g4.Data, new PdfName("CCITTFaxDecode"), g4.Parms, group4: true);
            const int jbig2Overhead = 20; // "/Filter/JBIG2Decode"
            if (b.Jbig2 && BilevelImages.Jbig2(rows, b.Width, b.Height, bestCost - jbig2Overhead) is { } coded
                && BilevelImages.Jbig2Pixels(coded, b.Width, b.Height, decodeLimit) is { } decoded && BilevelImages.SamePixels(decoded, rows, b.Width, b.Height))
            {
                Consider(coded, new PdfName("JBIG2Decode"), null, jbig2: true);
            }
        }

        List<FilterSpec> remaining = decoded.Remaining;
        if (decoded.PendingPredictor is { } pending)
        {
            BoundedBuffer? samples = null;
            try
            {
                // Undone exactly, to whole rows, the samples may be predicted afresh or not at all:
                // the producer's predictor is one choice among three. Otherwise it stays, with the
                // data recompressed underneath it.
                if (remaining.Count == 0 && Predictors.TryDecode(decoded.Data.Span, pending, decodeLimit, out samples, budget)
                    && Predictors.IsWholeRows(decoded.Data.Length, samples!.Length, pending))
                {
                    (byte[] data, PdfDictionary? parms) = ReChoosePredictor(decoded.Data, samples.Memory, pending, flate, imagePredictors);
                    Consider(data, new PdfName("FlateDecode"), parms);
                }
                else
                {
                    (PdfObject filter, PdfObject? parms) = BuildChain(remaining, StreamCodec.PredictorDictionary(pending));
                    Consider(flate.Encode(decoded.Data.Span), filter, parms);
                }

                if (plan.Bilevel is { Ccitt: null } bilevel && samples is not null)
                {
                    ConsiderGroup4(BilevelImages.Pixels(samples.Span, null, bilevel.Width, bilevel.Height, decodeLimit));
                }
            }
            finally
            {
                samples?.Dispose();
            }

            return best;
        }

        if (remaining.Count == 0)
        {
            Consider(decoded.Data, null, null, borrowed: true);
            if (plan.Bilevel is { Ccitt: null } bilevel) ConsiderGroup4(BilevelImages.Pixels(decoded.Data.Span, null, bilevel.Width, bilevel.Height, decodeLimit));

            bool predictable = imagePredictors && plan.ImageLayout is { RowBytes: > 0 } &&
                decoded.Data.Length % plan.ImageLayout.Value.RowBytes == 0 &&
                decoded.Data.Length / plan.ImageLayout.Value.RowBytes > 1;
            if (!predictable)
            {
                Consider(flate.Encode(decoded.Data.Span), new PdfName("FlateDecode"), null);
                return best;
            }

            // Rank plain and predicted data with a cheap pass, then spend the expensive
            // compression level only on the winner. The predicted rows are made as they are
            // deflated, once per pass, rather than held: predicting costs less than the memory.
            PredictorParams layout = plan.ImageLayout!.Value;
            ReadOnlyMemory<byte> raw = decoded.Data;
            void Predicted(Stream output) => Predictors.WritePng(raw.Span, layout, output);
            long predictedLength = (long)raw.Length / layout.RowBytes * (layout.RowBytes + 1);
            if (level == CompressionLevel.Fastest)
            {
                Consider(flate.Encode(Predicted, predictedLength, -1), new PdfName("FlateDecode"), StreamCodec.PredictorDictionary(layout));
                Consider(StreamCodec.Deflate(raw.Span, level), new PdfName("FlateDecode"), null);
                return best;
            }

            long fastPredicted = StreamCodec.DeflatedLength(Predicted, CompressionLevel.Fastest);
            long fastPlain = StreamCodec.DeflatedLength(raw.Span, CompressionLevel.Fastest);
            if (fastPredicted < fastPlain) Consider(flate.Encode(Predicted, predictedLength, fastPredicted), new PdfName("FlateDecode"), StreamCodec.PredictorDictionary(layout));
            else Consider(flate.Encode(raw.Span, fastPlain), new PdfName("FlateDecode"), null);
            return best;
        }

        // Undecodable inner filters (DCT, JPX, ...) remain. Drop the decodable outer layers,
        // and also try a Flate wrapper in case the inner data still compresses.
        (PdfObject innerFilter, PdfObject? innerParms) = BuildChain(remaining, null);
        if (plan.Bilevel is { Ccitt: { } ccitt } g3 && remaining is [{ Name: "CCITTFaxDecode" }])
        {
            ConsiderGroup4(BilevelImages.Pixels(decoded.Data.Span, ccitt, g3.Width, g3.Height, decodeLimit));
            if (decoded.LayersDecoded == 0) return best;
        }

        if (plan.Jpeg is { } jpeg && remaining.Count == 1)
        {
            // The coefficients take the size the JPEG's own frame gives, which the dictionary the
            // stream was admitted by may understate, as /DL may for other data: a frame of more
            // samples than were admitted waits to be admitted for more.
            if (admitted < decodeLimit && FrameSamples(decoded.Data.Span) > admitted) throw StreamDecodeException.OverLimit();

            byte[]? transcoded = JpegTranscoder.TryTranscode(decoded.Data.Span, jpeg.Quality, jpeg.ColorTransform, jpeg.Components, decodeLimit, out bool requantized, jpeg.Progressive);
            if (transcoded is not null && requantized && jpeg.MinSsim is { } gate)
            {
                if (!LossyImages.RequantizationPasses(decoded.Data.Span, transcoded, jpeg.ColorTransform, gate, decodeLimit, budget))
                {
                    // The requantized image failed the gate: keep it lossless.
                    rejected = true;
                    transcoded = JpegTranscoder.TryTranscode(decoded.Data.Span, null, jpeg.ColorTransform, jpeg.Components, decodeLimit, out requantized, jpeg.Progressive);
                }
                else
                {
                    prove?.Invoke(ImageProof.Requantized(decoded.Data.Span, jpeg.ColorTransform, transcoded, gate));
                }
            }

            // DCTDecode is the only filter left, so progressive data never shares a chain with another
            // filter, which some readers do not decode.
            if (transcoded is not null) Consider(transcoded, innerFilter, innerParms, jpeg: true, requantized: requantized);

            // A bare JPEG has no layers to drop, and entropy coded data does not deflate.
            if (decoded.LayersDecoded == 0) return best;
        }

        Consider(decoded.Data, innerFilter, innerParms, borrowed: true);
        byte[] wrapped = StreamCodec.Deflate(decoded.Data.Span, level);
        var withFlate = new List<FilterSpec>(remaining.Count + 1) { new("FlateDecode", null) };
        withFlate.AddRange(remaining);
        (PdfObject wf, PdfObject? wp) = BuildChain(withFlate, null);
        Consider(wrapped, wf, wp);
        return best;
    }

    /// <summary>
    /// Samples the frame header of a JPEG gives; its coefficients take up to two bytes for each.
    /// Zero when it has no header that can be read, which leaves the transcoder to refuse it.
    /// </summary>
    private static long FrameSamples(ReadOnlySpan<byte> jpeg)
    {
        try
        {
            JpegHeader header = JpegHeader.Read(jpeg);
            return (long)header.Width * header.Height * header.Components;
        }
        catch (FormatException)
        {
            return 0;
        }
    }

    /// <summary>
    /// The best Flate encoding of samples that came with a predictor, among three that decode to
    /// the same samples: under that predictor as they were, without any, and, when image
    /// predictors are allowed, under PNG prediction chosen afresh row by row. They are ranked by
    /// zlib's default level, and only the winner is compressed at the configured effort. The
    /// fastest level ranks them badly: on large images it favored rows predicted afresh that level
    /// 9 then made larger than the others, and up to eight times slower to compress.
    /// </summary>
    /// <param name="predicted">The samples as the producer predicted them.</param>
    /// <returns>The deflated data and its predictor parameters, null for none.</returns>
    private static (byte[] Data, PdfDictionary? Parms) ReChoosePredictor(ReadOnlyMemory<byte> predicted, ReadOnlyMemory<byte> samples, PredictorParams pending, Flate flate, bool imagePredictors)
    {
        var png = new PredictorParams(15, pending.Colors, pending.BitsPerComponent, pending.Columns);
        void Repredicted(Stream output) => Predictors.WritePng(samples.Span, png, output);
        CompressionLevel rank = flate.Level == CompressionLevel.Fastest ? CompressionLevel.Fastest : CompressionLevel.Optimal;
        long keep = StreamCodec.DeflatedLength(predicted.Span, rank);
        long none = StreamCodec.DeflatedLength(samples.Span, rank);
        long again = imagePredictors && samples.Length / png.RowBytes > 1 ? StreamCodec.DeflatedLength(Repredicted, rank) : long.MaxValue;
        if (keep <= none && keep <= again) return (flate.Encode(predicted.Span, keep), StreamCodec.PredictorDictionary(pending));
        return none <= again
            ? (flate.Encode(samples.Span, none), null)
            : (flate.Encode(Repredicted, predicted.Length, again), StreamCodec.PredictorDictionary(png));
    }

    /// <summary>Builds /Filter and /DecodeParms for a chain whose first element may get new parameters.</summary>
    private static (PdfObject Filter, PdfObject? Parms) BuildChain(List<FilterSpec> remaining, PdfDictionary? firstFlateParms)
    {
        var chain = new List<FilterSpec>();
        if (firstFlateParms is not null) chain.Add(new FilterSpec("FlateDecode", firstFlateParms));
        chain.AddRange(remaining);

        if (chain.Count == 1)
        {
            return (new PdfName(chain[0].Name), chain[0].Parms is PdfNull ? null : chain[0].Parms);
        }

        var names = new PdfArray();
        var parms = new PdfArray();
        bool anyParms = false;
        foreach (FilterSpec f in chain)
        {
            names.Items.Add(new PdfName(f.Name));
            parms.Items.Add(f.Parms ?? PdfNull.Instance);
            anyParms |= f.Parms is not null and not PdfNull;
        }

        return (names, anyParms ? parms : null);
    }
}
