using System.Collections;
using System.Diagnostics.CodeAnalysis;
using PdfNetStack.Documents;
using PdfSharp.Drawing;
using PdfSharp.Pdf.Advanced;

namespace PdfSharp.Pdf;

/// <summary>A PDF dictionary, with a stream of data or without. Its <see cref="Elements"/> reach anything the other classes do not cover.</summary>
public class PdfDictionary : PdfObject, IEnumerable<KeyValuePair<string, PdfItem?>>
{
    private CoreObjects.PdfStream? _stream;

    public PdfDictionary()
        : this(null, new CoreObjects.PdfDictionary(), null, null)
    {
    }

    public PdfDictionary(PdfDocument document)
        : this(document, new CoreObjects.PdfDictionary(), null, null)
    {
    }

    internal PdfDictionary(PdfDocument? owner, CoreObjects.PdfDictionary core, CoreObjects.PdfStream? stream, CoreObjects.PdfReference? reference)
        : base(owner, reference)
    {
        CoreDictionary = core;
        _stream = stream;
        Elements = new DictionaryElements(this);
    }

    public DictionaryElements Elements { get; }

    /// <summary>The data, or null when the dictionary has none. Setting it stores a copy of the other's data.</summary>
    public PdfStream? Stream
    {
        get => _stream is { } s ? new PdfStream(Owner, s) : null;
        set => CreateStream((value ?? throw new ArgumentNullException(nameof(value))).Value);
    }

    /// <summary>A copy that is in no document yet, with the same data and the same references.</summary>
    public new PdfDictionary Clone() => (PdfDictionary)Copy();

    private protected override PdfItem Copy()
    {
        var entries = (CoreObjects.PdfDictionary)Copy(CoreDictionary);
        return new PdfDictionary(Owner, entries, _stream is null ? null : new CoreObjects.PdfStream(entries, _stream.Data), null);
    }

    /// <summary>Gives the dictionary data, in place of any it had.</summary>
    public PdfStream CreateStream(byte[] value)
    {
        Compat.ThrowIfNull(value, nameof(value));
        if (_stream is null)
        {
            _stream = new CoreObjects.PdfStream(CoreDictionary, value);
            if (CoreReference is { } reference) Owner.Core.Objects[reference.Number] = _stream;
        }
        else
        {
            _stream.Data = value;
        }

        return Stream!;
    }

    internal virtual CoreObjects.PdfDictionary CoreDictionary { get; }

    internal override CoreObjects.PdfObject CoreValue => _stream ?? (CoreObjects.PdfObject)CoreDictionary;

    private protected override bool MustBeIndirect => _stream is not null;

    public IEnumerator<KeyValuePair<string, PdfItem?>> GetEnumerator() => Elements.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString() => $"<< {string.Join(" ", Elements.Select(e => $"{e.Key} {e.Value}"))} >>";

    /// <summary>The data of a dictionary.</summary>
    public sealed class PdfStream
    {
        private readonly PdfDocument? _owner;
        private readonly CoreObjects.PdfStream _core;

        internal PdfStream(PdfDocument? owner, CoreObjects.PdfStream core) => (_owner, _core) = (owner, core);

        /// <summary>The data as stored, compressed as /Filter says.</summary>
        public byte[] Value
        {
            get => _core.Data.ToArray();
            set => _core.Data = value ?? throw new ArgumentNullException(nameof(value));
        }

        public int Length => _core.EncodedLength;

        public bool IsFiltered() => _core.Dictionary["Filter"] is not null;

        /// <inheritdoc cref="TryUnfilter"/>
        public bool TryUncompress() => TryUnfilter();

        /// <summary>Compresses the data, unless it is compressed already.</summary>
        public void Zip()
        {
            if (IsFiltered()) return;
            _core.Data = new Filters.FlateDecode().Encode(Value);
            _core.Dictionary.Set("Filter", new CoreObjects.PdfName("FlateDecode"));
        }

