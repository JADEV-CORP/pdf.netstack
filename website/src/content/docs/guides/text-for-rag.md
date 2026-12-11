---
title: PDF text for RAG and search in C#
description: Read PDF text for RAG in .NET as Markdown in reading order, with hidden text left out, and a reader for Microsoft.Extensions.DataIngestion pipelines.
since: '1.4'
sidebar:
  label: Text for RAG
faq:
  - q: How do I feed PDF files to a RAG pipeline in .NET?
    a: Call PdfDocument.ReadTextAsync with PdfTextOptions.Format set to Markdown and index each page's text with its page number. With Microsoft.Extensions.DataIngestion, use PdfNetStackReader from the PdfNetStack.DataIngestion package, a preview.
  - q: Does PdfNetStack protect against prompt injection hidden in PDFs?
    a: It leaves out text a reader cannot see, such as white on white, invisible, transparent, clipped or covered text, and reports each run with its reason in PdfPageText.HiddenText. It does not judge visible text.
---

Text for search indexes and language models: each page in reading order, as Markdown or plain
text, without running headers or text nobody can see.

## Short answer

Open the document and enumerate `ReadTextAsync` with `PdfTextOptions.Format` set to `Markdown`.
Index each page's `Text` with its `PageNumber`, and log the pages whose `HiddenText` is not empty.

```csharp sample="extract-text-read.cs" region="async"
```

```bash
dotnet add package PdfNetStack
```

