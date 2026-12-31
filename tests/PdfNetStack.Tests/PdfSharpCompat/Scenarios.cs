using System.Globalization;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Drawing.Layout;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace PdfSharpScenarios;

/// <summary>
/// Ordinary PDFsharp code that writes down what it gets, one line per fact. It is compiled twice:
/// against PDFsharp 6.2.4 by tools/PdfNetStack.PdfSharpReference, which writes
/// Fixtures/PdfSharp/reference.txt, and against PdfNetStack.PdfSharp by the tests, which must
/// write the same lines. Nothing in here may name PdfNetStack.
/// </summary>
internal static class Scenarios
{
    /// <summary>Text positions of every page, read with the same reader for both engines.</summary>
    public delegate IEnumerable<string> PageReader(byte[] pdf);

    private sealed class Resolver(string directory) : IFontResolver
    {
        public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
            File.Exists(Path.Combine(directory, familyName + ".ttf")) ? new FontResolverInfo(familyName, isBold, isItalic) : null;

        public byte[] GetFont(string faceName) => File.ReadAllBytes(Path.Combine(directory, faceName + ".ttf"));
    }

    private static string N(double value) => Math.Round(value, 6).ToString("0.######", CultureInfo.InvariantCulture) is var s && s == "-0" ? "0" : s;

    private static string N(XPoint p) => $"{N(p.X)} {N(p.Y)}";

    private static string N(XSize s) => $"{N(s.Width)} {N(s.Height)}";

    private static string N(XRect r) => $"{N(r.X)} {N(r.Y)} {N(r.Width)} {N(r.Height)}";

    private static string N(XMatrix m) => string.Join(" ", new[] { m.M11, m.M12, m.M21, m.M22, m.OffsetX, m.OffsetY }.Select(N));