        /// <summary>The data without its compression. An image's JPEG data stays as it is.</summary>
        public byte[] UnfilteredValue => _owner is null ? Value : _owner.Core.GetStreamData(_core);

        /// <summary>Stores the data without its compression. False when it had none.</summary>
        public bool TryUnfilter()
        {
            if (_core.Dictionary["Filter"] is null) return false;
            byte[] plain = UnfilteredValue;
            _core.Dictionary.Remove("Filter");
            _core.Dictionary.Remove("DecodeParms");
            _core.Data = plain;
            return true;
        }

        public override string ToString() => Compat.Latin1.GetString(UnfilteredValue);
    }

    /// <summary>The entries of a <see cref="PdfDictionary"/>. Keys start with a slash.</summary>
    public sealed class DictionaryElements : IEnumerable<KeyValuePair<string, PdfItem?>>
    {
        private readonly PdfDictionary _owner;

        internal DictionaryElements(PdfDictionary owner) => _owner = owner;

        private CoreObjects.PdfDictionary Core => _owner.CoreDictionary;

        public int Count => Core.Count;

        public ICollection<string> Keys => [.. Core.Keys.Select(k => "/" + k)];

        public PdfName[] KeyNames => [.. Keys.Select(k => new PdfName(k))];

        public ICollection<PdfItem?> Values => [.. this.Select(e => e.Value)];

        /// <summary>The value of a key as stored, a reference included; null when absent. Setting null removes it.</summary>
        public PdfItem? this[string key]
        {
            get => PdfItem.Wrap(Core[PdfName.Key(key)], _owner.Owner);
            set
            {
                if (value is null) Remove(key);
                else Core.Set(PdfName.Key(key), value.ToCore(_owner.Owner));
            }
        }

        public PdfItem? this[PdfName key]
        {
            get => this[key.Value];
            set => this[key.Value] = value;
        }

        private PdfItem? Follow(string key) => PdfItem.Follow(Core[PdfName.Key(key)], _owner.Owner);

        public bool ContainsKey(string key) => Core.ContainsKey(PdfName.Key(key));

        public bool TryGetValue(string key, [NotNullWhen(true)] out PdfItem? value) => (value = this[key]) is not null;

        public void Add(string key, PdfItem? value)
        {
            if (ContainsKey(key)) throw new ArgumentException($"The dictionary already has {key}.", nameof(key));
            this[key] = value;
        }

        public void Add(KeyValuePair<string, PdfItem?> item) => Add(item.Key, item.Value);

        public bool Remove(string key) => Core.Remove(PdfName.Key(key));

        public void Clear()
        {
            foreach (string key in Core.Keys.ToArray()) Core.Remove(key);
        }

        public bool Contains(KeyValuePair<string, PdfItem?> item) => this[item.Key] is { } value && value.Equals(item.Value);

        /// <summary>Stores a value under a key that has none, when the caller wants that.</summary>
        private void Default(string key, bool create, Func<PdfItem> value)
        {
            if (create && !ContainsKey(key)) this[key] = value();
        }

        public bool GetBoolean(string key) => Follow(key) is PdfBoolean { Value: true };

        /// <param name="key">The key.</param>
        /// <param name="create">True to store the default value when the key has none.</param>
        public bool GetBoolean(string key, bool create)
        {
            Default(key, create, () => new PdfBoolean(false));
            return GetBoolean(key);
        }

        public int GetInteger(string key) => Pdf.Values.Integer(Follow(key));

        /// <inheritdoc cref="GetBoolean(string, bool)"/>
        public int GetInteger(string key, bool create)
        {
            Default(key, create, () => new PdfInteger(0));
            return GetInteger(key);
        }

        public double GetReal(string key) => Pdf.Values.Real(Follow(key));

        /// <inheritdoc cref="GetBoolean(string, bool)"/>
        public double GetReal(string key, bool create)
        {
            Default(key, create, () => new PdfReal(0));
            return GetReal(key);
        }

