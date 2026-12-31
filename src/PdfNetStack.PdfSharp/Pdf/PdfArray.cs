using System.Collections;
using PdfSharp.Pdf.Advanced;

namespace PdfSharp.Pdf;

/// <summary>A PDF array.</summary>
public class PdfArray : PdfObject, IEnumerable<PdfItem>
{
    private readonly CoreObjects.PdfArray _core;

    public PdfArray()
        : this(null, new CoreObjects.PdfArray(), null)
    {
    }

    public PdfArray(PdfDocument document)
        : this(document, new CoreObjects.PdfArray(), null)
    {
    }

    public PdfArray(PdfDocument document, params PdfItem[] items)
        : this(document)
    {
        Compat.ThrowIfNull(items, nameof(items));
        foreach (PdfItem item in items) Elements.Add(item);
    }

    internal PdfArray(PdfDocument? owner, CoreObjects.PdfArray core, CoreObjects.PdfReference? reference)
        : base(owner, reference)
    {
        _core = core;
        Elements = new ArrayElements(this);
    }

    public ArrayElements Elements { get; }

    internal override CoreObjects.PdfObject CoreValue => _core;

    /// <summary>A copy that is in no document yet, with the same references.</summary>
    public new PdfArray Clone() => (PdfArray)Copy();

    private protected override PdfItem Copy() => new PdfArray(Owner, (CoreObjects.PdfArray)Copy(_core), null);

    public IEnumerator<PdfItem> GetEnumerator() => Elements.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString() => $"[{string.Join(" ", Elements.Select(e => e.ToString()))}]";

    /// <summary>The items of a <see cref="PdfArray"/>.</summary>
    public sealed class ArrayElements : IEnumerable<PdfItem>
    {
        private readonly PdfArray _owner;

        internal ArrayElements(PdfArray owner) => _owner = owner;

        private CoreObjects.PdfArray Core => _owner._core;

        public int Count => Core.Count;

        public PdfItem[] Items => [.. this];

        public PdfItem this[int index]
        {
            get => PdfItem.Wrap(Core[index], _owner.Owner)!;
            set
            {
                Compat.ThrowIfNull(value, nameof(value));
                Core[index] = value.ToCore(_owner.Owner);
            }
        }

        private PdfItem? Follow(int index) => PdfItem.Follow(Core[index], _owner.Owner);

        public bool GetBoolean(int index) => Follow(index) is PdfBoolean { Value: true };

        public int GetInteger(int index) => Values.Integer(Follow(index));

        public double GetReal(int index) => Values.Real(Follow(index));

        public string GetString(int index) => Values.Text(Follow(index));

        public string GetName(int index) => Values.Name(Follow(index));

        public PdfObject? GetObject(int index) => Follow(index) as PdfObject;

        public PdfDictionary? GetDictionary(int index) => Follow(index) as PdfDictionary;

        public PdfArray? GetArray(int index) => Follow(index) as PdfArray;

        public PdfReference? GetReference(int index) => this[index] as PdfReference;

        public void Add(PdfItem value)
        {
            Compat.ThrowIfNull(value, nameof(value));
            Core.Add(value.ToCore(_owner.Owner));
        }

        public void Insert(int index, PdfItem value)
        {
            Compat.ThrowIfNull(value, nameof(value));
            Core.Insert(index, value.ToCore(_owner.Owner));
        }

        public void RemoveAt(int index) => Core.RemoveAt(index);

        /// <summary>The place of a name, number, string or reference with the same value, or of the same array or dictionary; -1 when it is not there.</summary>
        public int IndexOf(PdfItem value)
        {
            Compat.ThrowIfNull(value, nameof(value));
            CoreObjects.PdfObject wanted = value is PdfObject { IsIndirect: false } o ? o.CoreValue : value.ToCore(null);
            for (int i = 0; i < Count; i++)
            {
                if (ReferenceEquals(Core[i], wanted) || (Core[i] is not (CoreObjects.PdfArray or CoreObjects.PdfDictionary) && Core[i].ToString() == wanted.ToString() && Core[i].GetType() == wanted.GetType())) return i;
            }

            return -1;
        }

        public bool Contains(PdfItem value) => IndexOf(value) >= 0;

        public bool Remove(PdfItem item)
        {
            int index = IndexOf(item);
            if (index >= 0) RemoveAt(index);
            return index >= 0;
        }

        public void Clear() => Core.Clear();

        public IEnumerator<PdfItem> GetEnumerator()
        {
            for (int i = 0; i < Count; i++) yield return this[i];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

/// <summary>Reads simple values; an absent or different one gives 0 or an empty string.</summary>
internal static class Values
{
    public static int Integer(PdfItem? item) => item switch
    {
        PdfInteger i => i.Value,
        PdfReal r => (int)r.Value,
        _ => 0,
    };

    public static double Real(PdfItem? item) => item switch
    {
        PdfInteger i => i.Value,
        PdfReal r => r.Value,
        _ => 0,
    };

    public static string Text(PdfItem? item) => item switch
    {
        PdfString s => s.Value,
        PdfName n => n.Value,
        _ => "",
    };

    public static string Name(PdfItem? item) => item is PdfName n ? n.Value : "";
}
