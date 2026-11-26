using PdfNetStack.Objects;
using PdfNetStack.Parsing;

namespace PdfNetStack.Documents;

/// <summary>
/// Copies pages from one document into another, or duplicates pages within a document.
/// Shared resources (fonts, images, color spaces) are copied once per source document and reused
/// by every later import. Annotations are copied fresh for each page, because an annotation
/// belongs to exactly one page, and so is every object that leads to a page, such as a
/// destination or an action held as an object (see <see cref="IsRoundBound"/>). References to
/// pages are remapped to their copies when those pages are imported in the same call, and become
/// null otherwise. Form fields come along with their widgets (see <see cref="ImportFields"/>), and
/// the part of the structure tree that tags the pages' content with them (see
/// <see cref="ImportStructure"/>).
/// </summary>
internal sealed partial class PageImporter
{
    // Keys that never travel with a page: its place in the old tree, its slot in the old
    // structure tree, and article beads that point into the old document's threads.
    private static readonly HashSet<string> DroppedPageKeys = new(StringComparer.Ordinal) { "Parent", "StructParents", "B" };
    private static readonly HashSet<string> AnnotationKeys = new(StringComparer.Ordinal) { "Annots", "Popup", "IRT" };

    // Objects copied between two looks at the cancellation token.
    private const int CancellationInterval = 256;

    private readonly PdfDocument _source;
    private readonly PdfDocument _target;
    private readonly Dictionary<int, int> _shared = new();

    // Source numbers of the shared objects the current call copied first, so a failure can
    // forget them and their structure keys can be dropped once the copies exist. Null outside Import.
    private List<int>? _newlyShared;

    // What IsRoundBound decided so far in the current call, and the call's token.
    private Dictionary<int, bool>? _roundBound;
    private CancellationToken _token;

    public PageImporter(PdfDocument source, PdfDocument target)
    {
        _source = source;
        _target = target;
    }

    private bool SameDocument => ReferenceEquals(_source, _target);

    public IReadOnlyList<PdfPage> Import(List<PdfPage> pages, CancellationToken ct = default)
    {
        if (!SameDocument && !_source.Security.HasOwnerAccess && !_source.Security.Permissions.HasFlag(PdfPermissions.CopyContent))
        {
            throw new InvalidOperationException("The source document does not permit copying its content. Open it with the owner password.");
        }

        // Everything this call allocates is numbered from here, so a failure can take it back.
        int firstNumber = _target.NextNumber;
        var idRenames = new Dictionary<string, string>(_idRenames, StringComparer.Ordinal);
        bool roleMapMerged = _roleMapMerged, classMapMerged = _classMapMerged;

        // Reserve numbers for every page first so links between them can be remapped.
        var firstCopies = new Dictionary<int, int>();
        var numbers = new int[pages.Count];
        for (int i = 0; i < pages.Count; i++)
        {
            numbers[i] = _target.NextNumber++;
            firstCopies.TryAdd(pages[i].Number, numbers[i]);
        }

        var copies = new PdfDictionary[pages.Count];
        _newlyShared = [];
        _roundBound = [];
        _token = ct;

        // A document copying its own pages changes its tree with every call: read it again, as a
        // page copied earlier, or tagged since, is not in an older reading.
        if (SameDocument) _sourceStructureRead = false;

        // A document still empty takes the source's language as its own.
        bool targetWasEmpty = !SameDocument && _target.Pages.Count == 0;
        FormState form = SaveFormState();
        TargetState structure = SaveStructureState();
        try
        {
            foreach (List<int> round in Rounds(pages)) CopyRound(pages, round, numbers, firstCopies, copies, targetWasEmpty, ct);

            // The last objects copied may fire the token after the last look at it.
            ct.ThrowIfCancellationRequested();
        }
        catch
        {
            // A failed or cancelled import leaves the target as it was, whatever rounds finished.
            // The shared copies this call reserved would otherwise be reused by the next import
            // while some never came to exist, and renames worked out against the target's role
            // map, class map and IDs would be applied to a call that finds them changed by another
            // source.
            foreach (int source in _newlyShared) _shared.Remove(source);
            RestoreFormState(form);
            structure.Restore();
            _structure = null;
            _roleMapMerged = roleMapMerged;
            _classMapMerged = classMapMerged;
            ResetUnmergedRenames();
            _idRenames.Clear();
            foreach (KeyValuePair<string, string> rename in idRenames) _idRenames[rename.Key] = rename.Value;
            for (int number = firstNumber; number < _target.NextNumber; number++) _target.Objects.Remove(number);
            _target.NextNumber = firstNumber;
            throw;
        }
        finally
        {
            _newlyShared = null;
            _roundBound = null;
            _token = default;
        }

        // Only now are the copies pages of the target. A rolled back call gives their numbers
        // back, and an object that later takes one must not be taken for a page.
        var result = new PdfPage[pages.Count];
        for (int i = 0; i < pages.Count; i++) result[i] = new PdfPage(_target, numbers[i], copies[i]);
        return result;
    }

