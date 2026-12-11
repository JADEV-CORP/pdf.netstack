---
title: Tagged PDF and PDF/UA in C#
description: Tag headings, paragraphs, figures, tables and links while drawing, and save PDF/UA-1 files from .NET with every failed check listed at once.
since: '1.4'
sidebar:
  label: Accessibility (PDF/UA)
faq:
  - q: Can PdfNetStack create PDF/UA documents?
    a: Yes, from version 1.4. Tag the content while drawing with PdfGraphics.BeginTag and BeginArtifact, and save with PdfSaveOptions.Accessibility set to PdfUA1. Saving repairs what has one right answer and throws listing every failed check, by Matterhorn Protocol checkpoint.
  - q: Can a file be PDF/A and PDF/UA at the same time?
    a: Yes. Set both PdfSaveOptions.Conformance and PdfSaveOptions.Accessibility. A Factur-X invoice can be PDF/A-3 and PDF/UA-1 too.
  - q: Does passing the PDF/UA checks make a document accessible?
    a: No program can prove that. The library checks what a machine can check; the reading order, the choice of tags, the quality of alternate text and colour contrast remain for a person to verify, ideally with a screen reader.
---

A tagged PDF carries a structure tree: headings, paragraphs, lists, tables and figures in reading
order, each owning the content drawn for it. Screen readers, reflow and PDF/UA rely on it.
PdfNetStack tags content while you draw it, and saves PDF/UA-1 (ISO 14289-1) files.

## Short answer

Set the title and the language, draw between `BeginTag` and `EndTag`, mark decoration with
`BeginArtifact`, use embedded fonts, and save with `Accessibility = PdfAccessibility.PdfUA1`.

```csharp sample="accessibility.cs" region="tagged"
```

## How tagging works

`PdfGraphics.BeginTag` adds a structure element and opens it: what is drawn until `EndTag` is its
content. It returns the element, to set alternate text, a language or table attributes on.

- Elements are read in the order they are added. A tag opened while another is open becomes its
  child, and the outer element resumes after `EndTag`, so a link inside a paragraph reads in
  place.
- `BeginArtifact` marks content that is not part of the text: running heads, page numbers, rules,
  backgrounds, watermarks. Assistive technology skips it. An open tag pauses until `EndArtifact`.
- Disposing the graphics closes what is still open.
- An element created with `doc.Structure.Root.Add(type)` can be opened with
  `BeginTag(element)` several times, on several pages, as a paragraph that continues on the next
  page is.
- Tags are for page content. Graphics that draw into a form refuse them with
  `InvalidOperationException`.

Tags are written on every save, with or without PDF/UA. A document that never tags writes no
tree.

## Structure types

`PdfStructureType` holds the standard types of ISO 32000-1. The ones most documents need:

| Content | Types |
|---|---|
| Divisions | `Document` (the root), `Part`, `Art`, `Sect`, `Div` |
| Headings | `H1` to `H6`, or `H` in nested sections; not both in one document |
| Text blocks | `P`, `BlockQuote`, `Caption`, `Note` |
| Lists | `L` holding `LI`, each holding `Lbl` (the bullet or number) and `LBody` |
| Tables | `Table` holding `TR` rows, or `THead`, `TBody` and `TFoot` groups of rows, with `TH` and `TD` cells |
| Inline | `Span`, `Quote`, `Link`, `Code`, `Reference` |
| Illustrations | `Figure` and `Formula`, which need alternate text |
| Fields | `Form`, holding a form field's widget |

`PdfStructureElement` sets the entries assistive technology reads:

| Property | Use |
|---|---|
| `AlternateText` | A description read in place of the content; figures and formulas need one |
| `ActualText` | The exact text the content shows, such as a word drawn as a picture |
| `ExpandedText` | The expansion of an abbreviation, such as "Value Added Tax" for "VAT" |
| `Language` | The element's language, when it differs from the document's |
| `Title`, `Id` | A title, and a unique ID; notes get an ID automatically |
| `Scope` | For a `TH` cell: the row, the column or both |
| `RowSpan`, `ColumnSpan` | For a table cell that spans rows or columns |
| `ListNumbering` | For a list: `Disc`, `Decimal`, `UpperAlpha` and the other labels |

A type of your own, such as "Subtitle", is mapped to the standard type it behaves as with
`doc.Structure.MapRole("Subtitle", PdfStructureType.P)`, then used with `BeginTag("Subtitle")`.
A standard type cannot be remapped.

