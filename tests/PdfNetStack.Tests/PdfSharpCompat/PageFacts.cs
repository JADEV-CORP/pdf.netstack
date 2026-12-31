using System.Globalization;
using PdfNetStack;

namespace PdfSharpScenarios;

/// <summary>Reads a file back with PdfNetStack, whichever engine wrote it: page boxes, rotation, and every letter with its place.</summary>
internal static class PageFacts
{
    public static IEnumerable<string> Read(byte[] file)
    {
        using PdfDocument document = PdfDocument.Open(file);
        for (int i = 0; i < document.Pages.Count; i++)
        {
            PdfPage page = document.Pages[i];
            yield return $"page {i + 1}: {N(page.MediaBox.Width)} x {N(page.MediaBox.Height)} rotate {page.Rotation}";
            foreach (PdfLetter letter in page.GetLetters().Where(l => l.Text != " "))
            {
                yield return $"page {i + 1} {letter.Text} at {N(letter.BaselineStart.X)} {N(letter.BaselineStart.Y)} size {N(letter.FontSize)} angle {N(letter.Angle)}";
            }
        }
    }

    private static string N(double value) => (Math.Round(value, 2) + 0.0).ToString("0.00", CultureInfo.InvariantCulture);
}
