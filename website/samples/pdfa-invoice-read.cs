#:project ../../src/PdfNetStack/PdfNetStack.csproj
// since: 1.4
using System.Text;
using PdfNetStack;
using PdfNetStack.Drawing;
using PdfNetStack.Fonts;

// A received Factur-X invoice, made here so the sample runs on its own.
byte[] cii = Encoding.UTF8.GetBytes("""
    <?xml version="1.0" encoding="UTF-8"?>
    <rsm:CrossIndustryInvoice xmlns:rsm="urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100"
        xmlns:ram="urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100">
      <rsm:ExchangedDocument><ram:ID>2026-114</ram:ID><ram:TypeCode>380</ram:TypeCode></rsm:ExchangedDocument>
    </rsm:CrossIndustryInvoice>
    """);
PdfDocument made = PdfDocument.Create();
made.Info.Title = "Invoice 2026-114";
using (PdfGraphics g = made.Pages.Add(PdfRectangle.A4).CreateGraphics())
{
    g.DrawString("Invoice 2026-114", PdfOpenTypeFont.Load("fonts/Inter-Bold.woff2"), 24, PdfColor.Black, 56, 90);
}
PdfInvoice.Attach(made, cii, PdfInvoiceProfile.EN16931);
made.Save("received.pdf", new PdfSaveOptions { Conformance = PdfConformance.PdfA3B });

#region read
using PdfDocument pdf = PdfDocument.Open("received.pdf");
if (PdfInvoice.TryRead(pdf, out PdfInvoiceData? invoice, out string? reason))
{
    byte[] xml = invoice.GetXml();   // hand it to an EN 16931 parser or validator
    Console.WriteLine($"{invoice.FileName}, {xml.Length} bytes, relationship {invoice.Relationship}");
    Console.WriteLine($"{invoice.Specification} {invoice.Version}, profile {invoice.Profile} ({invoice.ConformanceLevel}), PDF/A-{invoice.PdfAPart}{invoice.PdfAConformance}");
    Console.WriteLine($"Warnings: {invoice.Warnings.Count}");
}
else
{
    Console.WriteLine(reason);
}
#endregion

#region warnings
// An invoice XML attached as a plain file, to a file that is not PDF/A: still read, with warnings.
PdfDocument loose = PdfDocument.Create();
loose.Pages.Add(PdfRectangle.A4);
loose.Attachments.Add(PdfInvoice.FacturXFileName, cii, "text/xml");
using PdfDocument reopened = PdfDocument.Open(loose.ToArray());
if (PdfInvoice.TryRead(reopened, out PdfInvoiceData? found))
{
    Console.WriteLine($"{found.FileName}: specification {found.Specification}, profile {found.Profile?.ToString() ?? "unknown"}");
    foreach (string warning in found.Warnings)
    {
        Console.WriteLine($"  {warning}");
    }
}
#endregion

#region none
using PdfDocument plain = PdfDocument.Open("report.pdf");
Console.WriteLine(PdfInvoice.TryRead(plain, out _, out string? why) ? "An invoice" : why);
#endregion
