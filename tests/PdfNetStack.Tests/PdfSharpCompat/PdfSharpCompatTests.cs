using System.Globalization;
using System.Text;
using PdfSharp.Drawing;
using PdfSharp.Drawing.Layout;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PdfSharp.Pdf.AcroForms;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.Filters;
using PdfSharp.Pdf.IO;

namespace PdfSharpScenarios;

/// <summary>What PdfNetStack.PdfSharp does where the reference file cannot say: forms, low-level objects, and the places it goes further than PDFsharp on purpose.</summary>
[TestClass]
[DoNotParallelize]
public sealed class PdfSharpCompatTests
{
    private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures");

    private sealed class FixtureFonts : IFontResolver
    {
        public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic) => new("Test-Regular", isBold, isItalic);

        public byte[] GetFont(string faceName) => File.ReadAllBytes(Path.Combine(Fixtures, "Fonts", faceName + ".ttf"));
    }

    [TestInitialize]
    public void UseFixtureFonts()
    {
        GlobalFontSettings.ResetFontManagement();
        GlobalFontSettings.FontResolver = new FixtureFonts();
    }

    [TestCleanup]
    public void Reset() => GlobalFontSettings.ResetFontManagement();

    private static byte[] Save(PdfDocument document)
    {
        using var stream = new MemoryStream();
        document.Save(stream, false);
        return stream.ToArray();
    }

    private static PdfDocument Reopen(PdfDocument document, PdfDocumentOpenMode mode = PdfDocumentOpenMode.Modify) => PdfReader.Open(new MemoryStream(Save(document)), mode);

    /// <summary>A form with a field inside another, a check box, radio buttons, a list and a push button.</summary>
    private static PdfDocument Form()
    {
        string[] objects =
        [
            "<</Type/Catalog/Pages 2 0 R/AcroForm<</Fields[4 0 R 7 0 R 8 0 R 11 0 R 14 0 R]/DR<</Font<</Helv 15 0 R>>>>/DA(/Helv 12 Tf 0 g)>>>>",
            "<</Type/Pages/Kids[3 0 R]/Count 1>>",
            "<</Type/Page/Parent 2 0 R/MediaBox[0 0 400 400]/Resources<<>>/Annots[5 0 R 6 0 R 7 0 R 9 0 R 10 0 R 12 0 R 14 0 R]>>",
            "<</T(address)/Kids[5 0 R 6 0 R]>>",
            "<</T(city)/FT/Tx/Parent 4 0 R/Type/Annot/Subtype/Widget/Rect[10 10 100 30]/V(Rabat)/P 3 0 R>>",
            "<</T(zip)/FT/Tx/Ff 1/Parent 4 0 R/Type/Annot/Subtype/Widget/Rect[10 40 100 60]/P 3 0 R>>",
            "<</T(agree)/FT/Btn/Type/Annot/Subtype/Widget/Rect[10 70 30 90]/V/Off/AS/Off/AP<</N<</Yes 13 0 R/Off 13 0 R>>>>/P 3 0 R>>",
            "<</T(pay)/FT/Btn/Ff 32768/V/card/Kids[9 0 R 10 0 R]>>",
            "<</Parent 8 0 R/Type/Annot/Subtype/Widget/Rect[10 100 30 120]/AS/card/AP<</N<</card 13 0 R/Off 13 0 R>>>>/P 3 0 R>>",
            "<</Parent 8 0 R/Type/Annot/Subtype/Widget/Rect[40 100 60 120]/AS/Off/AP<</N<</cash 13 0 R/Off 13 0 R>>>>/P 3 0 R>>",
            "<</T(country)/FT/Ch/Ff 131072/Opt[(BE)(MA)(FR)]/V(MA)/Kids[12 0 R]>>",
            "<</Parent 11 0 R/Type/Annot/Subtype/Widget/Rect[10 130 100 150]/P 3 0 R>>",
            "<</Type/XObject/Subtype/Form/BBox[0 0 20 20]/Length 0>>stream\n\nendstream",
            "<</T(send)/FT/Btn/Ff 65536/Type/Annot/Subtype/Widget/Rect[10 160 100 180]/P 3 0 R>>",
            "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Encoding/WinAnsiEncoding>>",
        ];
        var file = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        for (int i = 0; i < objects.Length; i++)
        {
            offsets.Add(file.Length);
            file.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
        }

        int xref = file.Length;
        file.Append("xref\n0 ").Append(objects.Length + 1).Append("\n0000000000 65535 f \n");
        foreach (int offset in offsets) file.Append(offset.ToString("D10", System.Globalization.CultureInfo.InvariantCulture)).Append(" 00000 n \n");
        file.Append("trailer<</Size ").Append(objects.Length + 1).Append("/Root 1 0 R>>\nstartxref\n").Append(xref).Append("\n%%EOF\n");
        return PdfReader.Open(new MemoryStream(Encoding.ASCII.GetBytes(file.ToString())), PdfDocumentOpenMode.Modify);
    }

    /// <summary>The names, kinds and values PDFsharp 6.2.4 gives for this form.</summary>
    [TestMethod]
    public void FieldsAreATree()
    {
        PdfAcroField.PdfAcroFieldCollection fields = Form().AcroForm!.Fields;
        CollectionAssert.AreEqual(new[] { "address", "agree", "pay", "country", "send" }, fields.Names);
        CollectionAssert.AreEqual(new[] { "address.city", "address.zip", "agree", "pay", "country", "send" }, fields.DescendantNames);
        Assert.IsInstanceOfType<PdfGenericField>(fields["address"]);
        Assert.IsTrue(fields["address"]!.HasKids);
        CollectionAssert.AreEqual(new[] { "city", "zip" }, fields["address"]!.GetDescendantNames());
        Assert.AreEqual("city", fields["address.city"]!.Name);
        Assert.AreEqual("Rabat", ((PdfTextField)fields["address"]!.Fields["city"]!).Text);
        Assert.IsNull(fields["city"]);
        Assert.IsNull(fields["address.nope"]);
        Assert.IsInstanceOfType<PdfPushButtonField>(fields["send"]);
        Assert.AreEqual(PdfAcroFieldFlags.Radio, fields["pay"]!.Flags);
    }

    [TestMethod]
    public void FieldsAreFilledAndSaved()
    {
        PdfDocument document = Form();
        PdfAcroField.PdfAcroFieldCollection fields = document.AcroForm!.Fields;
        ((PdfTextField)fields["address.city"]!).Text = "Fes";
        ((PdfCheckBoxField)fields["agree"]!).Checked = true;
        ((PdfRadioButtonField)fields["pay"]!).SelectedIndex = 1;
        ((PdfComboBoxField)fields["country"]!).SelectedIndex = 2;

        fields = Reopen(document).AcroForm!.Fields;
        Assert.AreEqual("Fes", ((PdfTextField)fields["address.city"]!).Text);
        Assert.IsTrue(((PdfCheckBoxField)fields["agree"]!).Checked);
        Assert.AreEqual(1, ((PdfRadioButtonField)fields["pay"]!).SelectedIndex);
        Assert.AreEqual("/cash", fields["pay"]!.Value!.ToString());
        Assert.AreEqual("(FR)", fields["country"]!.Value!.ToString());
    }

    /// <summary>As in PDFsharp: Text may be set on a field that is read only for people, Value may not.</summary>
    [TestMethod]
    public void CodeFillsReadOnlyFields()
    {
        var zip = (PdfTextField)Form().AcroForm!.Fields["address.zip"]!;
        Assert.IsTrue(zip.ReadOnly);
        zip.Text = "10000";
        Assert.AreEqual("10000", zip.Text);
        Assert.IsTrue(zip.ReadOnly);
        Assert.ThrowsExactly<InvalidOperationException>(() => zip.Value = new PdfString("x"));
        zip.ReadOnly = false;
        zip.Value = new PdfString("20000");
        Assert.AreEqual("20000", zip.Text);
    }

    [TestMethod]
    public void DictionariesReadWriteAndCopy()
    {
        var document = new PdfDocument();
        document.AddPage();
        var dictionary = new PdfDictionary(document);
        dictionary.Elements.SetName("/Name", "Value");
        dictionary.Elements.SetMatrix("/Matrix", new XMatrix(1, 2, 3, 4, 5, 6));
        Assert.AreEqual(7, dictionary.Elements.GetInteger("/Number", true) + 7);
        Assert.IsTrue(dictionary.Elements.ContainsKey("/Number"));
        Assert.IsFalse(dictionary.Elements.ContainsKey("/Other"));
        Assert.AreEqual(0, dictionary.Elements.GetInteger("/Other", false));
        dictionary.CreateStream(Encoding.ASCII.GetBytes("some data, some data, some data, some data"));
        dictionary.Stream!.Zip();
        Assert.IsTrue(dictionary.Stream.IsFiltered());

        PdfDictionary copy = dictionary.Clone();
        copy.Elements.SetName("/Name", "Changed");
        Assert.AreEqual("/Value", dictionary.Elements.GetName("/Name"));
        Assert.AreEqual(5, copy.Elements.GetMatrix("/Matrix").OffsetX);
        Assert.AreEqual("some data, some data, some data, some data", copy.Stream!.ToString());

        document.Internals.AddObject(dictionary);
        document.Internals.Catalog.Elements.SetReference("/Mine", dictionary);
        PdfDictionary read = Reopen(document).Internals.Catalog.Elements.GetDictionary("/Mine")!;
        Assert.AreEqual("/Value", read.Elements.GetName("/Name"));
        Assert.AreEqual("some data, some data, some data, some data", read.Stream!.ToString());
        Assert.IsTrue(read.Stream.TryUncompress());
        Assert.IsFalse(read.Stream.IsFiltered());
    }

    [TestMethod]
    public void ArraysFindAndRemoveItems()
    {
        var array = new PdfArray(new PdfDocument(), new PdfName("/A"), new PdfInteger(3), new PdfString("text"));
        Assert.AreEqual(1, array.Elements.IndexOf(new PdfInteger(3)));
        Assert.IsTrue(array.Elements.Contains(new PdfString("text")));
        Assert.IsFalse(array.Elements.Contains(new PdfName("/text")));
        Assert.IsTrue(array.Elements.Remove(new PdfName("/A")));
        Assert.IsFalse(array.Elements.Remove(new PdfName("/A")));
        Assert.AreEqual(2, array.Clone().Elements.Count);
    }

    [TestMethod]
    public void FlateGivesBackItsInput()
    {
        byte[] data = [.. Enumerable.Range(0, 5000).Select(i => (byte)(i * i >> 3))];
        var flate = new FlateDecode();
        CollectionAssert.AreEqual(data, flate.Decode(flate.Encode(data)));
        CollectionAssert.AreEqual(data, flate.Decode(flate.Encode(data, PdfFlateEncodeMode.BestSpeed)));

        // The checksum at the end is read by strict decoders: Adler-32 of "Wikipedia" is 0x11E60398.
        byte[] encoded = flate.Encode("Wikipedia");
        CollectionAssert.AreEqual(new byte[] { 0x11, 0xE6, 0x03, 0x98 }, encoded.Skip(encoded.Length - 4).ToArray());
    }

    /// <summary>PDFsharp refuses these: 1, 2, 4 and 16 bit gray, small palettes with transparency.</summary>
    [TestMethod]
    [DataRow("Images/gray1.png")]
    [DataRow("Images/gray4.png")]
    [DataRow("Images/gray16.png")]
    [DataRow("Images/rgba16.png")]
    [DataRow("Images/palette2-alpha.png")]
    [DataRow("Jpeg/cmyk-baseline.jpg")]
    [DataRow("Bmp/rgb565.bmp")]
    public void ReadsImagesPdfSharpRefuses(string file)
    {
        var document = new PdfDocument();
        using (XGraphics g = XGraphics.FromPdfPage(document.AddPage()))
        using (XImage image = XImage.FromFile(Path.Combine(Fixtures, file)))
        {
            g.DrawImage(image, 10, 10, 50, 50);
        }

        Assert.HasCount(1, Reopen(document).ToPdfNetStack().Pages[0].GetImages());
    }

    /// <summary>In PDFsharp an open XGraphics blocks the page, and pages come only from documents opened to import.</summary>
    [TestMethod]
    public void AllowsWhatPdfSharpForbids()
    {
        var source = new PdfDocument();
        PdfPage page = source.AddPage();
        using (XGraphics first = XGraphics.FromPdfPage(page))
        using (XGraphics second = XGraphics.FromPdfPage(page))
        {
            first.DrawString("A", new XFont("any", 10), XBrushes.Black, 10, 20);
            second.DrawString("H", new XFont("any", 10), XBrushes.Black, 10, 40);
        }

        var target = new PdfDocument();
        target.AddPage(Reopen(source).Pages[0]);
        PdfPage moved = target.AddPage();
        target.Pages.Remove(target.Pages[0]);
        target.AddPage(source.Pages[0]);
        Assert.AreEqual(2, target.PageCount);
        Assert.AreSame(moved, target.Pages[0]);
        Assert.AreEqual("AH", string.Concat(Reopen(target).ToPdfNetStack().Pages[1].GetLetters().Select(l => l.Text).OrderBy(t => t, StringComparer.Ordinal)));
    }

    /// <summary>PDFsharp reports an appended transform but draws it as a prepended one. Pages have to look the same, so both are kept.</summary>
    [TestMethod]
    public void AppendedTransformsDrawAsPdfSharpDrawsThem()
    {
        var document = new PdfDocument();
        PdfPage page = document.AddPage();
        page.Height = XUnit.FromPoint(1000);
        using (XGraphics g = XGraphics.FromPdfPage(page))
        {
            g.ScaleTransform(0.5, 0.5);
            g.TranslateTransform(20, 30, XMatrixOrder.Append);
            Assert.AreEqual(20, g.Transform.OffsetX);
            g.DrawString("A", new XFont("any", 10), XBrushes.Black, 0, 0);
        }

        PdfNetStack.Drawing.PdfPoint at = Reopen(document).ToPdfNetStack().Pages[0].GetLetters()[0].BaselineStart;
        Assert.AreEqual(10, at.X, 0.01);
        Assert.AreEqual(985, at.Y, 0.01);
    }

    [TestMethod]
    public void LinesOfATextAreReadBackWhole()
    {
        var document = new PdfDocument();
        using (XGraphics g = XGraphics.FromPdfPage(document.AddPage()))
        {
            new XTextFormatter(g).DrawString("HAT TAT", new XFont("any", 10), XBrushes.Black, new XRect(10, 10, 200, 50));
        }

        Assert.AreEqual("HAT TAT", Reopen(document).ToPdfNetStack().Pages[0].ExtractText().Trim());
    }

    [TestMethod]
    public void SavesPdfA()
    {
        var document = new PdfDocument();
        document.Info.Title = "Archive";
        document.SetPdfA();
        using (XGraphics g = XGraphics.FromPdfPage(document.AddPage())) g.DrawString("HAT", new XFont("any", 10), XBrushes.Black, 10, 20);
        string file = Encoding.UTF8.GetString(Save(document));
        Assert.IsTrue(document.IsPdfA);
        StringAssert.Contains(file, "<pdfaid:part>2</pdfaid:part>");
    }

    /// <summary>A document made with either API goes on with the other.</summary>
    [TestMethod]
    public void MovesBetweenTheTwoApis()
    {
        PdfNetStack.PdfDocument core = PdfNetStack.PdfDocument.Create();
        core.Pages.Add(PdfNetStack.PdfRectangle.A4);
        PdfDocument document = PdfDocument.FromPdfNetStack(core);
        document.AddPage();
        Assert.AreSame(core, document.ToPdfNetStack());
        Assert.HasCount(2, core.Pages);
        Assert.IsFalse(document.IsImported);
        Assert.IsTrue(Reopen(document, PdfDocumentOpenMode.Import).IsReadOnly);
    }

    /// <summary>Requests for RC4, broken for years, give AES with 128 bits; V5 gives 256.</summary>
    [TestMethod]
    [DataRow(PdfSharp.Pdf.Security.PdfDefaultEncryption.V1, "/AESV2")]
    [DataRow(PdfSharp.Pdf.Security.PdfDefaultEncryption.V4UsingRC4, "/AESV2")]
    [DataRow(PdfSharp.Pdf.Security.PdfDefaultEncryption.V5, "/AESV3")]
    public void NeverWritesRc4(PdfSharp.Pdf.Security.PdfDefaultEncryption asked, string method)
    {
        var document = new PdfDocument();
        document.AddPage();
        document.SecurityHandler.SetEncryption(asked);
        document.SecuritySettings.UserPassword = "secret";
        StringAssert.Contains(Encoding.UTF8.GetString(Save(document)), method);
    }

    /// <summary>As PDFsharp: the region of the machine decides, not the culture a web server sets per request.</summary>
    [TestMethod]
    public void NewPagesFollowTheRegionNotTheCulture()
    {
        double expected = RegionInfo.CurrentRegion.IsMetric ? 595 : 612;
        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            foreach (string name in new[] { "en-US", "fr-FR" })
            {
                try { CultureInfo.CurrentCulture = new CultureInfo(name); }
                catch (CultureNotFoundException) { continue; } // invariant globalization has no others
                Assert.AreEqual(expected, new PdfDocument().AddPage().Width.Point, name);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>The form PDFsharp 6.2.4 writes: color, style and a destination that keeps the reader's zoom.</summary>
    [TestMethod]
    public void BookmarksKeepColorStyleAndPlace()
    {
        var document = new PdfDocument();
        PdfPage page = document.AddPage();
        PdfOutline top = document.Outlines.Add("Top", page, true, PdfOutlineStyle.Bold, XColors.Red);
        top.Outlines.Add("Inner", page);
        PdfDocument read = Reopen(document);
        PdfDictionary first = read.Internals.Catalog.Elements.GetDictionary("/Outlines")!.Elements.GetDictionary("/First")!;
        Assert.AreEqual("Top", first.Elements.GetString("/Title"));
        Assert.AreEqual(2, first.Elements.GetInteger("/F"));
        Assert.AreEqual(1, first.Elements.GetArray("/C")!.Elements.GetReal(0));
        PdfArray place = first.Elements.GetArray("/Dest")!;
        Assert.AreEqual(read.Pages[0].Reference!.ObjectNumber, place.Elements.GetReference(0)!.ObjectNumber);
        Assert.AreEqual("/XYZ", place.Elements.GetName(1));
        Assert.AreEqual("Inner", read.Outlines[0].Outlines[0].Title);
    }

    /// <summary>Destinations and page links may name a page that is added later.</summary>
    [TestMethod]
    public void LinksReachPagesAddedLater()
    {
        var document = new PdfDocument();
        PdfPage page = document.AddPage();
        var area = new PdfRectangle(new XPoint(1, 2), new XPoint(3, 4));
        page.AddDocumentLink(area, 2, new XPoint(5, 6));
        page.AddDocumentLink(area, "chapter");
        document.AddNamedDestination("chapter", 2, PdfNamedDestinationParameters.CreateFit());
        document.AddPage();

        PdfDocument read = Reopen(document);
        int second = read.Pages[1].Reference!.ObjectNumber;
        PdfArray place = read.Pages[0].Annotations[0].Elements.GetArray("/Dest")!;
        Assert.AreEqual(second, place.Elements.GetReference(0)!.ObjectNumber);
        Assert.AreEqual(5, place.Elements.GetReal(2));
        Assert.AreEqual(6, place.Elements.GetReal(3));
        Assert.AreEqual("chapter", read.Pages[0].Annotations[1].Elements.GetDictionary("/A")!.Elements.GetString("/D"));
        Assert.IsTrue(read.Internals.Catalog.Elements.GetDictionary("/Names")!.Elements.ContainsKey("/Dests"));
    }

    [TestMethod]
    public void LinksToAttachedDocuments()
    {
        var document = new PdfDocument();
        PdfPage page = document.AddPage();
        page.AddEmbeddedDocumentLink(new PdfRectangle(new XPoint(1, 2), new XPoint(3, 4)), "inner.pdf\\chapter", true);
        PdfDictionary action = Reopen(document).Pages[0].Annotations[0].Elements.GetDictionary("/A")!;
        Assert.AreEqual("/GoToE", action.Elements.GetName("/S"));
        Assert.AreEqual("chapter", action.Elements.GetString("/D"));
        Assert.AreEqual("inner.pdf", action.Elements.GetDictionary("/T")!.Elements.GetString("/N"));
        Assert.AreEqual("/C", action.Elements.GetDictionary("/T")!.Elements.GetName("/R"));
    }

    [TestMethod]
    public void PagesHaveResourcesAndRotation()
    {
        var document = new PdfDocument();
        PdfPage page = document.AddPage();
        page.Rotation = PdfSharp.PageRotation.Rotate90DegreesLeft;
        Assert.AreEqual(270, page.Rotate);
        page.Resources.Elements["/Mine"] = new PdfDictionary();
        Assert.IsNotNull(Reopen(document).Pages[0].Resources.Elements.GetDictionary("/Mine"));
        Assert.IsTrue(page.HasMediaBox);
        Assert.IsFalse(page.HasTrimBox);
    }

    [TestMethod]
    public void ObjectsOfAnotherDocumentAreRefused()
    {
        var one = new PdfDocument();
        var other = new PdfDocument();
        var dictionary = new PdfDictionary(one);
        one.Internals.AddObject(dictionary);
        Assert.ThrowsExactly<InvalidOperationException>(() => other.Internals.Catalog.Elements.SetReference("/Mine", dictionary));
        PdfReference reference = dictionary.Reference!;
        Assert.ThrowsExactly<InvalidOperationException>(() => other.Internals.Catalog.Elements["/Mine"] = reference);
    }
}