With Microsoft.Extensions.DataIngestion, use `PdfNetStackReader` from the
[PdfNetStack.DataIngestion](#microsoftextensionsdataingestion) package instead.

## What a page gives you

`ReadText` and `ReadTextAsync` return one `PdfPageText` per page. Each page's content is read once
for everything below.

| `PdfPageText` | Meaning |
|---|---|
| `PageNumber`, `PageIndex` | The page, from 1 for citations, and from 0 as `PdfPage.Index` |
| `Text` | The page's text in the chosen format, its blocks separated by a blank line. Empty when the page has no text |
| `Blocks` | Paragraphs, headings, list items and tables in reading order, each with its `Kind`, `Level`, plain `Text`, `Markdown`, `Bounds` and, for a table, its `Rows` of cells |
| `Words` | The words of the blocks in reading order, with their letters and boxes; a table's words row by row |
| `ReadingOrder` | `StructureTree` or `Layout`: where the page's order came from |
| `HiddenText` | Runs of text a reader cannot see, with the reason, kept or not |
| `HasOcrText` | The page has invisible text over or under an image, as a scan made searchable by OCR has |

A heading's `Level` is 1 to 6, a list item's is its nesting depth from 1, and other blocks have 0.
The pages are immutable. The document is not thread safe: do not use it from another thread while
the sequence is enumerated.

## Reading order

With `UseStructureTree` (the default), a tagged page reads in the order of the document's
structure tree (ISO 32000-1, 14.7), and its headings, list items and tables come from the tags. A
page where the tree reaches less than 75% of the text kept, and every page of an untagged
document, reads in layout order: lines top down, columns of prose one after the other.
`ReadingOrder` says which order each page got.

`ExcludeArtifacts` (the default) leaves out content marked as an artifact: running headers and
footers, page numbers, watermarks. Some producers leave running headers and page numbers untagged
instead of marking them, so on a page read in structure tree order, untagged text above or below
all of the tagged text is left out too. Headers and footers of untagged documents are kept.

## Markdown

`PdfTextFormat.Markdown` writes CommonMark with GitHub tables.

- Headings come from `H1` to `H6` tags. On untagged pages they come from the font size against
  the page's body text: 1.8 times or more is level 1, 1.4 times level 2 and 1.15 times level 3. A
  single bold line before body text is level 4.
- List items come from `LI` tags, else from lines that start with a bullet or a number label.
  Nesting comes from the tags or the indent.
- Tables come from `Table`, `TR`, `TH` and `TD` tags, else from ruled lines only: a grid of lines,
  or horizontal rules around short cells. Text in columns without lines never becomes a table.
- Links come from link annotations to http, https and mailto targets, over the words they cover.
- Text that would read as Markdown syntax is escaped, and raw HTML is never written.

`PdfTextFormat.Plain` writes the same blocks without markup: the lines of a block separated by a
line feed, and table cells by a tab.

## Hidden text

Text can be in a PDF without being visible, and a language model reads it all the same. It is a
common way to plant instructions in a document (prompt injection, OWASP LLM01:2025).
`VisibleOnly` (the default) leaves it out of `Text`, `Blocks` and `Words`, and `HiddenText` lists
each run with its reason whatever `VisibleOnly` says:

```csharp sample="extract-text-read.cs" region="hidden"
```

| `PdfHiddenTextReason` | Text that is |
|---|---|
| `InvisibleRenderMode` | drawn with text rendering mode 3 or 7, and not over or under an image |
| `Transparent` | painted with an opacity of zero (`/ca` or `/CA`) |
| `NoContrast` | in the colour of what lies under it: the white page, or a filled rectangle of the same colour |
| `ClippedAway` | outside the clipping path |
| `OutsidePage` | outside the page's crop box |
| `TooSmall` | under one point tall or wide as it appears on the page |
| `OptionalContentOff` | on a layer that is off in the document's default configuration |
| `Covered` | under an opaque filled rectangle drawn after it |
| `ReplacementText` | replacement text (`/ActualText`) far longer than the glyphs it stands for; the glyphs' own text is read instead |

The checks only err towards keeping text: a colour, shape or transparency they cannot judge counts
as visible. Invisible text over or under an image is the text layer of a scanned page: it is kept,
and `HasOcrText` is set.

## Microsoft.Extensions.DataIngestion

:::note[Preview package]
Microsoft.Extensions.DataIngestion is published as a preview only, so PdfNetStack.DataIngestion is a
preview too. It needs .NET 8 or later.
:::

```bash
dotnet add package PdfNetStack.DataIngestion --prerelease
```

`PdfNetStackReader` is an `IngestionDocumentReader`: use it wherever a pipeline takes one. Each
page becomes an `IngestionDocumentSection`. Headings become `IngestionDocumentHeader` with their
level, tables `IngestionDocumentTable` with their cells (the first row as the header), and
paragraphs and list items `IngestionDocumentParagraph`. Each element carries its Markdown, its
plain text and its page number. Images are not extracted.

```csharp sample="rag-ingestion.cs" region="reader"
```

The reader reads with `ReadTextAsync`, so the same reading order applies and the same text is left
out. Each section's metadata records what was found on the page:

| Key | Constant | Value |
|---|---|---|
| `pdfnetstack.reading_order` | `ReadingOrderKey` | `"StructureTree"` or `"Layout"` |
| `pdfnetstack.hidden_text_runs` | `HiddenTextKey` | The number of hidden runs, set only when there are any |
| `pdfnetstack.ocr_text` | `OcrTextKey` | true when the page holds the OCR text layer of a scanned image |

```csharp sample="rag-ingestion.cs" region="hidden"
```

Log those pages, or quarantine the document. Options go through the constructor: text options
first (their `Format` does not matter, since elements carry both Markdown and text), then load
options with the password and the limits for each file.

```csharp sample="rag-ingestion.cs" region="options"
```

An instance holds only its options and is safe to use from several threads at once; each read
opens its own document. The stream overload of `ReadAsync` reads from the stream's position to its
end and reads it as PDF whatever media type it is given.

## Limits

- Invisible text laid over vector drawings, as some equation and diagram exports write it, is
  reported as hidden.
- Tables on untagged pages need ruled lines. Columns of text without lines read as paragraphs.
- Scanned pages have no text until OCR adds it: see [OCR](/guides/ocr/).
- The reader for Microsoft.Extensions.DataIngestion does not extract images.

## Related

- [Extract text](/guides/extract-text/): words and letters with their positions
- [OCR](/guides/ocr/): make scans searchable first
- [Resource limits](/concepts/resource-limits/): bound what an uploaded file may cost
- API: [PdfPageText](/api/pdfnetstack/pdfpagetext/), [PdfTextOptions](/api/pdfnetstack/pdftextoptions/), [PdfTextBlock](/api/pdfnetstack/pdftextblock/), [PdfHiddenText](/api/pdfnetstack/pdfhiddentext/)