    /// <summary>
    /// Indexes into <paramref name="pages"/>, in rounds that copy each page at most once. A page
    /// listed again waits for a later round, so each copy gets its own annotations, fields and
    /// structure elements.
    /// </summary>
    private static List<List<int>> Rounds(List<PdfPage> pages)
    {
        var rounds = new List<List<int>>();
        var occurrences = new Dictionary<int, int>();
        for (int i = 0; i < pages.Count; i++)
        {
            occurrences.TryGetValue(pages[i].Number, out int round);
            occurrences[pages[i].Number] = round + 1;
            if (round == rounds.Count) rounds.Add([]);
            rounds[round].Add(i);
        }

        return rounds;
    }

    private void CopyRound(
        List<PdfPage> pages, List<int> round, int[] numbers, Dictionary<int, int> firstCopies, PdfDictionary[] copies, bool targetWasEmpty, CancellationToken ct)
    {
        // The pages this round copies, which its structure elements tag, and where links to
        // pages go: a page of this round links to its own copy, any other to its first copy.
        var copied = new Dictionary<int, int>(round.Count);
        var pageMap = new Dictionary<int, int>(firstCopies);
        foreach (int i in round)
        {
            copied[pages[i].Number] = numbers[i];
            pageMap[pages[i].Number] = numbers[i];
        }

        // Shared objects copied by an earlier round are this call's too, but only those this round
        // copies first get structure keys from it.
        int sharedBefore = _newlyShared!.Count;
        var batch = new Dictionary<int, int>();
        var work = new Queue<(PdfObject Source, int Target)>();
        foreach (int i in round)
        {
            ct.ThrowIfCancellationRequested();
            var copy = new PdfDictionary(pages[i].Dictionary.Count);
            for (int k = 0; k < pages[i].Dictionary.Count; k++)
            {
                (string key, PdfObject value) = pages[i].Dictionary.EntryAt(k);
                if (DroppedPageKeys.Contains(key)) continue;
                copy.Set(key, CopyValue(value, key, 0, pageMap, batch, work));
            }

            _target.Objects[numbers[i]] = copy;
            copies[i] = copy;
        }

        List<(int Target, string Key, PdfObject Value)> fixups = ImportFields(pageMap, batch, work);
        StructureCopy? structure = ImportStructure(copied, pageMap, batch, work, ct);
        for (int done = 0; work.Count > 0; done++)
        {
            if (done % CancellationInterval == 0) ct.ThrowIfCancellationRequested();
            (PdfObject source, int target) = work.Dequeue();
            _target.Objects[target] = source switch
            {
                PdfStream s => new PdfStream(CopyDictionary(s.Dictionary, 0, pageMap, batch, work), s.Data),
                PdfDictionary d => CopyDictionary(d, 0, pageMap, batch, work),
                _ => CopyValue(source, null, 0, pageMap, batch, work),
            };
        }

        foreach ((int target, string key, PdfObject value) in fixups)
        {
            if (_target.Objects[target] is PdfDictionary d) d.Set(key, value);
        }

        FinishStructure(structure, copied, batch, _newlyShared.GetRange(sharedBefore, _newlyShared.Count - sharedBefore), targetWasEmpty, ct);
    }

    /// <summary>What importing fields changes in the target's form: the catalog entry, the form's entries and its two arrays.</summary>
    private sealed record FormState(PdfObject? Entry, PdfDictionary? Form, PdfDictionary? Entries, PdfArray? Fields, List<PdfObject>? FieldItems, PdfArray? Order, List<PdfObject>? OrderItems);

    private FormState SaveFormState()
    {
        PdfObject? entry = _target.Catalog["AcroForm"];
        if (_target.Resolve(entry) is not PdfDictionary form) return new FormState(entry, null, null, null, null, null, null);
        PdfArray? fields = _target.Resolve(form["Fields"]) as PdfArray;
        PdfArray? order = _target.Resolve(form["CO"]) as PdfArray;
        return new FormState(entry, form, PdfDocument.Clone(form), fields, fields is null ? null : [.. fields.Items], order, order is null ? null : [.. order.Items]);
    }

