using System.Xml;

namespace PdfNetStack.Optimization;

/// <summary>
/// Reads the PDF/A part an XMP packet declares (ISO 19005-1, 6.7.11): pdfaid:part, an attribute
/// of an rdf:Description or an element of its own. The identification schema is found by its
/// namespace, whatever prefix the packet binds to it, and also under the pdfaid prefix whatever
/// it is bound to, as before. Prefixes are resolved here rather than by the parser, so a packet
/// that leaves another schema's prefix undeclared is still read. No DTD is allowed and nothing
/// external is resolved; the packet is as large as its stream decoded within the decode limit.
/// </summary>
internal static class XmpConformance
{
    private const string IdentificationNamespace = "http://www.aiim.org/pdfa/ns/id/";
    private const string IdentificationPrefix = "pdfaid";

    /// <summary>
    /// True when the packet declares PDF/A-1, false when it was read through and declares another
    /// part or none, and null when it cannot be read well enough to tell.
    /// </summary>
    public static bool? DeclaresPartOne(ReadOnlyMemory<byte> xmp)
    {
        byte[] bytes = xmp.ToArray();
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            using var reader = new XmlTextReader(stream)
            {
                Namespaces = false,
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                WhitespaceHandling = WhitespaceHandling.Significant,
            };

            // The bindings each open element adds, innermost last; null where it adds none.
            var scopes = new List<Dictionary<string, string>?>();
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.EndElement)
                {
                    scopes.RemoveAt(scopes.Count - 1);

                    // Whatever follows the packet's root element, padding or not, is not read.
                    if (scopes.Count == 0) return false;
                    continue;
                }

                if (reader.NodeType != XmlNodeType.Element) continue;
                bool empty = reader.IsEmptyElement;
                scopes.Add(Bindings(reader));

                // pdfaid:part="1" on the element, or <pdfaid:part>1</pdfaid:part>.
                for (bool more = reader.MoveToFirstAttribute(); more; more = reader.MoveToNextAttribute())
                {
                    if (IsPart(reader.Name, scopes, element: false) && IsOne(reader.Value)) return true;
                }

                reader.MoveToElement();
                if (IsPart(reader.Name, scopes, element: true))
                {
                    // A part with no text, or with markup in it, is not one that can be read.
                    if (empty || Text(reader) is not { } part) return null;
                    if (IsOne(part)) return true;
                    empty = true;
                }

                // An empty element, or a part read to its end, closes its own scope.
                if (empty)
                {
                    scopes.RemoveAt(scopes.Count - 1);
                    if (scopes.Count == 0) return false;
                }
            }

            return null;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>The namespace prefixes an element binds, or null when it binds none.</summary>
    private static Dictionary<string, string>? Bindings(XmlTextReader reader)
    {
        Dictionary<string, string>? bindings = null;
        for (bool more = reader.MoveToFirstAttribute(); more; more = reader.MoveToNextAttribute())
        {
            string name = reader.Name;
            if (name == "xmlns") (bindings ??= new(StringComparer.Ordinal))[""] = reader.Value;
            else if (name.StartsWith("xmlns:", StringComparison.Ordinal)) (bindings ??= new(StringComparer.Ordinal))[name.Substring(6)] = reader.Value;
        }

        reader.MoveToElement();
        return bindings;
    }

    /// <summary>
    /// True for the part property of the identification schema. An unprefixed attribute is in
    /// no namespace; an unprefixed element is in the default one.
    /// </summary>
    private static bool IsPart(string name, List<Dictionary<string, string>?> scopes, bool element)
    {
        int colon = name.IndexOf(':');
        string prefix = colon > 0 ? name.Substring(0, colon) : "";
        if (name.Substring(colon + 1) != "part" || (prefix.Length == 0 && !element)) return false;
        return prefix == IdentificationPrefix || Resolve(prefix, scopes) == IdentificationNamespace;
    }

    private static string? Resolve(string prefix, List<Dictionary<string, string>?> scopes)
    {
        for (int i = scopes.Count - 1; i >= 0; i--)
        {
            if (scopes[i] is { } bindings && bindings.TryGetValue(prefix, out string? uri)) return uri;
        }

        return null;
    }

    private static bool IsOne(string part) => part.Trim() == "1";

    /// <summary>The text of the element the reader is on, read to its end tag; null when it holds an element.</summary>
    private static string? Text(XmlTextReader reader)
    {
        var text = new System.Text.StringBuilder();
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace:
                    text.Append(reader.Value);
                    break;
                case XmlNodeType.EndElement:
                    return text.ToString();
                case XmlNodeType.Element:
                    return null;
            }
        }

        return null;
    }
}
