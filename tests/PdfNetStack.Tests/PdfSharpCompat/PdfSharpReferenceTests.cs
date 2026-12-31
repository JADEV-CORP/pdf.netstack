using System.Globalization;
using PdfSharpScenarios;

namespace PdfNetStack.Tests.PdfSharpCompat;

/// <summary>PdfNetStack.PdfSharp against what PDFsharp 6.2.4 gives for the same code.</summary>
[TestClass]
[DoNotParallelize]
public sealed class PdfSharpReferenceTests
{
    [TestMethod]
    public void GivesWhatPdfSharpGives()
    {
        string fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        string[] expected = File.ReadAllLines(Path.Combine(fixtures, "PdfSharp", "reference.txt"));
        string[] actual = [.. Scenarios.Run(Path.Combine(fixtures, "Fonts"), fixtures, PageFacts.Read)];

        var differences = new List<string>();
        for (int i = 0; i < Math.Max(expected.Length, actual.Length); i++)
        {
            string e = i < expected.Length ? expected[i] : "(nothing)";
            string a = i < actual.Length ? actual[i] : "(nothing)";
            if (!Same(e, a)) differences.Add($"{i + 1}\n  PDFsharp: {e}\n  here:     {a}");
        }

        Assert.IsEmpty(differences, "\n" + string.Join("\n", differences.Take(40)));
        Assert.IsGreaterThan(250, expected.Length);
    }
    /// <summary>PDFsharp rounds glyph widths to thousandths of the font size in the file, so letters may stand a tenth of a point apart. The rest is equal.</summary>
    private static bool Same(string expected, string actual)
    {
        if (expected == actual) return true;
        if (expected.IndexOf(" at ", StringComparison.Ordinal) < 0) return false;
        string[] e = expected.Split(' '), a = actual.Split(' ');
        return e.Length == a.Length && e.Zip(a, (x, y) => x == y
            || (double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out double p) && double.TryParse(y, NumberStyles.Float, CultureInfo.InvariantCulture, out double q) && Math.Abs(p - q) <= 0.1)).All(same => same);
    }
}