    private void RestoreFormState(FormState state)
    {
        if (state.Entry is null) _target.Catalog.Remove("AcroForm");
        else _target.Catalog.Set("AcroForm", state.Entry);
        if (state.Form is null || state.Entries is null) return;
        state.Form.Clear();
        for (int i = 0; i < state.Entries.Count; i++)
        {
            (string key, PdfObject value) = state.Entries.EntryAt(i);
            state.Form.Set(key, value);
        }

        // The arrays may be shared objects the import added to in place.
        Restore(state.Fields, state.FieldItems);
        Restore(state.Order, state.OrderItems);

        static void Restore(PdfArray? array, List<PdfObject>? items)
        {
            if (array is null || items is null) return;
            array.Items.Clear();
            array.Items.AddRange(items);
        }
    }

    /// <summary>
    /// Objects of the target an import changes in place, as they were before it: the entries of
    /// dictionaries, and the length of arrays that only grow at the end.
    /// </summary>
    private sealed class TargetState
    {
        private readonly List<(PdfDictionary Dictionary, PdfDictionary Entries)> _dictionaries = [];
        private readonly List<(PdfArray Array, int Count)> _arrays = [];

        public void Save(PdfDictionary? dictionary)
        {
            if (dictionary is not null) _dictionaries.Add((dictionary, PdfDocument.Clone(dictionary)));
        }

        public void Save(PdfArray? array)
        {
            if (array is not null) _arrays.Add((array, array.Count));
        }

        public void Restore()
        {
            foreach ((PdfArray array, int count) in _arrays)
            {
                if (array.Count > count) array.Items.RemoveRange(count, array.Count - count);
            }

            foreach ((PdfDictionary dictionary, PdfDictionary entries) in _dictionaries)
            {
                dictionary.Clear();
                for (int i = 0; i < entries.Count; i++)
                {
                    (string key, PdfObject value) = entries.EntryAt(i);
                    dictionary.Set(key, value);
                }
            }
        }
    }

    /// <summary>
    /// Copies an object and everything it references, such as a page's resources, into the
    /// target. Objects already copied from this source are reused; references to pages become null.
    /// </summary>
    public PdfObject ImportObject(PdfObject value)
    {
        if (!SameDocument && !_source.Security.HasOwnerAccess && !_source.Security.Permissions.HasFlag(PdfPermissions.CopyContent))
        {
            throw new InvalidOperationException("The source document does not permit copying its content. Open it with the owner password.");
        }

        var pageMap = new Dictionary<int, int>();
        var batch = new Dictionary<int, int>();
        var work = new Queue<(PdfObject Source, int Target)>();
        _roundBound = [];
        _token = default;
        PdfObject copy = CopyValue(value, null, 0, pageMap, batch, work);
        while (work.Count > 0)
        {
            (PdfObject source, int target) = work.Dequeue();
            _target.Objects[target] = source switch
            {
                PdfStream s => new PdfStream(CopyDictionary(s.Dictionary, 0, pageMap, batch, work), s.Data),
                PdfDictionary d => CopyDictionary(d, 0, pageMap, batch, work),
                _ => CopyValue(source, null, 0, pageMap, batch, work),
            };
        }

        return copy;
    }

    private PdfDictionary CopyDictionary(PdfDictionary d, int depth, Dictionary<int, int> pageMap, Dictionary<int, int> batch, Queue<(PdfObject, int)> work)
    {
        var copy = new PdfDictionary(d.Count);
        bool annotation = IsAnnotation(d);
        for (int i = 0; i < d.Count; i++)
        {
            (string key, PdfObject value) = d.EntryAt(i);

            // An annotation's slot in the source structure tree means nothing in the copy. A
            // widget's field is rebuilt by ImportFields.
            if (annotation && key == "StructParent") continue;
            if (annotation && key == "Parent" && d.GetName("Subtype") == "Widget") continue;
            copy.Set(key, CopyValue(value, key, depth + 1, pageMap, batch, work));
        }

        return copy;
    }

