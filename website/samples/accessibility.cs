#:project ../../src/PdfNetStack/PdfNetStack.csproj
// since: 1.4
using PdfNetStack;
using PdfNetStack.Drawing;
using PdfNetStack.Fonts;

#region tagged
// PDF/UA needs embedded fonts: draw with an OpenType font, not the standard 14.
PdfFont regular = PdfOpenTypeFont.Load("fonts/Inter-Regular.woff2");
PdfFont bold = PdfOpenTypeFont.Load("fonts/Inter-Bold.woff2");

PdfDocument doc = PdfDocument.Create();
doc.Info.Title = "Quarterly report";
doc.Language = "en";
PdfPage page = doc.Pages.Add(PdfRectangle.A4);
using (PdfGraphics g = page.CreateGraphics())
{
    // Running heads, page numbers and rules are artifacts: screen readers skip them.
    g.BeginArtifact(PdfArtifactType.Header);
    g.DrawString("Example Ltd", regular, 9, PdfColor.Gray(0.4), 56, 30);
    g.EndArtifact();

    g.BeginTag(PdfStructureType.H1);
    g.DrawString("Quarterly report", bold, 24, PdfColor.Black, 56, 72);
    g.EndTag();

    // A tag opened inside another is its child, so the link reads in place in the paragraph.
    g.BeginTag(PdfStructureType.P);
    g.DrawString("Sales grew in every region. Details are on the ", regular, 11, PdfColor.Black, 56, 110);
    PdfStructureElement link = g.BeginTag(PdfStructureType.Link);
    g.DrawString("results page", regular, 11, PdfColor.Rgb(0, 0.2, 0.7), 300, 110);
    g.EndTag();
    g.EndTag();
    PdfAnnotation annotation = page.Annotations.AddLink(300, 100, 70, 14, new Uri("https://example.com/results"));
    annotation.Contents = "Quarterly results";
    link.AddAnnotation(annotation);

    // A figure needs alternate text: what it shows, not that it is a picture.
    g.BeginTag(PdfStructureType.Figure).AlternateText = "Bar chart: sales of 120, 150 and 180 thousand euros in the first three quarters";
    g.DrawRectangle(null, PdfColor.Rgb(0.2, 0.4, 0.7), 56, 200, 40, 60);
    g.DrawRectangle(null, PdfColor.Rgb(0.2, 0.4, 0.7), 106, 185, 40, 75);
    g.DrawRectangle(null, PdfColor.Rgb(0.2, 0.4, 0.7), 156, 170, 40, 90);
    g.EndTag();

    // Header cells say which cells they head.
    g.BeginTag(PdfStructureType.Table);
    g.BeginTag(PdfStructureType.TR);
    foreach ((string text, double x) in new[] { ("Quarter", 56.0), ("Sales", 156.0) })
    {
        g.BeginTag(PdfStructureType.TH).Scope = PdfTableHeaderScope.Column;
        g.DrawString(text, bold, 11, PdfColor.Black, x, 290);
        g.EndTag();
    }
    g.EndTag();
    g.BeginTag(PdfStructureType.TR);
    foreach ((string text, double x) in new[] { ("Q3", 56.0), ("180,000 EUR", 156.0) })
    {
        g.BeginTag(PdfStructureType.TD);
        g.DrawString(text, regular, 11, PdfColor.Black, x, 310);
        g.EndTag();
    }
    g.EndTag();
    g.EndTag();

    g.BeginArtifact(PdfArtifactType.Pagination);
    g.DrawString("Page 1", regular, 9, PdfColor.Gray(0.4), 56, 800);
    g.EndArtifact();
}

doc.Save("report-ua.pdf", new PdfSaveOptions { Accessibility = PdfAccessibility.PdfUA1 });
#endregion
Console.WriteLine($"PDF/UA-1: {new FileInfo("report-ua.pdf").Length:N0} bytes");

#region archive
// PDF/UA-1 combines with PDF/A: one file for archiving and for assistive technology.
doc.Save("report-ua-pdfa.pdf", new PdfSaveOptions { Conformance = PdfConformance.PdfA2U, Accessibility = PdfAccessibility.PdfUA1 });
#endregion
Console.WriteLine($"PDF/A-2u and PDF/UA-1: {new FileInfo("report-ua-pdfa.pdf").Length:N0} bytes");

#region problems
// What the checks find is listed together, in one exception.
PdfDocument draft = PdfDocument.Create();
using (PdfGraphics g = draft.Pages.Add(PdfRectangle.A4).CreateGraphics())
{
    g.BeginTag(PdfStructureType.H2);
    g.DrawString("Summary", PdfStandardFont.HelveticaBold, 16, PdfColor.Black, 56, 72);
    g.EndTag();
    g.BeginTag(PdfStructureType.Figure);
    g.DrawRectangle(null, PdfColor.Rgb(0.2, 0.4, 0.7), 56, 100, 100, 60);
    g.EndTag();
    g.DrawString("Draft", PdfStandardFont.Helvetica, 9, PdfColor.Gray(0.4), 56, 800);
}
try
{
    draft.Save("draft-ua.pdf", new PdfSaveOptions { Accessibility = PdfAccessibility.PdfUA1 });
}
catch (InvalidOperationException ex)
{
    Console.WriteLine(ex.Message);
}
#endregion
