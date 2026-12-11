---
title: Frequently asked questions
description: Answers about PdfNetStack licensing, platforms, native dependencies, lossless compression, HTML to PDF, Arabic text, PDF/A, OCR and memory use.
sidebar:
  label: FAQ
faq:
  - q: Is PdfNetStack free for commercial use?
    a: Yes. PdfNetStack is MIT licensed. On .NET 8 and later the core package has no dependencies; on .NET Standard 2.0 it uses Microsoft's System.Memory, which is also MIT. CI blocks any runtime package that is not on a reviewed license allowlist.
  - q: Does it need Ghostscript, a browser or other native binaries?
    a: No. The library, the HTML to PDF package and the command line tool are managed code and start no external process. The one exception is OCR. The optional OCR add-on and its pdfnetstack-ocr tool run their models on ONNX Runtime, and pdfnetstack ocr starts that separate tool.
  - q: Which platforms and .NET versions does it run on?
    a: .NET 8, 9, 10 and later through the net8.0 and net10.0 targets, and .NET Framework 4.6.2 to 4.8.1, Mono, Unity and .NET Core 2.0+ through netstandard2.0. CI runs the tests on Windows, Linux and macOS, on .NET Framework 4.8, .NET 8 and .NET 10.
  - q: Is it compatible with trimming and Native AOT?
    a: Yes. The net8.0 and net10.0 builds of the library are marked trim and AOT compatible, and CI publishes the command line tool with Native AOT, failing on any trim or AOT warning.
  - q: Is the compression lossless?
    a: Yes, by default. Text, vectors, fonts, images, annotations, forms, bookmarks, structure tags, metadata and attachments are carried over, and every output is compared to its source before it is returned. Lossy changes happen only when you ask for them, as JPEG requantization with JpegQuality, and from 1.1 image downsampling with MaxImageDpi and conversion of raw photographs to JPEG, both checked against the source and optionally held back by a perceptual quality gate.
  - q: How much smaller do files get?
    a: On a public corpus of 77 openly licensed PDFs, with default options, PdfNetStack saved 11.2% losslessly, against 5.7% for qpdf, and every output kept quality. On a private corpus of 1,296 real world files, the 1,003 files that were optimized went from 568.9 MiB to 469.0 MiB, 17.6% saved, with zero differing pixels at 150 DPI. Image heavy files often gain 20 to 40%. Files from producers that already use object streams gain little.
  - q: What happens with encrypted or signed PDFs?
    a: The optimizer returns signed files byte for byte, because rewriting would break the signatures. Up to 1.3 it returned encrypted files byte for byte too; from 1.4 it rewrites those that open with the empty user password or the password you pass, and encrypts the output again exactly as the source was. The editing API opens encrypted files with a password and keeps their protection on save. Saving a signed document in full invalidates its signatures; from version 1.1, SaveIncremental appends the changes after the signed bytes and keeps them valid.
  - q: Can PdfNetStack render PDF pages to images?
    a: No. Rendering pages to images is out of scope for the project. It extracts the images a page contains, and the text, but it does not rasterize pages.
  - q: Is the HTML to PDF converter a headless browser?
    a: No. PdfNetStack.Html is a layout engine written in C# with the CSS cascade, block, inline, table, flex and grid layout and paged media. It does not run JavaScript, so pages must be rendered HTML. It ships as the PdfNetStack.Html package on NuGet.
  - q: Does it handle Arabic, Indic and right to left text?
    a: Yes, from version 1.1. Text goes through the Unicode bidirectional algorithm, Unicode normalization and an OpenType shaper, so Arabic letters join and take their contextual forms, the nine major Indic scripts reorder and form their conjuncts, and right to left text copies and searches in logical order. Thai, Khmer, Myanmar and Hangul shaping are on the roadmap.
  - q: Can it create PDF/A files?
    a: Yes, from version 1.1. Saving with PdfSaveOptions.Conformance writes PDF/A-1b, 2b, 2u, 3b, 3u, 4, 4e or 4f, after checking what cannot be repaired and listing every problem at once. PdfInvoice adds Factur-X and ZUGFeRD invoice data to PDF/A-3 files, and CI validates the output with veraPDF.
  - q: Does it support long term signatures?
    a: Yes, from version 1.1. PdfNetStack signs to PAdES B-B, B-T, B-LT and B-LTA, and validates signatures against the trust anchors you supply. It makes no network calls; your application sends the timestamp requests and supplies the revocation data.
  - q: Can it make scanned PDFs searchable?
    a: Yes, with the PdfNetStack.Ocr add-on, for Latin and Arabic script. It is a separate package on NuGet, with its models in PdfNetStack.Ocr.Models. The core library also has DrawInvisibleText to lay the words of any OCR engine over a scan.
  - q: How much memory does it use?
    a: The optimizer holds the whole document in memory, and each of its workers about three times the largest decoded stream it works on, so plan from the decoded size of the images and content, not the file size. From 1.3 the default worker count follows the memory the runtime reports, a container's limit included. Measured on 1.2.0, the peak was 24 to 60 times the input file. Lower MaxDegreeOfParallelism to cut the peak, and see Memory and performance for container sizing. From version 1.1, PdfDocument.OpenOnDemand reads and edits a file of any size page by page without loading it, and SaveIncremental appends only the changes.
  - q: Can it write linearized PDFs for fast web view?
    a: Yes, from version 1.1, with Linearize in PdfOptimizerOptions or pdfnetstack optimize --linearize. The output follows ISO 32000-1 Annex F with hint tables and is verified like any other rewrite.
  - q: Can I run it on files from untrusted sources?
    a: Yes, with limits set for them. The optimizer returns signed, incrementally updated and damaged files unchanged, and encrypted ones up to 1.3, and proves every rewrite equivalent to its source. From 1.3, open and optimize files from users with PdfLimits.Untrusted, which bounds the input size, the bytes and image pixels decoded in total, the content operators, the text per page and the time per call; pass the request's cancellation token; and read PdfDocument.Diagnostics for what a limit left out. Run the work in a process or container with a memory limit as well. The HTML converter fetches nothing from the network unless you give it a resource loader.
  - q: Which version should I use today?
    a: Version 1.3.0, on NuGet. It has the optimizer, editing, drawing, fonts, forms, signatures, PDF/A, extraction, HTML to PDF, OCR, resource limits for untrusted files and the command line tools. Pages and features marked 1.4 belong to the next release; until it is on NuGet, build them from the repository.
  - q: Is PdfNetStack related to the PDFNet SDK?
    a: No. PDFNet is a commercial SDK from Apryse. PdfNetStack is an independent open source project by JADEV with no connection to it.
  - q: Who builds PdfNetStack, and how?
    a: A small team at JADEV builds it. Its maintainers are Jamal Abdelkhalek, who created it, and Ilyass Krichi; GOVERNANCE.md in the repository says how decisions and releases are made. The team develops it with AI. Trust in the output does not rest on who or what wrote a given line. Every rewrite the optimizer makes is read back and proved equivalent to its source, and you get your original bytes when the proof fails. The test suite runs on Windows, Linux and macOS, on .NET Framework 4.8, .NET 8 and .NET 10. A public corpus of 77 openly licensed PDFs runs through PdfNetStack, qpdf, MuPDF and Ghostscript in CI, and anyone can run it again. Fuzz tests feed mutated files to the optimizer on every build, and from 1.3 a fuzzing harness runs 13 entry points on pull requests and every night. Contributions are welcome under the contribution guide in the repository.
---

Short answers to the questions people ask before they adopt PdfNetStack. Each one links to the
page with the details below.

## Where to read more

- Licensing and dependencies: [About](/about/)
- Platforms and installation: [Getting started](/getting-started/)
- Compression results and method: [Compress PDF](/guides/compress-pdf/), [Benchmarks](/benchmarks/),
  [Fidelity and verification](/concepts/fidelity/)
- Encrypted, signed and damaged files: [Safety model](/concepts/safety-model/)
- Files from users of a service: [Resource limits and diagnostics](/concepts/resource-limits/) and
  [Cancellation and progress](/guides/cancellation-and-progress/)
- HTML to PDF: [HTML to PDF](/guides/html-to-pdf/) and [CSS support](/guides/html-to-pdf/css-support/)
- Arabic and right to left text: [Fonts and text](/guides/fonts-and-text/)
- PDF/A: [PDF/A](/guides/pdf-a/)
- OCR: [OCR](/guides/ocr/)
- Memory: [Memory and performance](/concepts/memory-and-performance/)
- What comes next: [Roadmap](/roadmap/)

A question that is not answered here? Ask it in the
[issues](https://github.com/JADEV-CORP/pdf.netstack/issues) of the repository.