    private PdfObject CopyValue(PdfObject value, string? key, int depth, Dictionary<int, int> pageMap, Dictionary<int, int> batch, Queue<(PdfObject, int)> work)
    {
        if (depth > PdfParser.MaxNesting) throw new PdfFormatException("Object nesting exceeds the supported depth.");
        switch (value)
        {
            case PdfReference r:
                return MapReference(r, key, pageMap, batch, work);
            case PdfArray a:
            {
                var items = new List<PdfObject>(a.Count);
                foreach (PdfObject item in a.Items) items.Add(CopyValue(item, key, depth + 1, pageMap, batch, work));
                return new PdfArray(items);
            }

            case PdfDictionary d:
                return CopyDictionary(d, depth, pageMap, batch, work);
            default:
                // Names, numbers, strings, booleans and null are immutable and can be shared.
                return value;
        }
    }

    private PdfObject MapReference(PdfReference r, string? key, Dictionary<int, int> pageMap, Dictionary<int, int> batch, Queue<(PdfObject, int)> work)
    {
        if (!_source.Objects.TryGetValue(r.Number, out PdfObject? target)) return PdfNull.Instance;

        if (pageMap.TryGetValue(r.Number, out int copiedPage)) return new PdfReference(copiedPage, 0);
        if (_source.IsPageTreeNode(r.Number)) return PdfNull.Instance;
        if (_source.IsPage(r.Number)) return SameDocument ? r : PdfNull.Instance;

        // A structure element is copied only with the content it tags; a generic copy would drag
        // its parent, and so the whole tree, along.
        if (StructureReference(r) is PdfObject mapped) return mapped;

        if (batch.TryGetValue(r.Number, out int fresh)) return new PdfReference(fresh, 0);
        if (!SameDocument && _shared.TryGetValue(r.Number, out int number)) return new PdfReference(number, 0);

        // Annotations belong to one page, and what leads to a page differs from one round to the
        // next: copy them for every round, never share.
        if (IsAnnotationReference(key, target) || IsRoundBound(r.Number))
        {
            fresh = _target.NextNumber++;
            batch[r.Number] = fresh;
            work.Enqueue((target, fresh));
            return new PdfReference(fresh, 0);
        }

        if (SameDocument) return r;

        number = _target.NextNumber++;
        _shared[r.Number] = number;
        _newlyShared?.Add(r.Number);
        work.Enqueue((target, number));
        return new PdfReference(number, 0);
    }

    /// <summary>True for a reference to an annotation, or held where only annotations go.</summary>
    private static bool IsAnnotationReference(string? key, PdfObject target) =>
        (key is not null && AnnotationKeys.Contains(key)) || (target is PdfDictionary d && IsAnnotation(d)) || (target is PdfStream s && IsAnnotation(s.Dictionary));

    /// <summary>
    /// True when the copy of source object <paramref name="number"/> depends on the round that
    /// makes it: it refers, directly or through other objects, to a page, an annotation or a
    /// structure element, which each round copies or maps anew, or it is an XObject the source's
    /// parent tree maps to elements, which each round maps to its own copies. A link's
    /// destination held as an object is one: shared, every copy of a repeated page would jump to
    /// the first. A tagged form is another: shared, its content would belong to the first copy's
    /// elements only.
    /// </summary>
    /// <remarks>
    /// References can loop, so objects are decided a strongly connected component at a time
    /// (Tarjan's algorithm, iterative), each once a call: the cost stays that of copying them.
    /// What an object leads to can only change with a page or element added to the source, so a
    /// decision holds for the call. Objects already shared were decided by an earlier call.
    /// </remarks>
    private bool IsRoundBound(int number)
    {
        Dictionary<int, bool> known = _roundBound!;
        if (known.TryGetValue(number, out bool bound)) return bound;

        // Objects of the walk not decided yet: the order they were reached in, the lowest order
        // they reach back to, and whether they lead to the round by themselves or through a
        // decided object.
        var order = new Dictionary<int, int>();
        var low = new Dictionary<int, int>();
        var leads = new Dictionary<int, bool>();
        var open = new Stack<int>();
        var frames = new Stack<RoundBoundFrame>();
        Reach(number);
        while (frames.Count > 0)
        {
            RoundBoundFrame frame = frames.Peek();
            if (frame.Next < frame.Successors.Count)
            {
                int successor = frame.Successors[frame.Next++];
                if (known.TryGetValue(successor, out bool decided)) leads[frame.Node] |= decided;
                else if (order.TryGetValue(successor, out int reached)) low[frame.Node] = Math.Min(low[frame.Node], reached);
                else Reach(successor);
                continue;
            }

            frames.Pop();
            int node = frame.Node;
            if (low[node] == order[node])
            {
                // The objects above it on the stack reach it and it reaches them: one decision for all.
                var members = new List<int>();
                bool any = false;
                int member;
                do
                {
                    member = open.Pop();
                    members.Add(member);
                    any |= leads[member];
                }
                while (member != node);
                foreach (int m in members) known[m] = any;
            }

            if (frames.Count > 0)
            {
                int parent = frames.Peek().Node;
                low[parent] = Math.Min(low[parent], low[node]);
                if (known.TryGetValue(node, out bool done)) leads[parent] |= done;
            }
        }

        return known[number];

        void Reach(int n)
        {
            if (order.Count % CancellationInterval == 0) _token.ThrowIfCancellationRequested();
            int index = order.Count;
            order[n] = index;
            low[n] = index;
            open.Push(n);
            var successors = new List<int>();
            bool itself = LeadsToRound(_source.Objects[n], null, 0, successors);
            leads[n] = itself;

            // An object that leads to the round by itself needs no look further.
            frames.Push(new RoundBoundFrame(n, itself ? [] : successors));
        }
    }

