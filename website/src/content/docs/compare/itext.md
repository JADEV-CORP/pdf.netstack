---
title: PdfNetStack and iText compared
description: 'iText Core next to PdfNetStack for PDF work in .NET: strengths, the AGPL and commercial licenses in plain words, features, and when to pick iText.'
sidebar:
  label: iText
---

iText Core is a broad PDF library for .NET and Java, with add-ons for HTML, OCR, redaction,
complex scripts and file size optimization. PdfNetStack is an MIT licensed .NET library centred
on lossless compression and editing. Since 1.1 it also creates documents, fills forms, signs
documents, writes PDF/A, extracts text and converts HTML to PDF. This page sets the two side by side.

## What each does well

**iText.** Its README describes "a high-performance, battle-tested library that allows you to
create, adapt, inspect and maintain PDF documents": creation with a layout engine, manipulation
such as merging, digital signing, form creation and editing, PDF/A and PDF/UA, FIPS compliant
cryptography, barcodes and SVG ([repository](https://github.com/itext/itext-dotnet)). Add-ons
extend it: pdfHTML converts HTML and CSS to PDF, pdfOCR performs OCR, pdfSweep redacts,
pdfCalligraph adds scripts such as Arabic, Hebrew and Thai, pdfOptimizer reduces file size and
pdfXFA flattens XFA forms ([repository](https://github.com/itext/itext-dotnet)). pdfOptimizer has
preset profiles, one of them lossless, and can revert a file or image that grew
([pdfOptimizer](https://itextpdf.com/products/compress-pdf-pdfoptimizer)). pdfOCR runs Tesseract 4
or ONNX models: docTR, plus PaddleOCR and EasyOCR since pdfOCR 5.0.0
([pdfOCR](https://itextpdf.com/products/pdf-ocr-text-recognition)). iText Core lists PDF/UA-1 and
PDF/UA-2 among its accessibility standards ([iText Core](https://itextpdf.com/products/itext-core)).
Text extraction is part of the kernel API
([PdfTextExtractor](https://api.itextpdf.com/iText/dotnet/9.8.1/classi_text_1_1_kernel_1_1_pdf_1_1_canvas_1_1_parser_1_1_pdf_text_extractor.html)).

**PdfNetStack.** By default it makes existing PDFs smaller without changing a rendered pixel, and
proves every output equivalent to its source before returning it
([compression](/guides/compress-pdf/), [fidelity](/concepts/fidelity/)). Version 1.0 edits,
merges, splits and encrypts documents. Version 1.1 adds a drawing canvas, embedded OpenType fonts
with Arabic and right to left shaping, forms, PAdES B-B to B-LTA signatures, PDF/A output, text and
image extraction, HTML and CSS to PDF, OCR and opt-in lossy image options. Version 1.2 adds
hyphenation and a Tesseract OCR engine. Version 1.3 adds resource limits for a whole document,
for files from untrusted sources. Version 1.4 adds text and
Markdown for language models, signing with a key held outside the process and PDF/UA-1 output. Version
1.5 adds a package that runs code written for PDFsharp 6. All six versions are on NuGet.

## Licensing in plain words

- **iText.** Dual licensed: AGPL-3.0 or a commercial license
  ([repository](https://github.com/itext/itext-dotnet)). iText's AGPL page says: "You may not
  deploy it on a network without disclosing the full source code of your own applications under
  the AGPL license." The same page says you must disclose changes to iText, include the iText
  copyright and the AGPL license in output file metadata, and keep the producer line in every PDF
  created or manipulated with iText. "If you cannot comply with the AGPLv3 terms, we offer
  commercial licensing options" ([iText AGPL page](https://itextpdf.com/how-buy/AGPLv3-license)).
  The pdfHTML package on NuGet also gives the AGPL as its license
  ([NuGet](https://www.nuget.org/packages/itext.pdfhtml/6.3.4)).
- **iText add-ons.** pdfHTML, pdfSweep and pdfOCR are open source add-ons that "can be used for
  free under the AGPL conditions". pdfCalligraph, pdfOptimizer and pdfXFA are closed source and
  need a commercial license: "The closed-source iText Core add-ons are commercially licensed"
  ([iText Suite](https://itextpdf.com/products/itext-suite)).
- **PdfNetStack.** MIT for its code, in every package. The packages that bundle the OCR models
  (`PdfNetStack.Ocr.Models`, `PdfNetStack.Ocr.Tool`) add Apache-2.0 for the models, and
  `PdfNetStack.Hyphenation` keeps the permissive terms of each pattern set, listed in its license
  file.

Read each license yourself, or ask your counsel, before you decide. This page is not legal advice.

## Features

| | PdfNetStack | iText Core 9.8.1.1 and add-ons |
|---|---|---|
| License | MIT | AGPL-3.0 or commercial; some add-ons commercial only |
| Targets | .NET 8 and 10, .NET Standard 2.0 | .NET Framework 4.6.1, .NET Standard 2.0 |
| Create documents | 1.1: canvas, fonts, paragraphs | Yes, with a layout engine |
| Edit and merge | 1.0 | Yes |
| Compress existing PDFs | 1.0, lossless by default; 1.1 adds opt-in lossy image options | pdfOptimizer add-on, commercial license only, with a lossless profile |
| Equivalence check of the output | Yes, on by default | Not listed |
| Forms | 1.1: create, fill, flatten | Yes |
| XFA forms | No | pdfXFA add-on, commercial license only, flattens them |
| Digital signatures | 1.1: PAdES B-B to B-LTA, sign and validate | Yes |
| PDF/A | 1.1: PDF/A-1b, 2b, 2u, 3b, 3u, 4, 4e, 4f | Yes |
| PDF/UA | Not claimed; tagged PDF from HTML (1.1) | PDF/UA-1 and PDF/UA-2 |
| Text extraction | 1.1 | Yes |
| HTML to PDF | 1.1, `PdfNetStack.Html` | pdfHTML add-on |
| OCR | 1.1: `PdfNetStack.Ocr` package; 1.2: Tesseract engine | pdfOCR add-on: Tesseract 4 or ONNX models |
| Redaction | No | pdfSweep add-on |
| Arabic and right to left text | 1.1, built in | pdfCalligraph add-on, commercial license only |
| Barcodes | No | Yes |

Sources for the iText column: [repository](https://github.com/itext/itext-dotnet),
[NuGet](https://www.nuget.org/packages/itext/9.8.1.1) (target frameworks of the package),
add-ons on NuGet ([pdfHTML](https://www.nuget.org/packages/itext.pdfhtml),
[pdfOCR](https://www.nuget.org/packages/itext.pdfocr.tesseract4),
[pdfOCR ONNX](https://www.nuget.org/packages/itext.pdfocr.onnx.cpu),
[pdfSweep](https://www.nuget.org/packages/itext.pdfsweep),
[pdfCalligraph](https://www.nuget.org/packages/itext.pdfcalligraph)),
[pdfOptimizer](https://itextpdf.com/products/compress-pdf-pdfoptimizer),
[pdfXFA](https://itextpdf.com/products/flatten-pdf-pdfxfa),
[pdfOCR product page](https://itextpdf.com/products/pdf-ocr-text-recognition),
[iText Core](https://itextpdf.com/products/itext-core) (PDF/UA),
[iText Suite](https://itextpdf.com/products/itext-suite) (add-on licenses),
[PdfTextExtractor](https://api.itextpdf.com/iText/dotnet/9.8.1/classi_text_1_1_kernel_1_1_pdf_1_1_canvas_1_1_parser_1_1_pdf_text_extractor.html).
"Not listed" means the feature is not in the product's own documentation on the check date.

## When to pick iText

- You need a feature PdfNetStack does not have: redaction, PDF/UA, XFA flattening or barcodes.
  XFA flattening needs the commercial license.
- The AGPL fits your project, or a commercial license suits you.
- You share code or knowledge with a Java team, since iText Core also exists for Java
  ([iText for Java](https://github.com/itext/itext-java)).

## When to pick PdfNetStack

- You want MIT licensing, with no source disclosure or producer line obligations.
- You need to shrink existing PDFs losslessly, with a proof that the output matches the input.
- You want Arabic and right to left shaping, HTML to PDF, text extraction and OCR from one project
  under permissive licenses.

## Related

- [Compare overview](/compare/)
- [Digital signatures](/guides/signatures/)
- [HTML to PDF](/guides/html-to-pdf/)

Product names are trademarks of their respective owners, mentioned for reference only, without
affiliation or endorsement.

Checked on 2026-12-11.
