---
title: PDF compression benchmarks
description: PdfNetStack compression next to qpdf and Ghostscript on a public corpus with defaults, and on a private corpus of 1,296 PDFs, with how to reproduce it.
sidebar:
  label: Benchmarks
---

What the optimizer saves on a public corpus that anyone can download, next to qpdf and
Ghostscript, what it saved on a larger private corpus, and how to run the same measurement
yourself.

## Short answer

On the public corpus of 77 openly licensed PDFs, with the library defaults, PdfNetStack saved
12.3% losslessly and every output kept quality. qpdf 12.4.2 saved 5.7%, and 17 of its 76 outputs
lost something: signatures that no longer verify, usage rights, PDF/A conformance or an
outline. On the 59 files where both keep quality, PdfNetStack's output is 7% smaller. The
`Balanced` preset saves 22.5% and every output keeps quality. On a mixed private corpus of 1,296
files (569 MiB), PdfNetStack 1.0 with default options optimized 1,003 files from 568.9 MiB to
469.0 MiB, 17.6% saved, with zero verification failures.

## Against qpdf and Ghostscript

[tools/compare_optimizers.py](https://github.com/JADEV-CORP/pdf.netstack/blob/main/tools/compare_optimizers.py)
runs every file of the public corpus through PdfNetStack, qpdf, MuPDF and Ghostscript, and
scores each output against its original:

- **Size**, as the tool wrote it. A tool that makes a file larger is charged for it.
- **Rendering.** PDFium renders the first pages and the last page of both at 100 dpi: same page
  count, geometry and text, and a lowest SSIM of at least 0.95.
- **What it kept.** Tags, form fields, outlines, attachments, annotations and signatures, as
  PDFium counts them. A signed file whose bytes were rewritten has lost its signatures, and a form
  with Adobe Reader usage rights (`/Perms /UR3`) has lost them. A file that conforms to the PDF/A
  part it declares must still conform: veraPDF validates both in CI.

PdfNetStack runs with the library defaults, as an application that calls `PdfOptimizer.Optimize`
without options gets them, as the Native AOT command line tool on one thread, so start up does
not count and qpdf, which uses one thread, is matched. Version 1.4.1, measured by CI on 28 December
2026 with qpdf 12.4.2 and Ghostscript 10.02.1, on the 76 files PDFium can open (196.6 MiB):

| Tool | Kind | Saved | Outputs that keep quality | Lost a feature |
|---|---|---:|---:|---:|
| PdfNetStack, defaults | lossless | 12.3% | 76 of 76 | 0 |
| qpdf | lossless | 5.7% | 59 of 76 | 17 |
| PdfNetStack, `Balanced` preset | lossy | 22.5% | 76 of 76 | 0 |
| PdfNetStack, `Smallest` preset | lossy | 34.3% | 73 of 76 | 0 |
| Ghostscript, `/printer` | lossy | -53.1% | 18 of 76 | 34 |
| Ghostscript, `/ebook` | lossy | 21.8% | 18 of 76 | 34 |

Head to head, only on the files where both outputs keep quality, so neither side wins by damaging
a file:

| PdfNetStack | Other | Files | PdfNetStack total | Other total | PdfNetStack smaller on | Larger on |
|---|---|---:|---:|---:|---:|---:|
| Defaults | qpdf | 59 | 135.1 MiB | 145.6 MiB | 48 | 11 |
| `Balanced` | Ghostscript `/printer` | 18 | 10.0 MiB | 11.9 MiB | 16 | 2 |
| `Smallest` | Ghostscript `/ebook` | 17 | 8.8 MiB | 11.0 MiB | 13 | 4 |

What the numbers hide:

- qpdf's 17 outputs below the bar: the signatures of 6 files no longer verify, 2 forms lost their
  usage rights, 8 files no longer conform to the PDF/A part they declare (veraPDF), and a damaged
  file lost its outline.
- The 11 files where qpdf is smaller are all files PdfNetStack keeps as they are by default: 7
  with incremental updates (flattening discards the earlier revisions, so it waits for
  `AllowIncrementalUpdates`), 1 that needed repair, and 3 where its rewrite saved less than the 1%
  `MinSavingPercent`.
- With `AllowIncrementalUpdates`, the 7 files with incremental updates go from 7.2 MiB to 4.9 MiB
  and all keep quality. The report lists them in a table of their own.
- PdfNetStack's lossless run took 43 s and qpdf's 25 s, one thread each. PdfNetStack's time
  includes the proof of every output.

The weekly CI run adds MuPDF (`mutool clean`) and validates PDF/A with veraPDF; its report is the
`compare-report` artifact of the Corpus benchmark workflow. To run it yourself:

```bash
pip install pypdfium2 numpy
python tools/fetch_corpus.py --cache artifacts/corpus/files
dotnet publish src/PdfNetStack.Cli -c Release -f net10.0 -r linux-x64 -p:NativeAot=true -o artifacts/aot
python tools/compare_optimizers.py --cache artifacts/corpus/files --tool artifacts/aot/PdfNetStack.Tool
```

## Public corpus, every release

CI downloads the documents listed in
[eng/corpus/manifest.json](https://github.com/JADEV-CORP/pdf.netstack/blob/main/eng/corpus/manifest.json):
public domain and openly licensed PDFs such as NIST and NASA publications, arXiv papers,
government gazettes and test files from other PDF projects. They are never committed. The run
happens every week, on demand, and for every version tag, when the report is attached to the
GitHub release.

Each file runs in its own process under three profiles. To measure the engine on as many files
as possible, all three also rewrite files with incremental updates or that needed repair, and keep
any rewrite that is not larger; the comparison above uses the true defaults.

- **Lossless.** The default passes.
- **Balanced.** The preset of that name: palettes for drawings and screenshots, JPEG quality 75 at
  full resolution, behind an SSIM gate of 0.95.
- **Lossy.** JPEG quality 75, downsampling to 150 dpi, photographs to JPEG and progressive JPEG,
  behind the same gate.

Every kept rewrite is checked again with `PdfEquivalence`, the text of every page and every image
are compared with the original, and PDFium renders the first pages and the last page of both. A
lossless rewrite must render identically.

Release 1.1.0, 5 November 2026, on a 4 core Linux runner:

| Profile | Documents optimized | Input | Output | Saved | Optimizer time |
|---|---:|---:|---:|---:|---:|
| Lossless | 65 of 77 | 196.6 MiB | 172.9 MiB | 12.1% | 44.4 s |
| Balanced | 65 of 77 | 196.6 MiB | 150.6 MiB | 23.4% | 154.5 s |
| Lossy | 65 of 77 | 196.6 MiB | 138.6 MiB | 29.5% | 497.4 s |

Zero failures across the 77 documents. The 12 documents kept as they are were signed or encrypted
files, which the optimizer never rewrites. The report with every document, its time, memory and
render result is attached to the
[1.1.0 release](https://github.com/JADEV-CORP/pdf.netstack/releases/tag/v1.1.0) as
`corpus-report.md` and `corpus-report.json`.

To run it yourself:

```bash
pip install pypdfium2 numpy
python tools/fetch_corpus.py --cache artifacts/corpus/files
dotnet build tools/PdfNetStack.CorpusRunner -c Release
python tools/corpus_bench.py --cache artifacts/corpus/files --out artifacts/corpus/report
```

## Private corpus

- **Corpus.** 1,296 files, 569 MiB: invoices, reports, manuals, scanned documents, presentations
  and a 631 page spare parts catalogue. The corpus is not public.
- **Machine.** An 8 core Windows machine.
- **Options.** Defaults: lossless, `CompressionEffort.Maximum`, verification on, 1% minimum saving.
  A second run added `AllowIncrementalUpdates` and `AllowRepairedFiles`.
- **Lossless** means a conforming reader cannot tell the output from the input: same pages,
  content, fonts, images, annotations, forms, bookmarks, structure, metadata and attachments.
- **Verified** means the optimizer parsed its own output and proved it equivalent to the source,
  object by object, with every stream compared after decoding and JPEG images compared by DCT
  coefficient. A file that fails is returned unchanged and counted as a verification failure. See
  [Fidelity and verification](/concepts/fidelity/).
- **Render check.** Independent of the verifier: both files rendered with PDFium at 150 DPI,
  compared pixel for pixel, with page count, geometry and extracted text per page.

The figures are those published with version 1.0.0, in October 2026, and cover the lossless
passes only. The lossy profiles are measured on the public corpus above.

### Results

| | |
|---|---|
| Optimized | 1,003 files, total size 568.9 MiB to 469.0 MiB (17.6% saved) |
| Returned unchanged | 38 below the 1% threshold, 130 refused by the safety rules, 125 not PDFs (empty or resource fork files) |
| Verification failures | 0 |
| Throughput | about 65 s for the whole corpus, 8 to 9 MB/s, lossless JPEG re-encoding included |
| With `AllowIncrementalUpdates` and `AllowRepairedFiles` | 1,118 files optimized, 20.1% saved |
| Render check | 1,118 documents, 2,161 pages, zero differing pixels, identical extracted text |

The 631 page catalogue, 72.6 MiB of CAD drawings already Flate compressed: 6,075 duplicate objects
merged, 3.1% saved, about 5 seconds with all cores, peak working set about 690 MB. Image heavy
files gain the most, often 20 to 40%, mostly from PNG prediction on raw images. Files from
producers that already use object streams have little left to gain losslessly.

Editing was checked the same way: every document in the corpus was rebuilt by importing all of its
pages into a new document and saving it. 1,152 documents, 2,233 pages, zero differing pixels
against the originals at 150 DPI.

## Measure your own files

Measure without writing anything, then write the optimized files and a CSV report:

```bash
dotnet tool install -g PdfNetStack.Tool
pdfnetstack batch ./corpus                                   # measure only
pdfnetstack batch ./corpus ./out --report report.csv         # write and report
```

The summary prints documents optimized, retained and unsupported, the sizes, the time, the
throughput and the peak memory. The CSV has one row per document. See [Command line](/cli/#batch).

Then render both sets with PDFium and compare them. The script is
[tools/render_compare.py](https://github.com/JADEV-CORP/pdf.netstack/blob/main/tools/render_compare.py)
in the repository; PDFium is a development tool here, not a dependency of any package.

```bash
pip install pypdfium2 numpy
python tools/render_compare.py ./corpus ./out --dpi 150 --pages 6
```

## What comes next

Each release report is compared with the previous one, so a change in size, time or memory shows
next to the release.

## Related

- [Compress PDF](/guides/compress-pdf/)
- [Fidelity and verification](/concepts/fidelity/)
- [Memory and performance](/concepts/memory-and-performance/)
