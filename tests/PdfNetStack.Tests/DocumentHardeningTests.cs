using System.Runtime.InteropServices;
using PdfNetStack.Objects;
using PdfNetStack.Parsing;

namespace PdfNetStack.Tests;

/// <summary>Bounds, cancellation and cleanup on the open, merge, split and save paths of a document.</summary>
[TestClass]
public sealed class DocumentHardeningTests
{
    private static readonly PdfSaveOptions Plain = new() { Optimize = false };

    private static CancellationToken Cancelled()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        return source.Token;
    }

    private sealed class Recorder : IProgress<PdfProgress>
    {
        public List<PdfProgress> Reports { get; } = [];

        public void Report(PdfProgress value) => Reports.Add(value);

        public string[] Pairs() => [.. Reports.Select(r => $"{r.Completed}/{r.Total}")];
    }

    /// <summary>A stream that notes when it is disposed and can fail doing so.</summary>
    private sealed class TrackedStream(byte[] data, bool failOnDispose = false) : MemoryStream(data)
    {
        public bool Disposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
            if (disposing && failOnDispose) throw new IOException("The stream cannot be closed.");
        }
    }

    private static byte[] Pdf(params string[] pages) => PdfBuilder.Simple(pages).Build();

    [TestMethod]
    public async Task MergeAsyncDisposesAnInputWhenCancelledBeforeItIsOpened()
    {
        var input = new TrackedStream(Pdf("A"));
        using var output = new MemoryStream();

        await Assert.ThrowsAsync<OperationCanceledException>(() => PdfDocument.MergeAsync([input], output, Cancelled()));

        Assert.IsTrue(input.Disposed);
    }

    [TestMethod]
    public async Task MergeAsyncDisposesAnInputWhenCancelledAfterItsPagesAreCopied()
    {
        using var source = new CancellationTokenSource();
        var first = new TrackedStream(Pdf("A"));
        var second = new TrackedStream(Pdf("B"));
        var recorder = new Recorder();
        using var output = new MemoryStream();

        IEnumerable<Stream> Inputs()
        {
            yield return first;
            source.Cancel();
            yield return second;
        }

        await Assert.ThrowsAsync<OperationCanceledException>(() => PdfDocument.MergeAsync(Inputs(), output, null, recorder, source.Token));

        Assert.IsTrue(first.Disposed);
        Assert.IsTrue(second.Disposed, "The input reached after the token fired is still released.");
        Assert.IsEmpty(recorder.Reports.Skip(1));
    }

    [TestMethod]
    [DoNotParallelize]
    public async Task MergeAsyncReleasesTheOpenedSourceWhenDisposingTheInputFails()
    {
        // A copy spooled to a file holds a handle; /dev/fd and /proc/self/fd list them.
        string? fds = new[] { "/proc/self/fd", "/dev/fd" }.FirstOrDefault(Directory.Exists);
        if (fds is null || RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) Assert.Inconclusive("Open handles cannot be counted here.");

        using var temp = new TempFolder();
        var options = new PdfMergeOptions { LoadOptions = new PdfLoadOptions { Mode = PdfLoadMode.OnDemand, SpoolThreshold = 0, TempDirectory = temp.Path } };
        var input = new TrackedStream(Pdf("A"), failOnDispose: true);
        using var output = new MemoryStream();
        int before = Directory.GetFileSystemEntries(fds).Length;

        await Assert.ThrowsAsync<IOException>(() => PdfDocument.MergeAsync([input], output, options));

        Assert.AreEqual(before, Directory.GetFileSystemEntries(fds).Length, "The source's temporary copy is closed.");
    }

    [TestMethod]
    public async Task MergeAsyncOfInputsWithoutPagesThrowsInvalidOperationAndWritesNothing()
    {
        using var output = new MemoryStream();

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => PdfDocument.MergeAsync([], output));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => PdfDocument.MergeAsync([new MemoryStream(Pdf())], output));

        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task MergeAsyncPassesOnLimitSecurityAndOutputErrors()
    {
        PdfBuilder encrypted = PdfBuilder.Simple("A");
        encrypted.Set(50, "<</Filter/Custom/V 1/R 2/O(x)/U(x)/P -4>>");
        var tooLong = new PdfMergeOptions { LoadOptions = new PdfLoadOptions { Mode = PdfLoadMode.OnDemand, Limits = PdfLimits.Default with { MaxInputBytes = 100 } } };
        using var output = new MemoryStream();

        await Assert.ThrowsExactlyAsync<PdfLimitExceededException>(() => PdfDocument.MergeAsync([new MemoryStream(Pdf("A"))], output, tooLong));
        await Assert.ThrowsExactlyAsync<NotSupportedException>(() => PdfDocument.MergeAsync([new MemoryStream(encrypted.Build("/Encrypt 50 0 R/ID[<00><00>]"))], output));
        await Assert.ThrowsExactlyAsync<NotSupportedException>(() => PdfDocument.MergeAsync([new MemoryStream(Pdf("A"))], new MemoryStream([], writable: false)));

        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task MergeExtractAndSplitRefuseASourceThatForbidsCopying()
    {
        PdfDocument original = PdfDocument.Open(Pdf("A", "B"));
        original.Security.Encrypt("user", "owner", PdfPermissions.Print);
        byte[] locked = original.ToArray();
        using PdfDocument asUser = PdfDocument.Open(locked, "user");
        using var output = new MemoryStream();
        var options = new PdfMergeOptions { LoadOptions = new PdfLoadOptions { Mode = PdfLoadMode.OnDemand, Password = "user" } };

        Assert.ThrowsExactly<InvalidOperationException>(() => PdfDocument.Merge([asUser]));
        Assert.ThrowsExactly<InvalidOperationException>(() => asUser.ExtractPages(0, 1));
        Assert.ThrowsExactly<InvalidOperationException>(() => asUser.Split().First());
        Assert.ThrowsExactly<InvalidOperationException>(() => asUser.SplitTo(_ => new MemoryStream()));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => PdfDocument.MergeAsync([new MemoryStream(locked)], output, options));

        Assert.AreEqual(0, output.Length);
        Assert.HasCount(2, PdfDocument.Merge([PdfDocument.Open(locked, "owner")]).Pages);
    }

    [TestMethod]
    public void MergeChecksTheTokenBeforeItReadsTheSequence()
    {
        int pulled = 0;

        IEnumerable<PdfDocument> Lazy()
        {
            pulled++;
            yield return PdfDocument.Open(Pdf("A"));
        }

        Assert.ThrowsExactly<OperationCanceledException>(() => PdfDocument.Merge(Lazy(), Cancelled()));

        Assert.AreEqual(0, pulled);
    }

    [TestMethod]
    public void MergeWithoutProgressTakesTheSequenceOneDocumentAtATime()
    {
        using var source = new CancellationTokenSource();
        int pulled = 0;

        IEnumerable<PdfDocument> Lazy()
        {
            for (int i = 0; i < 5; i++)
            {
                pulled++;
                if (i == 1) source.Cancel();
                yield return PdfDocument.Open(Pdf("A"));
            }
        }

        Assert.ThrowsExactly<OperationCanceledException>(() => PdfDocument.Merge(Lazy(), source.Token));

        Assert.AreEqual(2, pulled);
    }

    [TestMethod]
    public void MergeWithProgressStillReportsTheTotal()
    {
        var recorder = new Recorder();
        PdfDocument merged = PdfDocument.Merge([PdfDocument.Open(Pdf("A", "B")), PdfDocument.Open(Pdf("C"))], recorder);

        Assert.HasCount(3, merged.Pages);
        CollectionAssert.AreEqual(new[] { "2/3", "3/3" }, recorder.Pairs());
    }

    [TestMethod]
    public void SplitReportsTheTotalItStartedWith()
    {
        PdfDocument doc = PdfDocument.Open(Pdf("A", "B"));
        var recorder = new Recorder();

        using IEnumerator<PdfDocument> parts = doc.Split(recorder).GetEnumerator();
        Assert.IsTrue(parts.MoveNext());
        doc.Pages.RemoveAt(1);
        Assert.IsTrue(parts.MoveNext());

        CollectionAssert.AreEqual(new[] { "1/2", "2/2" }, recorder.Pairs());
    }

    [TestMethod]
    public void SplitToReportsTheTotalItStartedWith()
    {
        PdfDocument doc = PdfDocument.Open(Pdf("A", "B"));
        var recorder = new Recorder();

        doc.SplitTo(i =>
        {
            if (i == 0) doc.Pages.RemoveAt(1);
            return new MemoryStream();
        }, Plain, recorder);

        CollectionAssert.AreEqual(new[] { "1/2", "2/2" }, recorder.Pairs());
    }

    [TestMethod]
    public async Task SplitToAsyncReportsTheTotalItStartedWith()
    {
        PdfDocument doc = PdfDocument.Open(Pdf("A", "B"));
        var recorder = new Recorder();

        await doc.SplitToAsync(i =>
        {
            if (i == 0) doc.Pages.RemoveAt(1);
            return new MemoryStream();
        }, Plain, recorder);

        CollectionAssert.AreEqual(new[] { "1/2", "2/2" }, recorder.Pairs());
    }

    [TestMethod]
    public void AnIncrementalSaveInPlaceKeepsTheDecodeBudgetOfTheBaseline()
    {
        byte[] pdf = PdfBuilder.Simple("A", "B").BuildWithXrefStream(new HashSet<int> { 1, 2, 3, 5, 7 });
        using var stream = new MemoryStream();
        stream.Write(pdf);
        stream.Position = 0;
        using PdfDocument doc = PdfDocument.Open(stream, new PdfLoadOptions { Mode = PdfLoadMode.OnDemand });

        doc.Pages[0].Rotation = 90;
        doc.SaveIncremental(stream);
        doc.Pages[1].Rotation = 90;
        long left = doc.Budget.DecodedBytesLeft;
        doc.SaveIncremental(stream);

        Assert.IsTrue(doc.Budget.DecodedBytesLeft < left, "The second save reads the first update's file through the budget.");
    }

    [TestMethod]
    public void AnUpdateThatCannotBeReadBackWithinTheBudgetStopsTheNextSaveBeforeItWrites()
    {
        // The catalog sits in an object stream and the cross-reference stream is large, so reading
        // the file back after an update costs far more decoding than the update itself.
        PdfBuilder b = PdfBuilder.Simple("A", "B");
        for (int n = 20; n < 5000; n++) b.Set(n, "null");
        byte[] pdf = b.BuildWithXrefStream(new HashSet<int> { 1, 2, 3, 5, 7 });

        // What opening and one save's comparison with the file decode; the budget leaves too little to read the file back.
        long opening, comparing;
        var ample = new PdfLoadOptions { Mode = PdfLoadMode.OnDemand, Limits = PdfLimits.Default with { MaxTotalDecodedBytes = 1L << 30 } };
        using (PdfDocument probe = PdfDocument.Open(new MemoryStream(pdf), ample))
        {
            opening = (1L << 30) - probe.Budget.DecodedBytesLeft;
            probe.Pages[0].Rotation = 90;
            long before = probe.Budget.DecodedBytesLeft;
            probe.SaveIncremental(new MemoryStream());
            comparing = before - probe.Budget.DecodedBytesLeft;
        }

        using var stream = new MemoryStream();
        stream.Write(pdf);
        stream.Position = 0;
        var tight = new PdfLoadOptions { Mode = PdfLoadMode.OnDemand, Limits = PdfLimits.Default with { MaxTotalDecodedBytes = opening + comparing + 1000 } };
        using PdfDocument doc = PdfDocument.Open(stream, tight);

        doc.Pages[0].Rotation = 90;
        doc.SaveIncremental(stream);
        long written = stream.Length;
        doc.Pages[1].Rotation = 90;

        for (int attempt = 0; attempt < 2; attempt++)
        {
            var e = Assert.ThrowsExactly<PdfLimitExceededException>(() => doc.SaveIncremental(stream));
            Assert.AreEqual(PdfLimitKind.TotalDecodedBytes, e.Limit);
            Assert.AreEqual(written, stream.Length, "A save that cannot read the file back writes nothing.");
        }

        using PdfDocument back = PdfDocument.Open(stream.ToArray());
        Assert.AreEqual(90, back.Pages[0].Rotation, "The first update is complete.");
        Assert.AreEqual(0, back.Pages[1].Rotation);
    }

    [TestMethod]
    public void AStreamDamagedAfterAnIncrementalSaveIsNotAppendedTo()
    {
        using var stream = new MemoryStream();
        stream.Write(Pdf("A", "B"));
        stream.Position = 0;
        using PdfDocument doc = PdfDocument.Open(stream, new PdfLoadOptions { Mode = PdfLoadMode.OnDemand });
        doc.Pages[0].Rotation = 90;
        doc.SaveIncremental(stream);

        // Someone else breaks the update's startxref offset, so the file only reads when rebuilt.
        byte[] bytes = stream.ToArray();
        int at = Compat.Latin1.GetString(bytes).LastIndexOf("startxref\n", StringComparison.Ordinal) + "startxref\n".Length;
        for (; bytes[at] is >= (byte)'0' and <= (byte)'9'; at++) stream.GetBuffer()[at] = (byte)'9';
        long length = stream.Length;
        doc.Pages[1].Rotation = 90;

        Assert.ThrowsExactly<NotSupportedException>(() => doc.SaveIncremental(stream));
        Assert.AreEqual(length, stream.Length, "Nothing is written.");
    }

    [TestMethod]
    public void InspectChecksTheDeadlineAfterTheMetadataIsDecoded()
    {
        PdfBuilder b = PdfBuilder.Simple("A");
        b.Set(1, "<</Type/Catalog/Pages 2 0 R/Metadata 99 0 R>>");
        b.SetStream(99, "/Type/Metadata/Subtype/XML/Filter/FlateDecode", PdfBuilder.Deflate(new byte[128 << 20]));
        byte[] pdf = b.Build();
        PdfInspector.Inspect(pdf);

        // Everything before the metadata is a few objects; decoding 128 MiB takes far longer than 5 ms.
        var limits = PdfLimits.Default with { Timeout = TimeSpan.FromMilliseconds(5) };
        var e = Assert.ThrowsExactly<PdfLimitExceededException>(() => PdfInspector.Inspect(pdf, limits));

        Assert.AreEqual(PdfLimitKind.Timeout, e.Limit);
    }

    [TestMethod]
    [DataRow(PdfLoadMode.InMemory)]
    [DataRow(PdfLoadMode.OnDemand)]
    public void AMisplacedXrefStreamEntryDoesNotHideARootThatPointsAtIt(PdfLoadMode mode)
    {
        // Object 7 is the xref stream; its own entry points at the catalog and /Root names 7.
        byte[] pdf = PdfBuilder.Simple("A").BuildWithXrefStream(root: 7, misplaceOwnEntry: true);

        using PdfDocument doc = PdfDocument.Open(pdf, new PdfLoadOptions { Mode = mode });

        Assert.AreEqual("A", doc.Pages[0].ExtractText().Trim());
    }

