# PdfNetStack.PdfSharp

Run code written for PDFsharp 6 on [PdfNetStack](https://www.nuget.org/packages/PdfNetStack), under
the MIT license. The package has PDFsharp's names (`XGraphics`, `XFont`, `PdfDocument`, `PdfReader`,
`XTextFormatter`) in PDFsharp's namespaces, with its own implementation behind them.

```bash
dotnet remove package PDFsharp
dotnet add package PdfNetStack.PdfSharp
```

```csharp
using PdfSharp.Drawing;
using PdfSharp.Pdf;

var document = new PdfDocument();
PdfPage page = document.AddPage();
using (XGraphics gfx = XGraphics.FromPdfPage(page))
{
    gfx.DrawString("Hello", new XFont("Arial", 20), XBrushes.Black, new XRect(0, 0, page.Width.Point, page.Height.Point), XStringFormats.Center);
}

document.Save("hello.pdf");
```

It is meant for applications that want to keep the MIT license of PDFsharp 6.2.4 and still get
updates: from 6.5.0 PDFsharp is licensed under the AGPL or commercially. New code is better served by
PdfNetStack's own API, and `document.ToPdfNetStack()` gives it for any document, to sign it, optimize
it or read its text.

## What is covered

- Drawing: `XGraphics`, pens, brushes, gradients, paths, transforms, clipping, images, `XPdfForm`,
  `XForm`, `XTextFormatter`, units, page sizes, and font resolvers.
- Documents: create, open, merge, reorder and rotate pages, bookmarks, links, annotations, forms,
  attachments, passwords and permissions, PDF/A, and the low-level `Elements`.
- Text is measured as PDFsharp 6.2.4 measures it, so lines break in the same places.

## What is not

MigraDoc, charts, bar codes, XPS, `PdfSharp.Snippets`, the digital signature and accessibility APIs
(`PdfNetStack` has its own for both), reading content as operators (`ContentReader`), trim margins, and
adding text to an `XGraphicsPath`. Code that uses them does not compile, except `AddString`, which
says so when it is called.

## What is different

- Fonts installed on the system are found without a font resolver. One you set is asked first.
- RC4 is never written: a request for it gives AES with 128 bits.
- PNG images with 1, 2, 4 or 16 bits, GIF images and more kinds of BMP are read.
- Form values are drawn at once, so `NeedAppearances` is not needed.
- Files are written compactly and always compressed.
- Several `XGraphics` may be open on a page, and pages can be taken from any open document.
- `foreach` over the fields of a form gives the fields, not references to them.

The [migration guide](https://www.jadev-corp.com/pdfnetstack/guides/migrate-from-pdfsharp/) has the
details.

This package is not made by, or connected with, empira Software or the PDFsharp project, and contains
none of their code. PDFsharp is the name of their library.
