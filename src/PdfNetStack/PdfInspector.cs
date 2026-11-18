using PdfNetStack.Filters;
using PdfNetStack.Objects;
using PdfNetStack.Optimization;
using PdfNetStack.Parsing;

namespace PdfNetStack;

/// <summary>Size and count of one category of streams.</summary>
/// <param name="Count">Number of streams.</param>
/// <param name="Bytes">Encoded bytes stored in the file.</param>
public sealed record StreamBucket(int Count, long Bytes);

/// <summary>Structural facts about a PDF, gathered without modifying it.</summary>
public sealed record PdfInspection(
    long FileBytes,
    string Version,
    int PageCount,
    int ObjectCount,
    int ReachableObjects,
    int Revisions,
    bool IsLinearized,
    bool IsEncrypted,
    bool IsSigned,
    bool IsPdfA1,
    bool UsesObjectStreams,
    bool UsesXrefStreams,
    bool NeededRepair,
    IReadOnlyDictionary<string, StreamBucket> StreamsByKind,
    IReadOnlyDictionary<string, int> FilterUsage)
{
    /// <summary>
    /// Warnings found while inspecting: a page count the page tree claims but does not hold,
    /// branches of the page tree that loop or nest too deep, repairs, limits reached.
    /// </summary>
    public IReadOnlyList<PdfDiagnostic> Diagnostics { get; init; } = [];
}

/// <summary>Reads PDF structure for diagnostics and corpus analysis.</summary>
public static class PdfInspector
{
    /// <summary>Inspects a PDF held in memory.</summary>
    /// <exception cref="PdfFormatException">The input is not a readable PDF.</exception>
    public static PdfInspection Inspect(ReadOnlyMemory<byte> input, long maxDecodedStreamBytes = 256L << 20) =>
        Inspect(input, PdfLimits.Default, maxDecodedStreamBytes);

    /// <summary>Inspects a PDF held in memory within <paramref name="limits"/>.</summary>
    /// <param name="input">The PDF.</param>
    /// <param name="limits">Ceilings on the input, on decoding and on time.</param>
    /// <param name="maxDecodedStreamBytes">Ceiling for any single decoded stream.</param>
    /// <exception cref="PdfFormatException">The input is not a readable PDF.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A limit is out of range.</exception>
    /// <exception cref="PdfLimitExceededException">The input is over <paramref name="limits"/>.</exception>
    public static PdfInspection Inspect(ReadOnlyMemory<byte> input, PdfLimits limits, long maxDecodedStreamBytes = 256L << 20)
    {
        Compat.ThrowIfNull(limits, nameof(limits));
        limits.Validate();
        InputReader.CheckLength(input.Length, limits.MaxInputBytes);
        var deadline = Deadline.Start(limits);
        var budget = new ResourceBudget(limits, input.Length, new PdfDiagnostics());
        PdfFile file = PdfFile.Open(input, maxDecodedStreamBytes, budget);
        bool encrypted = file.Trailer["Encrypt"] is not null and not PdfNull;
        ObjectGraph graph = WithinTime(ct => ObjectGraph.Collect(file, stripThumbnails: false, stripPieceInfo: false, ct));

        var kinds = new Dictionary<string, (int Count, long Bytes)>(StringComparer.Ordinal);
        var filters = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (int number in graph.Order)
        {
            deadline.ThrowIfPassed(budget);
            if (file.GetObject(number) is not PdfStream s) continue;
            string kind = Classify(file, s.Dictionary);
            kinds[kind] = kinds.TryGetValue(kind, out var k) ? (k.Count + 1, k.Bytes + s.Data.Length) : (1, s.Data.Length);
            try
            {
                List<FilterSpec> chain = StreamCodec.GetFilters(s.Dictionary, file.Resolve);
                string key = chain.Count == 0 ? "(none)" : string.Join("+", chain.Select(f => f.Name));
                filters[key] = filters.TryGetValue(key, out int c) ? c + 1 : 1;
            }
            catch (StreamDecodeException)
            {
                filters["(invalid)"] = filters.TryGetValue("(invalid)", out int c) ? c + 1 : 1;
            }
        }

        int pages = WithinTime(ct => PdfOptimizer.CountPages(file, budget.Diagnostics, ct));
        deadline.ThrowIfPassed(budget);
        if (file.WasReconstructed) budget.Diagnostics.Repaired("The cross-reference data was damaged; objects were found by scanning the file.");
        if (file.LengthsRepaired > 0) budget.Diagnostics.Repaired(Compat.Format("{0} stream length(s) were wrong and were corrected from the data.", file.LengthsRepaired));
        if (file.UnreadableObjects > 0) budget.Diagnostics.Skipped(Compat.Format("{0} object(s) could not be parsed and read as null.", file.UnreadableObjects));
        bool signed = graph.HasSignatureMarkers || input.Span.IndexOf("/ByteRange"u8) >= 0;
        bool pdfA1 = PdfOptimizer.IsPdfA1(file, maxDecodedStreamBytes);
        deadline.ThrowIfPassed(budget);
        return new PdfInspection(
            input.Length,
            file.HeaderVersion,
            pages,
            file.Xref.Count(e => e.Value.Type != XrefEntryType.Free),
            graph.Order.Count,
            file.RevisionCount,
            file.IsLinearized,
            encrypted,
            signed,
            pdfA1,
            file.UsesObjectStreams,
            file.UsesXrefStreams,
            file.WasReconstructed || file.LengthsRepaired > 0 || file.UnreadableObjects > 0,
            kinds.ToDictionary(p => p.Key, p => new StreamBucket(p.Value.Count, p.Value.Bytes)),
            filters)
        {
            Diagnostics = budget.Diagnostics.Snapshot(),
        };

        // Walks of the file's structure take a token, which the deadline cancels.
        T WithinTime<T>(Func<CancellationToken, T> walk)
        {
            using CancellationTokenSource? timer = deadline.NewTimer();
            try
            {
                return walk(timer?.Token ?? CancellationToken.None);
            }
            catch (OperationCanceledException) when (timer is { IsCancellationRequested: true })
            {
                throw budget.Exceeded(PdfLimitKind.Timeout, "Inspecting the document ran past its time limit (PdfLimits.Timeout).");
            }
        }
    }