#if NET
    [TestMethod]
    [DoNotParallelize]
    public void ObjectStreamsClaimingMoreEntriesThanTheyHoldAllocateNothingForThem()
    {
        byte[] sound = PdfBuilder.Simple("A").Build();
        int xref = Compat.Latin1.GetString(sound).LastIndexOf("\nxref", StringComparison.Ordinal);
        var damaged = new MemoryStream();
        damaged.Write(sound, 0, xref + 1);
        for (int n = 10; n < 210; n++)
        {
            damaged.Write(Compat.Latin1.GetBytes($"{n} 0 obj\n<</Type/ObjStm/N 1000000/First 0/Length 0>>\nstream\n\nendstream\nendobj\n"));
        }

        byte[] pdf = damaged.ToArray();
        PdfDocument.Open(sound);

        long before = GC.GetAllocatedBytesForCurrentThread();
        using PdfDocument doc = PdfDocument.Open(pdf);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.AreEqual("A", doc.Pages[0].ExtractText().Trim());
        Assert.IsTrue(allocated < 64L << 20, $"Opening allocated {allocated >> 20} MiB.");
    }
#endif

    [TestMethod]
    public void APageListedManyTimesIsChargedToTheBudgetForEachCopy()
    {
        PdfBuilder b = PdfBuilder.Simple("A");
        b.Set(2, $"<</Type/Pages/Kids[{string.Join(" ", Enumerable.Repeat("5 0 R", 20_000))}]/Count 20000>>");
        byte[] pdf = b.Build();
        var limited = new PdfLoadOptions { Limits = PdfLimits.Default with { MaxTotalDecodedBytes = 64 << 10 } };

        var e = Assert.ThrowsExactly<PdfLimitExceededException>(() => PdfDocument.Open(pdf, limited));

        Assert.AreEqual(PdfLimitKind.TotalDecodedBytes, e.Limit);
        Assert.HasCount(20_000, PdfDocument.Open(pdf).Pages);
    }

    /// <summary>A stream that cannot seek and hands out one byte per read, slowly.</summary>
    private sealed class TricklingStream(byte[] data) : Stream
    {
        private int _at;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_at >= data.Length || count == 0) return 0;
            Thread.Sleep(2);
            buffer[offset] = data[_at++];
            return 1;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [TestMethod]
    [DataRow(PdfLoadMode.InMemory)]
    [DataRow(PdfLoadMode.OnDemand)]
    public void TheTimeoutBoundsReadingAStreamThatTrickles(PdfLoadMode mode)
    {
        // About 1 KB at 2 ms a byte is two seconds of reading; the limit is a tenth of a second.
        byte[] pdf = Pdf("A", "B", "C");
        var options = new PdfLoadOptions { Mode = mode, Limits = PdfLimits.Default with { Timeout = TimeSpan.FromMilliseconds(100) } };

        var e = Assert.ThrowsExactly<PdfLimitExceededException>(() => PdfDocument.Open(new TricklingStream(pdf), options));

        Assert.AreEqual(PdfLimitKind.Timeout, e.Limit);
    }

    [TestMethod]
    [DataRow(PdfLoadMode.InMemory)]
    [DataRow(PdfLoadMode.OnDemand)]
    public async Task TheTimeoutBoundsReadingAStreamAsynchronouslyToo(PdfLoadMode mode)
    {
        byte[] pdf = Pdf("A", "B", "C");
        var options = new PdfLoadOptions { Mode = mode, Limits = PdfLimits.Default with { Timeout = TimeSpan.FromMilliseconds(100) } };

        PdfLimitExceededException e = await Assert.ThrowsExactlyAsync<PdfLimitExceededException>(() => PdfDocument.OpenAsync(new TricklingStream(pdf), options));

        Assert.AreEqual(PdfLimitKind.Timeout, e.Limit);
    }

    [TestMethod]
    public void TheTimeoutBoundsParsingADocumentOpenedOnDemandFromMemory()
    {
        byte[] pdf = Pdf("A");
        var options = new PdfLoadOptions { Mode = PdfLoadMode.OnDemand, Limits = PdfLimits.Default with { Timeout = TimeSpan.FromTicks(1) } };

        var e = Assert.ThrowsExactly<PdfLimitExceededException>(() => PdfDocument.Open(pdf.AsMemory(), options));

        Assert.AreEqual(PdfLimitKind.Timeout, e.Limit);
    }

    [TestMethod]
    [DataRow(PdfLoadMode.InMemory)]
    [DataRow(PdfLoadMode.OnDemand)]
    public void AFileOverTheInputLimitIsRefusedAndReleased(PdfLoadMode mode)
    {
        using var temp = new TempFolder();
        string path = Path.Combine(temp.Path, "big.pdf");
        File.WriteAllBytes(path, Pdf("A"));
        var options = new PdfLoadOptions { Mode = mode, Limits = PdfLimits.Default with { MaxInputBytes = 100 } };

        var e = Assert.ThrowsExactly<PdfLimitExceededException>(() => PdfDocument.Open(path, options));

        Assert.AreEqual(PdfLimitKind.InputBytes, e.Limit);
        AssertNoHandleOn(path);
        File.Delete(path);
        Assert.IsFalse(File.Exists(path));
    }

    /// <summary>
    /// Fails while a handle is open on <paramref name="path"/>. Deleting the file would only tell
    /// on Windows: elsewhere an open file can be deleted. Opening it unshared tells everywhere:
    /// Windows refuses it while any handle is open, and on Unix .NET locks the files it opens
    /// with flock, shared for a reader, so an unshared open is refused while the reader is open.
    /// </summary>
    private static void AssertNoHandleOn(string path)
    {
        bool unlocked = (AppContext.TryGetSwitch("System.IO.DisableFileLocking", out bool off) && off)
            || Environment.GetEnvironmentVariable("DOTNET_SYSTEM_IO_DISABLEFILELOCKING") is "1" or "true";
        if (unlocked && !RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) Assert.Inconclusive("File locking is disabled, so an open handle cannot be seen here.");

        try
        {
            new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();
        }
        catch (IOException ex)
        {
            Assert.Fail($"A handle is still open on the file: {ex.Message}");
        }
    }

    /// <summary>A form of <paramref name="fields"/> text fields whose widgets name page <paramref name="pageOf"/> by /P and are on no page's /Annots.</summary>
    private static byte[] FormWithPageReferences(int pages, int fields, Func<int, int> pageOf)
    {
        PdfBuilder b = PdfBuilder.Simple([.. Enumerable.Range(1, pages).Select(i => "P" + i)]);
        int firstField = b.NextNumber;
        var refs = new List<string>();
        for (int i = 0; i < fields; i++)
        {
            int page = 5 + (pageOf(i) * 2);
            b.Set(firstField + i, $"<</FT/Tx/T(f{i})/Subtype/Widget/Rect[0 0 10 10]/P {page} 0 R>>");
            refs.Add($"{firstField + i} 0 R");
        }

        b.Set(1, $"<</Type/Catalog/Pages 2 0 R/AcroForm<</Fields[{string.Join(" ", refs)}]>>>>");
        return b.Build();
    }

    [TestMethod]
    public void TheFieldsOfAFormAreGatheredUnderTheCallersToken()
    {
        using PdfDocument doc = PdfDocument.Open(FormWithPageReferences(1, 3, _ => 0));

        Assert.ThrowsExactly<OperationCanceledException>(() => doc.Form.Collect(Cancelled()));
        Assert.HasCount(3, doc.Form.Collect(CancellationToken.None));
    }

    /// <summary>Cancels its token on the first read after <see cref="BeforeCancel"/> is set, which it calls first.</summary>
    private sealed class CancellingStream(byte[] data, CancellationTokenSource source) : MemoryStream(data)
    {
        public Action? BeforeCancel { get; set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (BeforeCancel is { } before)
            {
                BeforeCancel = null;
                before();
                source.Cancel();
            }

            return base.Read(buffer, offset, count);
        }
    }

    /// <summary>A form with one field on the first of <paramref name="pages"/> pages; each page lists its annotations in an array object of its own.</summary>
    private static byte[] FormOverPagesWithOwnAnnotationArrays(int pages)
    {
        var b = new PdfBuilder();
        const int firstPage = 10;
        int firstArray = firstPage + pages;
        var kids = new List<string>();
        for (int i = 0; i < pages; i++)
        {
            b.Set(firstPage + i, $"<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Annots {firstArray + i} 0 R>>");
            b.Set(firstArray + i, i == 0 ? "[3 0 R]" : "[]");
            kids.Add($"{firstPage + i} 0 R");
        }

        b.Set(1, "<</Type/Catalog/Pages 2 0 R/AcroForm<</Fields[3 0 R]>>>>");
        b.Set(2, $"<</Type/Pages/Kids[{string.Join(" ", kids)}]/Count {pages}>>");
        b.Set(3, $"<</FT/Tx/T(name)/Subtype/Widget/Rect[0 0 10 10]/P {firstPage} 0 R>>");
        return b.Build();
    }

    [TestMethod]
    public void GatheringTheFieldsStopsReadingThePagesOnceCancelled()
    {
        using var source = new CancellationTokenSource();
        using var stream = new CancellingStream(FormOverPagesWithOwnAnnotationArrays(200), source);
        using PdfDocument doc = PdfDocument.Open(stream, new PdfLoadOptions { Mode = PdfLoadMode.OnDemand });

        // The pages' annotation arrays are read from the file only now; the first read cancels.
        int parsed = -1;
        stream.BeforeCancel = () => parsed = doc.CachedObjectCount;
        Assert.ThrowsExactly<OperationCanceledException>(() => doc.Form.Collect(source.Token));

        Assert.AreNotEqual(-1, parsed, "The scan read the file.");
        Assert.IsLessThanOrEqualTo(1, doc.CachedObjectCount - parsed, $"{doc.CachedObjectCount - parsed} annotation arrays read after cancelling.");
        Assert.HasCount(1, doc.Form.Collect(CancellationToken.None));
    }

    [TestMethod]
    public void AWidgetFindsItsPageThroughPWhenNoPageListsIt()
    {
        using PdfDocument doc = PdfDocument.Open(FormWithPageReferences(4, 8, i => i % 4));

        PdfPage?[] pages = [.. doc.Form.Fields.Select(f => f.Widgets[0].Page)];

        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 0, 1, 2, 3 }, pages.Select(p => doc.Pages.ToList().IndexOf(p!)).ToArray());
    }

    /// <summary>A parent field with <paramref name="entries"/> and two child fields, a and b, that inherit its value.</summary>
    private static byte[] FormWithInheritedValue(string entries)
    {
        PdfBuilder b = PdfBuilder.Simple("A");
        b.Set(10, $"<<{entries}/T(parent)/Kids[11 0 R 12 0 R]>>");
        b.Set(11, "<</T(a)/Parent 10 0 R/Subtype/Widget/Rect[0 0 100 20]/P 5 0 R>>");
        b.Set(12, "<</T(b)/Parent 10 0 R/Subtype/Widget/Rect[0 30 100 50]/P 5 0 R>>");
        b.Set(1, "<</Type/Catalog/Pages 2 0 R/AcroForm<</Fields[10 0 R]>>>>");
        return b.Build();
    }

    [TestMethod]
    public void ClearingATextFieldHidesTheValueOfItsParent()
    {
        using PdfDocument doc = PdfDocument.Open(FormWithInheritedValue("/FT/Tx/V(old)"));
        Assert.AreEqual("old", doc.Form["parent.a"]!.Value);

        doc.Form.Fill(new Dictionary<string, string> { ["parent.a"] = null! });

        using PdfDocument saved = PdfDocument.Open(doc.ToArray(Plain));
        foreach (PdfDocument read in new[] { doc, saved })
        {
            Assert.AreEqual("", ((PdfTextField)read.Form["parent.a"]!).Text);
            Assert.AreEqual("old", read.Form["parent.b"]!.Value, "The sibling keeps the parent's value.");
        }
    }

    [TestMethod]
    [DataRow("/Ff 131072", "(x)", false, DisplayName = "combo box")]
    [DataRow("", "(x)", false, DisplayName = "list box")]
    [DataRow("/Ff 2097152", "[(x)]", true, DisplayName = "multiple selection list box")]
    public void ClearingAChoiceFieldHidesTheValueOfItsParent(string flags, string value, bool multiple)
    {
        using PdfDocument doc = PdfDocument.Open(FormWithInheritedValue($"/FT/Ch{flags}/Opt[(x)(y)]/V{value}"));
        Assert.AreEqual("x", doc.Form["parent.a"]!.Value);

        doc.Form.Fill(new Dictionary<string, string> { ["parent.a"] = "" });

        // A field of one selection holds a text string, a multiple selection list box an array
        // (ISO 32000-1, 12.7.4.4); cleared, each holds an empty value of its own kind.
        PdfObject? cleared = doc.Form["parent.a"]!.Dictionary["V"];
        Assert.IsTrue(multiple ? cleared is PdfArray { Count: 0 } : cleared is PdfString s && s.ToText().Length == 0, $"The cleared field holds {cleared}.");
        using PdfDocument saved = PdfDocument.Open(doc.ToArray(Plain));
        foreach (PdfDocument read in new[] { doc, saved })
        {
            Assert.IsEmpty(((PdfChoiceField)read.Form["parent.a"]!).SelectedValues);
            Assert.IsNull(read.Form["parent.a"]!.Value);
            Assert.AreEqual("x", read.Form["parent.b"]!.Value, "The sibling keeps the parent's value.");
        }
    }

    [TestMethod]
    public void ClearingAFieldWithNothingToInheritRemovesItsValue()
    {
        using PdfDocument doc = PdfDocument.Open(FormWithInheritedValue("/FT/Tx"));
        var a = (PdfTextField)doc.Form["parent.a"]!;
        a.Text = "new";

        a.Text = null;

        Assert.IsNull(a.Text);
        Assert.IsNull(a.Dictionary["V"]);
    }

    /// <summary>
    /// A page tree whose root lists A then X: A leads down a chain of nodes that reaches X one
    /// level deeper than the tree is read, and X, also the root's own kid, holds the only page.
    /// </summary>
    private static byte[] PageTreeReachingANodeTooDeepFirst()
    {
        PdfBuilder b = PdfBuilder.Simple("A");
        const int x = 100, chain = 101;
        b.Set(x, "<</Type/Pages/Kids[5 0 R]/Count 1>>");
        for (int i = 0; i < PdfDocument.MaxPageTreeDepth; i++)
        {
            int kid = i == PdfDocument.MaxPageTreeDepth - 1 ? x : chain + i + 1;
            b.Set(chain + i, $"<</Type/Pages/Kids[{kid} 0 R]/Count 1>>");
        }

        b.Set(5, $"<</Type/Page/Parent {x} 0 R/MediaBox[0 0 612 792]/Resources<</Font<</F1 3 0 R>>>>/Contents 4 0 R>>");
        b.Set(2, $"<</Type/Pages/Kids[{chain} 0 R {x} 0 R]/Count 1>>");
        return b.Build();
    }

    [TestMethod]
    public void ANodeFirstReachedTooDeepIsStillReadWhereItIsShallow()
    {
        byte[] pdf = PageTreeReachingANodeTooDeepFirst();

        using PdfDocument doc = PdfDocument.Open(pdf);

        Assert.HasCount(1, doc.Pages);
        Assert.AreEqual("A", doc.Pages[0].ExtractText().Trim());
        Assert.IsFalse(doc.Diagnostics.Any(d => d.Message.Contains("more than once")), "The node was not read twice.");
        Assert.IsTrue(doc.Diagnostics.Any(d => d.Message.Contains("nests deeper than")));
        Assert.AreEqual(1, PdfInspector.Inspect(pdf).PageCount, "The inspector counts pages as the document reads them.");
    }

    [TestMethod]
    public void APageTreeLoopIsStillReadOnce()
    {
        PdfBuilder b = PdfBuilder.Simple("A");
        b.Set(2, "<</Type/Pages/Kids[2 0 R 5 0 R 2 0 R]/Count 1>>");
        byte[] pdf = b.Build();

        using PdfDocument doc = PdfDocument.Open(pdf);

        Assert.HasCount(1, doc.Pages);
        Assert.IsTrue(doc.Diagnostics.Any(d => d.Message.Contains("more than once")));
        Assert.AreEqual(1, PdfInspector.Inspect(pdf).PageCount);
    }

    private sealed class TempFolder : IDisposable
    {
        public TempFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pdfnetstack-hardening-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
