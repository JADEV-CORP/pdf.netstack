using System.Globalization;
using PdfSharp.Pdf.Advanced;

namespace PdfSharp.Pdf;

/// <summary>A value of the PDF file: a number, a name, a dictionary.</summary>
public abstract class PdfItem
{
    private protected PdfItem()
    {
    }

    /// <summary>A copy: of an array or dictionary with everything in it, up to the objects it refers to. Other items never change and are their own copy.</summary>
    public PdfItem Clone() => Copy();

    private protected virtual PdfItem Copy() => this;

    /// <summary>A copy of a value, up to the objects it refers to.</summary>
    internal static CoreObjects.PdfObject Copy(CoreObjects.PdfObject value)
    {
        switch (value)
        {
            case CoreObjects.PdfArray array:
                var items = new CoreObjects.PdfArray();
                foreach (CoreObjects.PdfObject item in array) items.Add(Copy(item));
                return items;
            case CoreObjects.PdfDictionary dictionary:
                var entries = new CoreObjects.PdfDictionary();
                foreach (KeyValuePair<string, CoreObjects.PdfObject> entry in dictionary) entries.Set(entry.Key, Copy(entry.Value));
                return entries;
            default:
                return value;
        }
    }

    /// <summary>What to store in an array or dictionary of <paramref name="document"/>.</summary>
    internal abstract CoreObjects.PdfObject ToCore(PdfDocument? document);

    /// <summary>The value as this library's type; null for an absent or null value.</summary>
    internal static PdfItem? Wrap(CoreObjects.PdfObject? value, PdfDocument? document) => value switch
    {
        null or CoreObjects.PdfNull => null,
        CoreObjects.PdfBoolean b => new PdfBoolean(b.Value),
        CoreObjects.PdfNumber { IsInteger: true, IntegerValue: >= int.MinValue and <= int.MaxValue } n => new PdfInteger((int)n.IntegerValue),
        CoreObjects.PdfNumber n => new PdfReal(n.ToDouble()),
        CoreObjects.PdfName n => new PdfName("/" + n.Value),
        CoreObjects.PdfString s => new PdfString(s),
        CoreObjects.PdfArray a => new PdfArray(document, a, null),
        CoreObjects.PdfDictionary d => new PdfDictionary(document, d, null, null),
        CoreObjects.PdfStream s => new PdfDictionary(document, s.Dictionary, s, null),
        CoreObjects.PdfReference r => new PdfReference(document, r),
        _ => null,
    };

    /// <summary>As <see cref="Wrap"/>, following a reference to the object it leads to.</summary>
    internal static PdfItem? Follow(CoreObjects.PdfObject? value, PdfDocument? document)
    {
        if (value is not CoreObjects.PdfReference reference || document is null) return Wrap(value, document);
        return document.Core.Resolve(reference) switch
        {
            CoreObjects.PdfArray a => new PdfArray(document, a, reference),
            CoreObjects.PdfDictionary d => new PdfDictionary(document, d, null, reference),
            CoreObjects.PdfStream s => new PdfDictionary(document, s.Dictionary, s, reference),
            var other => Wrap(other, document),
        };
    }
}

/// <summary>A PDF boolean.</summary>
public sealed class PdfBoolean(bool value) : PdfItem
{
    public PdfBoolean()
        : this(false)
    {
    }

    public bool Value { get; } = value;

    internal override CoreObjects.PdfObject ToCore(PdfDocument? document) => CoreObjects.PdfBoolean.Get(Value);

    public override string ToString() => Value ? "true" : "false";
}

/// <summary>A PDF number.</summary>
public abstract class PdfNumber : PdfItem
{
    private protected PdfNumber()
    {
    }
}

/// <summary>A PDF integer.</summary>
public sealed class PdfInteger(int value) : PdfNumber
{
    public PdfInteger()
        : this(0)
    {
    }

    public int Value { get; } = value;

    internal override CoreObjects.PdfObject ToCore(PdfDocument? document) => CoreObjects.PdfNumber.FromInteger(Value);

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>A PDF real number.</summary>
public sealed class PdfReal(double value) : PdfNumber
{
    public PdfReal()
        : this(0)
    {
    }

    public double Value { get; } = value;