    private static string Error(Action action)
    {
        try
        {
            action();
            return "ok";
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }

    public static IEnumerable<string> Run(string fonts, string images, PageReader read)
    {
        return [.. Fonts(fonts), .. Geometry(), .. Colors(), .. Units(), .. Images(images), .. Drawing(read), .. Layout(read), .. Documents(read), .. Errors()];
    }

    /// <summary>PDFsharp's cache takes one small font for another, so each test font starts with an empty one.</summary>
    private static void Reset(string fonts)
    {
        GlobalFontSettings.ResetFontManagement();
        GlobalFontSettings.FontResolver = new Resolver(fonts);
    }

    private static IEnumerable<string> Fonts(string fonts)
    {
        foreach (string name in new[] { "Test-Regular", "Test-Axes", "Test-Arabic", "Test-Outlines", "Test-Thai" })
        {
            Reset(fonts);
            var font = new XFont(name, 12);
            XFontMetrics m = font.Metrics;
            yield return $"font {name}: {font.Name2()} height {N(font.GetHeight())} {font.Height} ascent {m.Ascent} descent {m.Descent} spacing {m.LineSpacing} em {m.UnitsPerEm} "
                + $"cell {font.CellAscent} {font.CellDescent} {font.CellSpace} design {font.FontFamily.GetCellAscent(XFontStyleEx.Regular)} {font.FontFamily.GetEmHeight(XFontStyleEx.Regular)}";
        }

        Reset(fonts);
        using XGraphics g = XGraphics.CreateMeasureContext(new XSize(500, 500), XGraphicsUnit.Point, XPageDirection.Downwards);
        foreach (double size in new[] { 1, 9.5, 12, 144 })
        {
            foreach (string text in new[] { "", "A", "HAT Vox", "AVAVAV", "ox\nHAT" })
            {
                yield return $"measure {N(size)} {text.Replace("\n", "|")}: {N(g.MeasureString(text, new XFont("Test-Regular", size)))}";
            }
        }

        foreach (XFontStyleEx style in new[] { XFontStyleEx.Regular, XFontStyleEx.Bold, XFontStyleEx.Italic, XFontStyleEx.BoldItalic, XFontStyleEx.Underline, XFontStyleEx.Strikeout })
        {
            var font = new XFont("Test-Regular", 10, style);
            yield return $"style {style}: {font.Bold} {font.Italic} {font.Underline} {font.Strikeout} {N(g.MeasureString("HAT", font))}";
        }
    }

    private static string Name2(this XFont font) => font.FontFamily.Name;

    private static IEnumerable<string> Geometry()
    {
        var m = new XMatrix(1, 2, 3, 4, 5, 6);
        yield return "matrix: " + N(m) + " det " + N(m.Determinant) + " inverse " + N(Inverse(m)) + " point " + N(m.Transform(new XPoint(7, 8)));
        foreach (XMatrixOrder order in new[] { XMatrixOrder.Prepend, XMatrixOrder.Append })
        {
            XMatrix t = m, s = m, r = m, x = m, a = m;
            t.Translate(10, 20, order);
            s.Scale(2, 3, order);
            r.Rotate(30, order);
            x.Shear(0.5, 0.25, order);
            a.RotateAt(45, new XPoint(10, 20), order);
            yield return $"{order}: translate {N(t)} scale {N(s)} rotate {N(r)} shear {N(x)} rotateAt {N(a)}";
        }

        yield return "product: " + N(new XMatrix(1, 2, 3, 4, 5, 6) * new XMatrix(0, 1, -1, 0, 9, 8));
        var a1 = new XRect(10, 20, 30, 40);
        var b1 = new XRect(25, 30, 100, 10);
        yield return $"rect: union {N(XRect.Union(a1, b1))} intersect {N(XRect.Intersect(a1, b1))} inside {a1.Contains(b1)} {a1.Contains(11, 21)} touches {a1.IntersectsWith(b1)} "
            + $"inflate {N(XRect.Inflate(a1, 2, 3))} offset {N(XRect.Offset(a1, 2, 3))} center {N(a1.Center)} empty {XRect.Empty.IsEmpty}";
        yield return $"point: {N(new XPoint(1, 2) + new XVector(3, 4))} vector {N(new XVector(3, 4).Length)} {N(XVector.AngleBetween(new XVector(1, 0), new XVector(0, 1)))} {N(XVector.CrossProduct(new XVector(1, 2), new XVector(3, 4)))}";
    }

    private static XMatrix Inverse(XMatrix m)
    {
        m.Invert();
        return m;
    }

    private static IEnumerable<string> Colors()
    {
        foreach (XColor c in new[] { XColor.FromArgb(10, 20, 30), XColor.FromArgb(128, 200, 100, 50), XColors.AliceBlue, XColors.Transparent, XColor.FromKnownColor(XKnownColor.Tomato) })
        {
            yield return $"color {c.R} {c.G} {c.B} {N(c.A)}: {N(c.GetHue())} {N(c.GetSaturation())} {N(c.GetBrightness())} {c.IsKnownColor} {c.ColorSpace} {c.IsEmpty}";
        }

        XColor cmyk = XColor.FromCmyk(0.1, 0.2, 0.3, 0.4);
        yield return $"cmyk: {N(cmyk.C)} {N(cmyk.M)} {N(cmyk.Y)} {N(cmyk.K)} rgb {cmyk.R} {cmyk.G} {cmyk.B} gray {N(XColor.FromGrayScale(0.25).GS)} {XColor.FromGrayScale(0.25).R}";
        var names = new XColorResourceManager();
        yield return $"names: {XColorResourceManager.GetKnownColors(true).Length} {XColorResourceManager.GetKnownColors(false).Length} {names.ToColorName(XKnownColor.DarkSlateGray)} {names.ToColorName(XColor.FromArgb(1, 2, 3))} {names.ToColorName(XColors.Red)}";
    }

    private static IEnumerable<string> Units()
    {
        yield return $"units: {N(XUnit.FromMillimeter(210).Point)} {N(XUnit.FromInch(8.5).Point)} {N(XUnit.FromCentimeter(2.54).Inch)} {N(XUnit.FromPoint(72).Millimeter)} {N(XUnit.FromPresentation(96).Point)}";
        foreach (PageSize size in new[] { PageSize.A0, PageSize.A3, PageSize.A4, PageSize.A5, PageSize.B5, PageSize.Letter, PageSize.Legal, PageSize.Ledger, PageSize.Crown })
        {
            yield return $"size {size}: {N(PageSizeConverter.ToSize(size))}";
        }

        using var document = new PdfDocument();
        PdfPage page = document.AddPage();
        page.Size = PageSize.A5;
        page.Orientation = PageOrientation.Landscape;
        yield return $"landscape: {N(page.Width.Point)} {N(page.Height.Point)} {page.Orientation} {document.PageCount} {page.Rotate}";
    }

    private static IEnumerable<string> Images(string directory)
    {
        foreach (string file in new[] { "Images/rgb8.png", "Images/gray8.png", "Images/palette8.png", "Images/rgba8.png", "Images/rgb8-interlaced-300dpi.png", "Images/palette4-alpha.png", "Images/rotated.jpg", "Jpeg/gray-baseline.jpg", "Jpeg/ycc420-progressive.jpg", "Bmp/rgb24.bmp", "Bmp/pal8.bmp" })
        {
            using XImage image = XImage.FromFile(Path.Combine(directory, file));
            yield return $"image {file}: {image.PixelWidth} {image.PixelHeight} {N(image.PointWidth)} {N(image.PointHeight)} {N(image.HorizontalResolution)} {N(image.Size)}";
        }
    }

    private static byte[] Save(PdfDocument document)
    {
        using var stream = new MemoryStream();
        document.Save(stream, false);
        return stream.ToArray();
    }

    private static IEnumerable<string> Drawing(PageReader read)
    {
        var document = new PdfDocument();
        var font = new XFont("Test-Regular", 20);
        XGraphics g = XGraphics.FromPdfPage(A4Page(document));
        g.DrawString("HAT", font, XBrushes.Black, 50, 60);
        g.DrawString("Vox", font, XBrushes.Black, new XPoint(150, 60), XStringFormats.Center);
        double y = 100;
        foreach (XStringFormat format in new[]
        {
            XStringFormats.TopLeft, XStringFormats.TopCenter, XStringFormats.TopRight, XStringFormats.CenterLeft, XStringFormats.Center,
            XStringFormats.CenterRight, XStringFormats.BottomLeft, XStringFormats.BottomCenter, XStringFormats.BottomRight,
        })
        {
            g.DrawString("AH", font, XBrushes.Black, new XRect(50, y, 200, 50), format);
            y += 60;
        }

        XGraphicsState state = g.Save();
        g.TranslateTransform(300, 100);
        g.RotateTransform(30);
        g.ScaleTransform(2, 1);
        g.DrawString("T", font, XBrushes.Black, 10, 10);
        g.Restore(state);
        state = g.Save();
        g.RotateAtTransform(90, new XPoint(400, 400));
        g.DrawString("V", font, XBrushes.Black, 400, 400);
        g.Restore(state);
        g.TranslateTransform(20, 30, XMatrixOrder.Append);
        g.ScaleTransform(0.5, 0.5, XMatrixOrder.Append);
        yield return "transform: " + N(g.Transform);
        g.DrawString("x", font, XBrushes.Black, 100, 100);
        g.Dispose();
        foreach (string line in read(Save(document))) yield return "drawing " + line;

        document = new PdfDocument();
        g = XGraphics.FromPdfPage(A4Page(document), XGraphicsUnit.Millimeter);
        yield return $"millimeters: {N(g.PageSize)} {N(g.MeasureString("HAT", font))}";
        g.DrawString("HAT", new XFont("Test-Regular", 5), XBrushes.Black, 20, 30);
        g.Dispose();
        foreach (string line in read(Save(document))) yield return "millimeters " + line;
    }

    private static IEnumerable<string> Layout(PageReader read)
    {
        var document = new PdfDocument();
        XGraphics g = XGraphics.FromPdfPage(A4Page(document));
        double y = 40;
        foreach (XParagraphAlignment alignment in new[] { XParagraphAlignment.Left, XParagraphAlignment.Center, XParagraphAlignment.Right, XParagraphAlignment.Justify })
        {
            var formatter = new XTextFormatter(g) { Alignment = alignment };
            formatter.DrawString("HAT VoxA AVA ToTo HAT\nVAT HoT AHA VoxV TAT HAT", new XFont("Test-Regular", 12), XBrushes.Black, new XRect(40, y, 90, 150));
            y += 160;
        }

        g.Dispose();
        foreach (string line in read(Save(document))) yield return "layout " + line;
    }

    private static IEnumerable<string> Documents(PageReader read)
    {
        var source = new PdfDocument();
        source.Info.Title = "Title";
        source.Info.Author = "Author";
        for (int i = 0; i < 3; i++)
        {
            PdfPage page = source.AddPage();
            page.Width = XUnit.FromPoint(300 + i * 10);
            page.Height = XUnit.FromPoint(400);
            using XGraphics g = XGraphics.FromPdfPage(page);
            g.DrawString("AHT".Substring(i, 1), new XFont("Test-Regular", 20), XBrushes.Black, 50, 60);
        }

        source.Outlines.Add("One", source.Pages[0], true).Outlines.Add("Two", source.Pages[1]);
        byte[] file = Save(source);

        PdfDocument input = PdfReader.Open(new MemoryStream(file), PdfDocumentOpenMode.Import);
        yield return $"import: {input.PageCount} {input.Info.Title} {input.Info.Author} {input.IsImported} {input.IsReadOnly}";
        var output = new PdfDocument();
        output.AddPage(input.Pages[2]);
        output.AddPage(input.Pages[0]);
        output.InsertPage(1, input.Pages[1]);
        output.Pages[0].Rotate = 90;
        foreach (string line in read(Save(output))) yield return "merged " + line;

        PdfDocument modified = PdfReader.Open(new MemoryStream(file), PdfDocumentOpenMode.Modify);
        modified.Pages.RemoveAt(0);
        modified.Pages.MovePage(1, 0);
        using (XGraphics g = XGraphics.FromPdfPage(modified.Pages[0], XGraphicsPdfPageOptions.Append)) g.DrawString("V", new XFont("Test-Regular", 20), XBrushes.Black, 80, 60);
        foreach (string line in read(Save(modified))) yield return "modified " + line;

        PdfDocument locked = PdfReader.Open(new MemoryStream(file), PdfDocumentOpenMode.Modify);
        locked.SecuritySettings.UserPassword = "user";
        locked.SecuritySettings.OwnerPassword = "owner";
        locked.SecuritySettings.PermitPrint = false;
        byte[] secret = Save(locked);
        yield return "no password: " + Error(() => PdfReader.Open(new MemoryStream(secret), PdfDocumentOpenMode.Import));
        yield return "wrong password: " + Error(() => PdfReader.Open(new MemoryStream(secret), "nope", PdfDocumentOpenMode.Import));
        yield return "user password to import: " + Error(() => PdfReader.Open(new MemoryStream(secret), "user", PdfDocumentOpenMode.Import));
        yield return "user password to modify: " + Error(() => PdfReader.Open(new MemoryStream(secret), "user", PdfDocumentOpenMode.Modify));
        yield return "owner password to modify: " + Error(() => PdfReader.Open(new MemoryStream(secret), "owner", PdfDocumentOpenMode.Modify));
    }

    private static IEnumerable<string> Errors()
    {
        yield return "no pages: " + Error(() => new PdfDocument().Save(new MemoryStream(), false));
        yield return "not a pdf: " + Error(() => PdfReader.Open(new MemoryStream(new byte[2000]), PdfDocumentOpenMode.Import));
        yield return "missing file: " + Error(() => PdfReader.Open("there-is-no-such-file.pdf", PdfDocumentOpenMode.Import));
        yield return "missing font: " + Error(() => _ = new XFont("There Is No Such Font", 10).Metrics);
        yield return "negative rectangle: " + Error(() => _ = new XRect(0, 0, -1, 1));
        yield return "bad color: " + Error(() => XColorResourceManager.GetKnownColor(0xff010203));
        yield return "bad rotation: " + Error(() => new PdfDocument().AddPage().Rotate = 45);
        yield return "null text: " + Error(() =>
        {
            using XGraphics g = XGraphics.FromPdfPage(new PdfDocument().AddPage());
            g.DrawString(null!, new XFont("Test-Regular", 10), XBrushes.Black, 0, 0);
        });
    }

    /// <summary>The size of a new page depends on the region of the machine, so scenarios set it.</summary>
    private static PdfPage A4Page(PdfDocument document)
    {
        PdfPage page = document.AddPage();
        page.Size = PageSize.A4;
        return page;
    }
}
