using System.Security.Cryptography;
using PdfNetStack.Objects;
using PdfNetStack.Parsing;
using PdfNetStack.Writing;

namespace PdfNetStack.Optimization;

/// <summary>
/// Merges indirect objects that are byte-for-byte identical once their references are
/// canonicalized. Streams compare by decoded content when the recompressor reported it, so two
/// copies of a font program or image merge even when they were encoded differently. Runs to a
/// fixpoint, because merging two fonts can make the resource dictionaries that point at them
/// identical too. Objects with identity semantics (pages,
/// annotations, structure elements, outline items and anything reached through such keys)
/// are never merged. The /Name of an XObject, which only PDF 1.0 required and readers ignore, may
/// be left out of the comparison; copies of an image or form that differ only by it then merge.
/// </summary>
internal static class Deduplicator
{
    internal static readonly HashSet<string> NeverMergeTypes = new(StringComparer.Ordinal)
    {
        "Catalog", "Pages", "Page", "Annot", "StructTreeRoot", "StructElem", "OBJR", "MCR",
        "Outlines", "Sig", "SigRef", "DocTimeStamp", "ObjStm", "XRef", "Action", "Filespec",
        "EmbeddedFile", "Template", "Thread", "Bead", "OCG", "OCMD", "Metadata",
    };

    // Keys that only make sense on an object with its own identity: annotations (Rect), form
    // fields (FT), tree nodes and structure tree participants.
    private static readonly string[] IdentityMarkers = ["Rect", "FT", "Parent", "Kids", "K", "P", "Pg", "StructParent", "StructParents", "First", "Next", "Prev"];

    /// <summary>True when a dictionary must never be merged with an equal twin.</summary>
    internal static bool HasIdentity(PdfDictionary dict)
    {
        if (dict.GetName("Type") is { } type && NeverMergeTypes.Contains(type)) return true;
        foreach (string key in IdentityMarkers)
        {
            if (dict.ContainsKey(key)) return true;
        }

        return false;
    }

    private static readonly HashSet<string> EncodingKeys = new(StringComparer.Ordinal) { "Length", "Filter", "DecodeParms", "DL" };

    /// <param name="contentHashes">
    /// Hashes of decoded stream content by object number. Such streams are keyed by content and
    /// by their dictionary without its encoding entries.
    /// </param>
    /// <param name="ignoreXObjectNames">
    /// Merge XObjects that differ only by /Name. A merged XObject whose copies named it
    /// differently loses the entry, so no copy is left with another copy's name. Only for output
    /// later than PDF 1.0, where the entry is optional and obsolescent (ISO 32000-1, tables 89 and 95).
    /// </param>
    /// <returns>
    /// Representative object number for every number in the graph, the merge count, and how many
    /// XObjects lost their /Name.
    /// </returns>
    public static (Dictionary<int, int> Representative, int Merged, int NamesRemoved) Run(PdfFile file, ObjectGraph graph, IReadOnlyDictionary<int, byte[]> contentHashes, bool ignoreXObjectNames, CancellationToken ct)
    {
        var parent = new Dictionary<int, int>(graph.Order.Count);
        foreach (int n in graph.Order) parent[n] = n;

        var candidates = new List<int>();
        var payloadHash = new Dictionary<int, byte[]>();
        foreach (int number in graph.Order)
        {
            if (graph.IdentitySensitive.Contains(number)) continue;
            PdfObject obj = file.GetObject(number);
            PdfDictionary? dict = obj switch
            {
                PdfStream s => s.Dictionary,
                PdfDictionary d => d,
                _ => null,
            };

            if (dict is not null && HasIdentity(dict)) continue;
            if (obj is PdfStream st && !contentHashes.ContainsKey(number)) payloadHash[number] = Compat.Sha256(st.Data.Span);
            candidates.Add(number);
        }

        int Find(int n)
        {
            while (parent.TryGetValue(n, out int p) && p != n)
            {
                int grand = parent.TryGetValue(p, out int g) ? g : p;
                parent[n] = grand;
                n = grand;
            }

            return n;
        }

        var serializer = new PdfSerializer(r => parent.ContainsKey(r.Number) ? Find(r.Number) : -1);
        var sink = new ByteSink(256);
        int merged = 0;

        for (int round = 0; round < 32; round++)
        {
            ct.ThrowIfCancellationRequested();
            var seen = new Dictionary<HashKey, int>(candidates.Count);
            int mergedThisRound = 0;
            var survivors = new List<int>(candidates.Count);
            foreach (int number in candidates)
            {
                if (Find(number) != number) continue;
                sink.Clear();
                PdfObject obj = file.GetObject(number);
                if (obj is PdfStream s && contentHashes.TryGetValue(number, out byte[]? content))
                {
                    sink.Write((byte)'C');
                    sink.Write(content);
                    serializer.WriteDictionary(sink, Without(s.Dictionary, EncodingKeys, ignoreXObjectNames), skipKey: null);
                }
                else if (obj is PdfStream raw)
                {
                    sink.Write((byte)'S');
                    sink.Write(payloadHash[number]);
                    PdfDictionary dict = ignoreXObjectNames && IsXObject(raw.Dictionary) ? Without(raw.Dictionary, [], xObjectName: true) : raw.Dictionary;
                    serializer.WriteDictionary(sink, dict, skipKey: "Length");
                }
                else
                {
                    sink.Write((byte)'O');
                    serializer.Write(sink, obj);
                }

                var key = new HashKey(Compat.Sha256(sink.WrittenSpan));
                if (seen.TryGetValue(key, out int existing))
                {
                    parent[number] = existing;
                    mergedThisRound++;
                }
                else
                {
                    seen[key] = number;
                    survivors.Add(number);
                }
            }

            merged += mergedThisRound;
            candidates = survivors;
            if (mergedThisRound == 0) break;
        }

        var representative = new Dictionary<int, int>(parent.Count);
        foreach (int n in graph.Order) representative[n] = Find(n);
        int namesRemoved = ignoreXObjectNames && merged > 0 ? RemoveConflictingNames(file, graph, representative) : 0;
        return (representative, merged, namesRemoved);
    }