    /// <summary>
    /// True when <paramref name="value"/>, read as <see cref="CopyValue"/> copies it, refers to a
    /// page, an annotation or a structure element. Other objects it refers to that may still lead
    /// there are added to <paramref name="successors"/>.
    /// </summary>
    private bool LeadsToRound(PdfObject value, string? key, int depth, List<int> successors)
    {
        // Deeper than this, CopyValue refuses the object anyway.
        if (depth > PdfParser.MaxNesting) return false;
        switch (value)
        {
            case PdfReference r:
                return ReferenceLeadsToRound(r, key, successors);
            case PdfArray a:
                foreach (PdfObject item in a.Items)
                {
                    if (LeadsToRound(item, key, depth + 1, successors)) return true;
                }

                return false;
            case PdfStream s:
                return IsTaggedXObject(s) || LeadsToRound(s.Dictionary, key, depth, successors);
            case PdfDictionary d:
                bool annotation = IsAnnotation(d);
                for (int i = 0; i < d.Count; i++)
                {
                    (string entry, PdfObject item) = d.EntryAt(i);

                    // Entries CopyDictionary leaves out lead nowhere.
                    if (annotation && (entry == "StructParent" || (entry == "Parent" && d.GetName("Subtype") == "Widget"))) continue;
                    if (LeadsToRound(item, entry, depth + 1, successors)) return true;
                }

                return false;
            default:
                return false;
        }
    }

    /// <summary>True for an XObject with a key the source's parent tree maps (ISO 32000-1, 14.7.4.4).</summary>
    private bool IsTaggedXObject(PdfStream stream)
    {
        if (SourceStructure(_token) is not { } index) return false;
        foreach (string key in XObjectStructureKeys)
        {
            if (_source.Resolve(stream.Dictionary[key]) is PdfNumber { IsInteger: true } k && k.IntegerValue is >= 0 and <= int.MaxValue && index.ParentTree.ContainsKey((int)k.IntegerValue)) return true;
        }

        return false;
    }

    /// <summary>What a reference counts for in <see cref="LeadsToRound"/>, following MapReference.</summary>
    private bool ReferenceLeadsToRound(PdfReference r, string? key, List<int> successors)
    {
        // Missing objects and page tree nodes are copied as null in every round.
        if (!_source.Objects.TryGetValue(r.Number, out PdfObject? target) || _source.IsPageTreeNode(r.Number)) return false;
        if (_source.IsPage(r.Number)) return true;
        if (SourceStructure(_token) is { } index)
        {
            // The root stays behind, or in place within the document; elements are copied with each round.
            if (r.Number == index.RootNumber) return false;
            if (index.IsElement(r.Number)) return true;
        }

        if (IsAnnotationReference(key, target)) return true;
        if (!SameDocument && _shared.ContainsKey(r.Number)) return false;
        successors.Add(r.Number);
        return false;
    }

    /// <summary>One object of the walk in <see cref="IsRoundBound"/>, with the objects it refers to and how many of them were looked at.</summary>
    private sealed class RoundBoundFrame(int node, List<int> successors)
    {
        public int Node { get; } = node;

        public List<int> Successors { get; } = successors;

        public int Next { get; set; }
    }

    private static bool IsAnnotation(PdfDictionary d) =>
        d.GetName("Type") == "Annot" || (d["Subtype"] is PdfName && d["Rect"] is not null && d["Type"] is null or PdfName { Value: "Annot" });
}
