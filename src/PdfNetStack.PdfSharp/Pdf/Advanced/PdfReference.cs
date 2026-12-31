using System.Globalization;

namespace PdfSharp.Pdf.Advanced;

/// <summary>A reference to an object of the document.</summary>
public sealed class PdfReference : PdfItem
{
    private readonly PdfDocument? _document;

    internal PdfReference(PdfDocument? document, CoreObjects.PdfReference core) => (_document, Core) = (document, core);

    internal CoreObjects.PdfReference Core { get; }

    public int ObjectNumber => Core.Number;

    public int GenerationNumber => Core.Generation;

    public PdfDocument? Document => _document;

    /// <summary>The object referred to; null when it is missing, or a bare number, name or string.</summary>
    public PdfObject? Value => Follow(Core, _document) as PdfObject;

    internal override CoreObjects.PdfObject ToCore(PdfDocument? document) =>
        document is null || _document is null || ReferenceEquals(document, _document)
            ? Core
            : throw new InvalidOperationException("The reference belongs to another document.");

    public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0} {1} R", ObjectNumber, GenerationNumber);
}

/// <summary>Direct access to the objects of a document.</summary>
public sealed class PdfInternals
{
    private readonly PdfDocument _document;

    internal PdfInternals(PdfDocument document) => _document = document;

    /// <summary>The root of the document.</summary>
    public PdfDictionary Catalog => new(_document, _document.Core.Catalog, null, null);

    /// <summary>Makes an object one of the document's own, to be used by reference.</summary>
    public void AddObject(PdfObject obj)
    {
        Compat.ThrowIfNull(obj, nameof(obj));
        if (obj.IsIndirect) throw new InvalidOperationException("The object is in a document already.");
        obj.MakeIndirect(_document);
    }

    /// <summary>Every array and dictionary stored as an object of its own.</summary>
    public PdfObject[] GetAllObjects() =>
        [.. _document.Core.Objects.Keys.ToArray().Select(n => PdfItem.Follow(new CoreObjects.PdfReference(n, 0), _document)).OfType<PdfObject>()];

    public static PdfReference? GetReference(PdfObject obj)
    {
        Compat.ThrowIfNull(obj, nameof(obj));
        return obj.Reference;
    }

    public static int GetObjectNumber(PdfObject obj) => GetReference(obj)?.ObjectNumber ?? 0;
}