    /// <summary>
    /// True for an image, form or PostScript XObject: a stream whose /Type, when present, is
    /// /XObject. Only these carry the obsolete /Name that <see cref="Run"/> may ignore.
    /// </summary>
    internal static bool IsXObject(PdfDictionary d) =>
        d.GetName("Subtype") is "Image" or "Form" or "PS" && d.GetName("Type") is null or "XObject";

    /// <summary>
    /// Removes /Name from each representative whose merged XObjects did not all name it alike,
    /// so the output never carries one copy's name for another. Returns how many lost it.
    /// </summary>
    private static int RemoveConflictingNames(PdfFile file, ObjectGraph graph, Dictionary<int, int> representative)
    {
        var names = new Dictionary<int, PdfObject?>();
        var conflicting = new HashSet<int>();
        foreach (int number in graph.Order)
        {
            if (file.GetObject(number) is not PdfStream s || !IsXObject(s.Dictionary)) continue;
            int rep = representative[number];
            PdfObject? name = file.Resolve(s.Dictionary["Name"]);
            if (!names.TryGetValue(rep, out PdfObject? first)) names[rep] = name;
            else if (!SameName(first, name)) conflicting.Add(rep);
        }

        foreach (int rep in conflicting) ((PdfStream)file.GetObject(rep)).Dictionary.Remove("Name");
        return conflicting.Count;
    }

    /// <summary>True when two copies of an XObject name it alike: both without a name, or with the same one.</summary>
    internal static bool SameName(PdfObject? a, PdfObject? b) =>
        (a is null or PdfNull) ? b is null or PdfNull : a is PdfName x && b is PdfName y && x.Value == y.Value;

    /// <summary>A copy of <paramref name="d"/> without <paramref name="keys"/> and, for an XObject when asked, its /Name.</summary>
    private static PdfDictionary Without(PdfDictionary d, HashSet<string> keys, bool xObjectName)
    {
        xObjectName &= IsXObject(d);
        var copy = new PdfDictionary(d.Count);
        for (int i = 0; i < d.Count; i++)
        {
            (string key, PdfObject value) = d.EntryAt(i);
            if (!keys.Contains(key) && !(xObjectName && key == "Name")) copy.Set(key, value);
        }

        return copy;
    }

    private readonly struct HashKey : IEquatable<HashKey>
    {
        private readonly long _a, _b, _c, _d;

        public HashKey(byte[] sha)
        {
            _a = BitConverter.ToInt64(sha, 0);
            _b = BitConverter.ToInt64(sha, 8);
            _c = BitConverter.ToInt64(sha, 16);
            _d = BitConverter.ToInt64(sha, 24);
        }

        public bool Equals(HashKey other) => _a == other._a && _b == other._b && _c == other._c && _d == other._d;

        public override bool Equals(object? obj) => obj is HashKey k && Equals(k);

        public override int GetHashCode() => (int)_a ^ (int)(_a >> 32) ^ (int)_b;
    }
}