    internal override CoreObjects.PdfObject ToCore(PdfDocument? document) => CoreObjects.PdfNumber.FromDouble(Value);

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>A PDF name. Its value starts with a slash.</summary>
public sealed class PdfName : PdfItem
{
    public PdfName()
        : this("/")
    {
    }

    public PdfName(string value)
    {
        Compat.ThrowIfNull(value, nameof(value));
        if (value.Length == 0 || value[0] != '/') throw new ArgumentException("A PDF name starts with a slash.", nameof(value));
        Value = value;
    }

    public static PdfName Empty { get; } = new();

    public string Value { get; }

    internal static string Key(string name)
    {
        Compat.ThrowIfNullOrEmpty(name, nameof(name));
        return name[0] == '/' ? name.Substring(1) : throw new ArgumentException($"A PDF key starts with a slash: '/{name}'.", nameof(name));
    }

    public static string AddSlash(string value) => value is ['/', ..] ? value : "/" + value;

    public static string RemoveSlash(string value) => value is ['/', ..] ? value.Substring(1) : value;

    public static PdfName FromString(string name) => new(AddSlash(name));

    internal override CoreObjects.PdfObject ToCore(PdfDocument? document) => new CoreObjects.PdfName(Value.Substring(1));

    public static bool operator ==(PdfName? name, string? str) => name?.Value == str;

    public static bool operator !=(PdfName? name, string? str) => !(name == str);

    public override bool Equals(object? obj) => obj is PdfName other ? Value == other.Value : obj is string text && Value == text;

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}

/// <summary>A PDF string.</summary>
public sealed class PdfString : PdfItem
{
    private readonly CoreObjects.PdfString _core;

    public PdfString()
        : this("")
    {
    }

    public PdfString(string value)
        : this(CoreObjects.PdfString.FromText(value))
    {
    }

    /// <summary>The encoding is chosen from the text, whatever is asked for.</summary>
    public PdfString(string value, PdfStringEncoding encoding)
        : this(value)
    {
    }

    internal PdfString(CoreObjects.PdfString core)
    {
        _core = core;
        Value = core.ToText();
    }

    public string Value { get; }

    public int Length => Value.Length;

    internal override CoreObjects.PdfObject ToCore(PdfDocument? document) => _core;

    /// <summary>The text in parentheses, as it stands in a file. <see cref="Value"/> is the text alone.</summary>
    public override string ToString() => $"({Value})";
}

/// <summary>An array or dictionary, which can be an object of its own that others refer to.</summary>
public abstract class PdfObject : PdfItem
{
    private protected PdfObject(PdfDocument? owner, CoreObjects.PdfReference? reference)
    {
        Owner = owner!;
        CoreReference = reference;
    }

    /// <summary>The document the object belongs to; null while it belongs to none.</summary>
    public virtual PdfDocument Owner { get; internal set; }

    /// <summary>True when the object is stored on its own and used by reference.</summary>
    public bool IsIndirect => CoreReference is not null;

    /// <summary>The reference to the object, or null when it is stored inside another.</summary>
    public PdfReference? Reference => CoreReference is { } r ? new PdfReference(Owner, r) : null;

    internal virtual CoreObjects.PdfReference? CoreReference { get; private set; }

    /// <summary>The object's value.</summary>
    internal abstract CoreObjects.PdfObject CoreValue { get; }

    /// <summary>True for a value that a PDF file can only hold as an object of its own.</summary>
    private protected virtual bool MustBeIndirect => false;

    internal override CoreObjects.PdfObject ToCore(PdfDocument? document)
    {
        if (CoreReference is { } reference)
        {
            return document is null || ReferenceEquals(document, Owner)
                ? reference
                : throw new InvalidOperationException("The object belongs to another document.");
        }

        if (!MustBeIndirect) return CoreValue;
        MakeIndirect(document ?? throw new InvalidOperationException("Add the object to a document first."));
        return CoreReference!;
    }

    internal void MakeIndirect(PdfDocument document)
    {
        if (CoreReference is not null) return;
        Owner = document;
        CoreReference = document.Core.AddObject(CoreValue);
    }

    public override string ToString() => CoreValue.ToString() ?? "";
}