    private static string Classify(PdfFile file, PdfDictionary d)
    {
        string? type = d.GetName("Type");
        string? subtype = d.GetName("Subtype");
        if (subtype == "Image") return "Images";
        if (subtype == "Form") return "Forms";
        if (type == "Metadata") return "Metadata";
        if (type == "EmbeddedFile") return "Attachments";
        if (d.ContainsKey("Length1") || d.ContainsKey("Length2") || subtype is "Type1C" or "CIDFontType0C" or "OpenType") return "Fonts";
        if (type == "XObject") return "Forms";
        if (d.ContainsKey("N") && d["Alternate"] is not null) return "ColorProfiles";
        if (type == "CMap" || d.ContainsKey("CMapName")) return "CMaps";
        return file.Resolve(d["PatternType"]) is not null || file.Resolve(d["ShadingType"]) is not null || file.Resolve(d["FunctionType"]) is not null
            ? "Patterns"
            : "ContentAndOther";
    }
}

/// <summary>Public entry point to the equivalence checker, for validating any PDF rewriting tool.</summary>
public static class PdfEquivalence
{
    /// <summary>
    /// Returns null when both PDFs describe the same document object for object, with stream
    /// content compared after decoding and JPEG images compared by DCT coefficients. Otherwise
    /// returns the first difference found.
    /// </summary>
    /// <remarks>
    /// The lossless structural changes the optimizer makes are accepted, each proven against an
    /// analysis of <paramref name="original"/>: resource entries that no content stream can name
    /// may be missing, content streams may differ in white space, comments and number or string
    /// notation as long as they read as the same tokens, and the TrueType program of an identity
    /// mapped composite font may differ where none of the glyphs its fonts show is affected.
    /// Inheritable page attributes may move from page tree nodes onto the pages, as long as every
    /// page ends up with the same values. A bilevel image stored as samples or CCITT data may be
    /// coded again as CCITT data when both decode to exactly the same pixels, with parameters and
    /// data every reader takes alike. Two encrypted files that the empty user password opens are
    /// compared decrypted, and must be protected alike: the same encryption dictionary, file key
    /// and first /ID entry. docs/FIDELITY.md gives the exact rules.
    /// </remarks>
    /// <param name="original">The source PDF.</param>
    /// <param name="candidate">The PDF to check against it.</param>
    /// <param name="maxDecodedStreamBytes">Ceiling for any single decoded stream.</param>
    /// <param name="allowJpegRequantization">
    /// Also accept JPEG images whose coefficients are exactly the source's requantized to coarser
    /// tables, as <see cref="PdfOptimizerOptions.JpegQuality"/> produces. Soft masks, masks and
    /// color keyed images never qualify, as the optimizer never requantizes them.
    /// </param>
    public static string? FindDifference(
        ReadOnlyMemory<byte> original,
        ReadOnlyMemory<byte> candidate,
        long maxDecodedStreamBytes = 256L << 20,
        bool allowJpegRequantization = false)
    {
        PdfFile a = PdfFile.Open(original, maxDecodedStreamBytes);
        PdfFile b = PdfFile.Open(candidate, maxDecodedStreamBytes);
        UnlockBoth(a, b);
        VerificationRules rules = VerificationRules.Lossless with { Images = LossyImages.AllowanceFor(a, allowJpegRequantization, null, CancellationToken.None) };
        return EquivalenceVerifier.Verify(a, b, rules, maxDecodedStreamBytes, Environment.ProcessorCount, CancellationToken.None, out _);
    }

