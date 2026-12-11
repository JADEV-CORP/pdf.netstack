#:project ../../src/PdfNetStack/PdfNetStack.csproj
// since: 1.4
using PdfNetStack;
using PdfNetStack.Drawing;

// A scanned page: a 1 bit image drawn over the whole page and saved without the optimizer, so
// it stays Flate compressed samples, as many scanning tools store it.
PdfDocument doc = PdfDocument.Create();
PdfPage page = doc.Pages.Add(PdfRectangle.A4);
using (PdfGraphics g = page.CreateGraphics())
{
    g.DrawImage(PdfImage.Load("scan.png"), 0, 0, page.Width, page.Height);
}
doc.Save("letter-scan.pdf", new PdfSaveOptions { Optimize = false });

#region jbig2
PdfOptimizationResult result = await PdfOptimizer.OptimizeFileAsync("letter-scan.pdf", "letter-scan.optimized.pdf");
OptimizationStatistics stats = result.Statistics;
Console.WriteLine($"JBIG2: {stats.ImagesRecodedAsJbig2}, Group 4: {stats.ImagesRecodedAsGroup4}");
Console.WriteLine($"{result.OriginalBytes:N0} to {result.OutputBytes:N0} bytes");

// CCITT Group 4 only, when JBIG2 is not wanted.
var group4 = new PdfOptimizerOptions { UseJbig2 = false };
PdfOptimizationResult fax = await PdfOptimizer.OptimizeFileAsync("letter-scan.pdf", "letter-scan.g4.pdf", group4);
Console.WriteLine($"Group 4 only: {fax.OutputBytes:N0} bytes");
#endregion
