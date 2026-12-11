#:project ../../src/PdfNetStack/PdfNetStack.csproj
// since: 1.4
using PdfNetStack;

#region fonts
var options = new PdfOptimizerOptions
{
    SubsetFonts = true,          // the default: fully embedded TrueType and CFF fonts are subset
    ConvertType1Fonts = true,    // opt-in: Type 1 programs are rewritten as CFF
};
PdfOptimizationResult result = await PdfOptimizer.OptimizeFileAsync("manual.pdf", "manual.fonts.pdf", options);
OptimizationStatistics stats = result.Statistics;
Console.WriteLine($"Fonts subset: {stats.FontProgramsSubset}, Type 1 fonts converted: {stats.Type1FontsConverted}");
foreach (string font in stats.FontsLeftWhole)
{
    Console.WriteLine($"Left whole: {font}");   // the font's name, a colon and the reason
}
#endregion