    /// <summary>
    /// As <see cref="FindDifference(ReadOnlyMemory{byte}, ReadOnlyMemory{byte}, long, bool)"/>, and
    /// with <paramref name="minImageSsim"/> also accepts images that were downsampled or converted
    /// to JPEG, as <see cref="PdfOptimizerOptions.MaxImageDpi"/> and
    /// <see cref="PdfOptimizerOptions.ConvertImagesToJpeg"/> produce: same components and aspect, no
    /// larger, mean colors kept, and luminance SSIM against the original resampled to the new size
    /// of at least <paramref name="minImageSsim"/>. A bilevel image must stay bilevel and is
    /// compared with the optimizer's own reduction of the original. Every other part of such an
    /// image must match. Requantized images must then meet the same SSIM. Only images the
    /// optimizer could change that way qualify: masks, soft masks, stencil masks and color keyed
    /// images must match exactly, and so must the size of images with any /Mask or a /Matte soft mask.
    /// </summary>
    /// <param name="original">The source PDF.</param>
    /// <param name="candidate">The PDF to check against it.</param>
    /// <param name="maxDecodedStreamBytes">Ceiling for any single decoded stream.</param>
    /// <param name="allowJpegRequantization">Also accept JPEG images requantized to coarser tables.</param>
    /// <param name="minImageSsim">The SSIM, above 0 and at most 1, a changed image must keep; null accepts no resampled images.</param>
    public static string? FindDifference(
        ReadOnlyMemory<byte> original,
        ReadOnlyMemory<byte> candidate,
        long maxDecodedStreamBytes,
        bool allowJpegRequantization,
        double? minImageSsim)
    {
        if (minImageSsim is { } ssim && (double.IsNaN(ssim) || ssim is <= 0 or > 1)) throw new ArgumentOutOfRangeException(nameof(minImageSsim));
        PdfFile a = PdfFile.Open(original, maxDecodedStreamBytes);
        PdfFile b = PdfFile.Open(candidate, maxDecodedStreamBytes);
        UnlockBoth(a, b);
        VerificationRules rules = VerificationRules.Lossless with { Images = LossyImages.AllowanceFor(a, allowJpegRequantization, minImageSsim, CancellationToken.None) };
        return EquivalenceVerifier.Verify(a, b, rules, maxDecodedStreamBytes, Environment.ProcessorCount, CancellationToken.None, out _);
    }

    /// <summary>
    /// Unlocks two encrypted files with the empty user password, which opens most of them, so they
    /// are compared decrypted; otherwise they are compared as stored. One that opens while the
    /// other does not is itself a difference the proof reports.
    /// </summary>
    private static void UnlockBoth(PdfFile a, PdfFile b)
    {
        if (a.Trailer["Encrypt"] is null or PdfNull || b.Trailer["Encrypt"] is null or PdfNull) return;
        foreach (PdfFile file in new[] { a, b })
        {
            try
            {
                file.Unlock(null);
            }
            catch (Exception ex) when (ex is PdfPasswordException or NotSupportedException or PdfFormatException)
            {
                // Left locked.
            }
        }
    }
}