## Links, annotations and form fields

A link annotation goes under its `Link` element with `AddAnnotation`, as in the sample, and needs
a description in `PdfAnnotation.Contents`. Other annotations, except form fields, go under an
`Annot` element. A form field's widget goes under a `Form` element with
`AddAnnotation(PdfWidget)`, and needs a tooltip (`PdfFieldOptions.ToolTip`) or the element's
alternate text.

## Save as PDF/UA-1

`PdfSaveOptions.Accessibility = PdfAccessibility.PdfUA1` first repairs what has one right answer:
it declares PDF/UA-1 in the XMP metadata, marks the document as tagged, tells viewers to show the
title, sets the tab order of pages with annotations to the structure order, and fills in missing
file names of embedded files. Then it checks the document, and throws `InvalidOperationException`
listing every failure, each with its Matterhorn Protocol checkpoint:

```csharp sample="accessibility.cs" region="problems"
```

```text
The document cannot be saved as PDF/UA-1:
- The document has no title: set Info.Title (Matterhorn 06-003).
- The document has no natural language: set Language, such as "en" (Matterhorn 11-001).
- The first numbered heading is H2; it must be H1 (Matterhorn 14-002).
- Figure on page 1 has no alternate text: set PdfStructureElement.AlternateText (Matterhorn 13-004).
- Content on page 1 (1 drawing operation) is neither tagged nor marked as an artifact: draw it between BeginTag and EndTag, or BeginArtifact and EndArtifact (Matterhorn 01-005).
- Font Helvetica-Bold is not embedded: draw with a PdfOpenTypeFont instead of the standard fonts (Matterhorn 31-009).
- Font Helvetica is not embedded: draw with a PdfOpenTypeFont instead of the standard fonts (Matterhorn 31-009).
```

The checks also cover:

- Headings: levels may not be skipped, and `H` and `H1` to `H6` may not be mixed.
- Tables, lists and tables of contents: what each element may hold and sit in, and a scope on
  every `TH`.
- Notes: each needs a unique ID.
- Links, annotations and form fields: inside the right element, with a description.
- Custom types: each maps to a standard type, without a loop.
- Artifacts and tagged content: neither inside the other.
- Composite fonts: each needs a ToUnicode map.
- Encryption: the permissions must include `PdfPermissions.ExtractForAccessibility`.
- Optional content and XFA forms, as far as a program can check them.

## PDF/A and PDF/UA together

`Conformance` and `Accessibility` combine: the file is checked against both and declares both in
its XMP metadata. A Factur-X invoice saved as PDF/A-3 can be PDF/UA-1 as well. See
[PDF/A](/guides/pdf-a/).

```csharp sample="accessibility.cs" region="archive"
```

## Documents you open

A document opened with a structure tree keeps it. New elements go into its `Document` element, or
into a new one after its existing elements. Merging, splitting and extracting pages keep tagged
PDFs tagged, see [Edit pages](/guides/edit-pages/).

## What the checks cannot tell

Machine checks cannot prove a file accessible. The reading order, the choice of tags, the quality
of alternate text, colour contrast and the other human checks of the Matterhorn Protocol remain
the author's to verify, ideally with a screen reader.

## Checked with veraPDF

A CI job validates PDF/UA-1 files made by the library with the veraPDF command line tool,
alone, with PDF/A-2u, and as a Factur-X invoice in PDF/A-3u.

## Limits

- PDF/UA-1 only. PDF/UA-2 is not written.
- Problems are reported, not repaired: PdfNetStack does not tag content, write alternate text or
  embed fonts for you.

## Related

- [PDF/A](/guides/pdf-a/): archive formats, and the same embedded fonts
- [Fonts and text](/guides/fonts-and-text/): embedded fonts
- [Annotations](/guides/annotations/) and [Forms](/guides/forms/)
- [HTML to PDF](/guides/html-to-pdf/): tagged output from HTML
- API: [PdfStructureTree](/api/pdfnetstack/pdfstructuretree/), [PdfStructureElement](/api/pdfnetstack/pdfstructureelement/), [PdfStructureType](/api/pdfnetstack/pdfstructuretype/), [PdfAccessibility](/api/pdfnetstack/pdfaccessibility/), [PdfSaveOptions](/api/pdfnetstack/pdfsaveoptions/)
