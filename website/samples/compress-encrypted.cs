#:project ../../src/PdfNetStack/PdfNetStack.csproj
// since: 1.4
using PdfNetStack;

// An encrypted manual, saved without the optimizer, so there is something to gain.
PdfDocument source = PdfDocument.Open("manual.pdf");
source.Security.Encrypt("read", "admin", PdfPermissions.Print);
source.Save("manual-protected.pdf", new PdfSaveOptions { Optimize = false, UseObjectStreams = false });

#region encrypted
var options = new PdfOptimizerOptions { Password = "read" };   // the user or the owner password
PdfOptimizationResult result = await PdfOptimizer.OptimizeFileAsync("manual-protected.pdf", "manual-protected.small.pdf", options);
Console.WriteLine($"{result.Disposition}, encrypted again: {result.Statistics.Reencrypted}");
Console.WriteLine(result.Reason);

// The same passwords open the output, with the same permissions.
PdfDocument back = PdfDocument.Open("manual-protected.small.pdf", password: "read");
Console.WriteLine($"{back.Pages.Count} pages, may print: {back.Security.Permissions.HasFlag(PdfPermissions.Print)}");
#endregion

#region refused
// Without the password the input is returned as it is, and the reason says why.
PdfOptimizationResult refused = await PdfOptimizer.OptimizeFileAsync("manual-protected.pdf", "manual-protected.copy.pdf");
Console.WriteLine($"{refused.Disposition}: {refused.Reason}");
#endregion