        public string GetString(string key) => Pdf.Values.Text(Follow(key));

        /// <inheritdoc cref="GetBoolean(string, bool)"/>
        public string GetString(string key, bool create)
        {
            Default(key, create, () => new PdfString(""));
            return GetString(key);
        }

        public bool TryGetString(string key, [NotNullWhen(true)] out string? value)
        {
            value = Follow(key) is PdfString s ? s.Value : null;
            return value is not null;
        }

        /// <summary>The name with its slash, or an empty string.</summary>
        public string GetName(string key) => Pdf.Values.Name(Follow(key));

        /// <summary>The rectangle, or an empty one.</summary>
        public PdfRectangle GetRectangle(string key) =>
            Follow(key) is PdfArray { Elements.Count: 4 } a
                ? new PdfRectangle(a.Elements.GetReal(0), a.Elements.GetReal(1), a.Elements.GetReal(2), a.Elements.GetReal(3))
                : new PdfRectangle();

        /// <inheritdoc cref="GetBoolean(string, bool)"/>
        public PdfRectangle GetRectangle(string key, bool create)
        {
            Default(key, create, () => new PdfRectangle());
            return GetRectangle(key);
        }

        /// <summary>The matrix, or the one that changes nothing.</summary>
        public XMatrix GetMatrix(string key) =>
            Follow(key) is PdfArray { Elements.Count: 6 } a
                ? new XMatrix(a.Elements.GetReal(0), a.Elements.GetReal(1), a.Elements.GetReal(2), a.Elements.GetReal(3), a.Elements.GetReal(4), a.Elements.GetReal(5))
                : new XMatrix();

        public void SetMatrix(string key, XMatrix matrix)
        {
            var array = new PdfArray();
            foreach (double value in matrix.GetElements()) array.Elements.Add(new PdfReal(value));
            this[key] = array;
        }

        public DateTime GetDateTime(string key, DateTime defaultValue) =>
            Follow(key) is PdfString s && PdfText.ParseDate(s.Value) is { } date ? date.LocalDateTime : defaultValue;

        /// <summary>The value, followed through a reference.</summary>
        public PdfItem? GetValue(string key) => Follow(key);

        public PdfObject? GetObject(string key) => Follow(key) as PdfObject;

        public PdfDictionary? GetDictionary(string key) => Follow(key) as PdfDictionary;

        public PdfArray? GetArray(string key) => Follow(key) as PdfArray;

        public PdfReference? GetReference(string key) => this[key] as PdfReference;

        public void SetBoolean(string key, bool value) => this[key] = new PdfBoolean(value);

        public void SetInteger(string key, int value) => this[key] = new PdfInteger(value);

        public void SetReal(string key, double value) => this[key] = new PdfReal(value);

        public void SetString(string key, string value) => this[key] = new PdfString(value);

        /// <summary>Sets a name; the slash may be left out.</summary>
        public void SetName(string key, string value) => this[key] = PdfName.FromString(value);

        public void SetRectangle(string key, PdfRectangle rect) => this[key] = rect;

        public void SetDateTime(string key, DateTime value) => this[key] = new PdfString(PdfText.FormatDate(value));

        public void SetValue(string key, PdfItem value) => this[key] = value;

        public void SetObject(string key, PdfObject obj) => this[key] = obj;

        /// <summary>Sets a reference to an object, which is added to the document when it is not in it.</summary>
        public void SetReference(string key, PdfObject obj)
        {
            Compat.ThrowIfNull(obj, nameof(obj));
            obj.MakeIndirect(_owner.Owner ?? throw new InvalidOperationException("The dictionary belongs to no document."));
            this[key] = obj;
        }

        public void SetReference(string key, PdfReference iref) => this[key] = iref;

        public IEnumerator<KeyValuePair<string, PdfItem?>> GetEnumerator()
        {
            foreach (string key in Core.Keys.ToArray()) yield return new KeyValuePair<string, PdfItem?>("/" + key, this["/" + key]);
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
