using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using PdfNetStack.Filters;
using PdfNetStack.Imaging;
using PdfNetStack.Optimization;
using PdfNetStack.Objects;
using PdfNetStack.Parsing;
using PdfNetStack.Writing;

namespace PdfNetStack.Tests;

/// <summary>Limits and cancellation of the optimizer, the decoders and the image decoding.</summary>
[TestClass]
public sealed class OptimizerHardeningTests
{
    private const int Chunk = 81920;

    private static CancellationToken Cancelled()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        return source.Token;
    }

    /// <summary>A valid PDF of about <paramref name="size"/> bytes, padded with an incompressible stream.</summary>
    private static byte[] PaddedPdf(int size)
    {
        PdfBuilder b = PdfBuilder.Simple("x");
        byte[] filler = new byte[size];
        new Random(5).NextBytes(filler);
        b.AddStream("", filler);
        return b.Build();
    }

    /// <summary>
    /// A stream that cannot seek and fails the test once it has served more than <paramref name="allowance"/>
    /// bytes while nothing has reached <paramref name="output"/>: the input must not be taken in
    /// beyond the limit before it is passed on.
    /// </summary>
    private sealed class GuardedStream(byte[] data, long allowance, Stream output) : Stream
    {
        private int _position;

        public long Served { get; private set; }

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
            if (Served > allowance && output.Length == 0) throw new InvalidOperationException("The input was read past the limit before it was passed on.");
            int n = Math.Min(count, data.Length - _position);
            Buffer.BlockCopy(data, _position, buffer, offset, n);
            _position += n;
            Served += n;
            return n;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static async Task<(PdfOptimizationResult Result, byte[] Output)> OptimizeForwardOnly(byte[] input, PdfOptimizerOptions options, long cap)
    {
        using var output = new MemoryStream();
        using var guarded = new GuardedStream(input, cap + 2 * Chunk, output);
        PdfOptimizationResult result = await PdfOptimizer.OptimizeAsync(guarded, output, options);
        return (result, output.ToArray());
    }

    /// <summary>
    /// A stream that cannot seek and reads only asynchronously: it serves <paramref name="data"/>,
    /// then, unless <paramref name="endless"/>, waits for more forever and ignores any token, as a
    /// stalled connection behind a stream that does not observe one would.
    /// </summary>
    private sealed class StalledStream(byte[] data, bool endless = false) : Stream
    {
        private int _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Serve(buffer.AsSpan(offset, count)) is { } n ? Task.FromResult(n) : new TaskCompletionSource<int>().Task;

#if NET
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Serve(buffer.Span) is { } n ? ValueTask.FromResult(n) : new ValueTask<int>(new TaskCompletionSource<int>().Task);
#endif

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        /// <summary>Bytes copied into <paramref name="into"/>, or null once the stream has stalled.</summary>
        private int? Serve(Span<byte> into)
        {
            if (endless) return into.Length;
            if (_position == data.Length) return null;
            int n = Math.Min(into.Length, data.Length - _position);
            data.AsSpan(_position, n).CopyTo(into);
            _position += n;
            return n;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>
    /// Runs the call on the thread pool, as an input that never makes it wait would never hand
    /// back control, and fails the test if it has not ended long after its time limit.
    /// </summary>
    private static async Task<PdfLimitExceededException> EndsAtTheTimeLimit(Func<Task<PdfOptimizationResult>> call)
    {
        Task<PdfOptimizationResult> run = Task.Run(call);
        Assert.AreSame(run, await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(30))), "The call ends at its time limit.");
        return await Assert.ThrowsExactlyAsync<PdfLimitExceededException>(() => run);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task InputThatStallsEndsAtTheTimeLimit(bool streaming)
    {
        var options = new PdfOptimizerOptions { Streaming = streaming, Limits = new PdfLimits { Timeout = TimeSpan.FromMilliseconds(200) } };
        using var output = new MemoryStream();

        PdfLimitExceededException e = await EndsAtTheTimeLimit(() => PdfOptimizer.OptimizeAsync(new StalledStream(PaddedPdf(1 << 16)), output, options));

        Assert.AreEqual(PdfLimitKind.Timeout, e.Limit);
        Assert.AreEqual(0, output.Length, "An input that was not read in full is not written.");
    }

    [TestMethod]
    [DoNotParallelize] // reads that never wait allocate for the whole time limit, which tests measuring the process's allocations would count
    [DataRow(false)]
    [DataRow(true)]
    public async Task EndlessInputOverTheLimitEndsAtTheTimeLimit(bool streaming)
    {
        var options = new PdfOptimizerOptions { Streaming = streaming, Limits = new PdfLimits { MaxInputBytes = 64 << 10, Timeout = TimeSpan.FromMilliseconds(200) } };

        PdfLimitExceededException e = await EndsAtTheTimeLimit(() => PdfOptimizer.OptimizeAsync(new StalledStream([], endless: true), Stream.Null, options));

        Assert.AreEqual(PdfLimitKind.Timeout, e.Limit);
    }

    /// <summary>
    /// A memory stream whose first read returns only once <paramref name="wait"/> has passed since
    /// it began, by the clock the deadline also reads.
    /// </summary>
    private sealed class SlowStartStream(byte[] data, TimeSpan wait) : MemoryStream(data)
    {
        private int _started;

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (Interlocked.Exchange(ref _started, 1) == 0)
            {
                var clock = Stopwatch.StartNew();
                while (clock.Elapsed < wait) Thread.Sleep(wait - clock.Elapsed + TimeSpan.FromMilliseconds(1));
            }

            return base.Read(buffer, offset, count);
        }
    }

    [TestMethod]
    public async Task StreamingScanCountsTowardTheTimeLimit()
    {
        // The deadline starts before the first read, which outlasts it: the scan, and so the run,
        // is past its time whatever the passes after it would take.
        byte[] input = PaddedPdf(1 << 20);
        var limit = TimeSpan.FromMilliseconds(500);
        var options = new PdfOptimizerOptions { Streaming = true, RecompressStreams = false, MinSavingPercent = 0, Limits = new PdfLimits { Timeout = limit } };
        using var source = new SlowStartStream(input, limit + TimeSpan.FromMilliseconds(50));
        using var output = new MemoryStream();

        PdfOptimizationResult result = await PdfOptimizer.OptimizeAsync(source, output, options);

        Assert.AreEqual(OptimizationDisposition.LimitExceeded, result.Disposition, result.Reason);
        Assert.AreEqual(PdfLimitKind.Timeout, result.Diagnostics.Single().Limit);
        CollectionAssert.AreEqual(input, output.ToArray());
    }

    /// <summary>
    /// A candidate file whose flush, after the writer's last check, ends as soon as <paramref name="deadline"/>
    /// has passed, whether or not its timer has fired yet.
    /// </summary>
    private sealed class LateFlushStream(Deadline deadline) : MemoryStream
    {
        public override void Flush()
        {
            SpinWait.SpinUntil(() => deadline.Passed, TimeSpan.FromSeconds(30));
            base.Flush();
        }
    }

    [TestMethod]
    public void StreamingRewriteFinishedPastTheTimeLimitIsNotDelivered()
    {
        // 64 KiB of zeros stored unfiltered: any rewrite saves most of the file.
        PdfBuilder b = PdfBuilder.Simple("x");
        b.AddStream("", new byte[64 << 10]);
        var source = new PdfOptimizer.Source(b.Build());
        var limits = new PdfLimits { Timeout = TimeSpan.FromSeconds(1) };
        var options = new PdfOptimizerOptions { Streaming = true, Verify = false, Limits = limits };

        // A first run, without a time limit, warms the passes up and shows the rewrite is kept.
        PdfOptimizer.StreamedOutcome untimed = PdfOptimizer.RunStreaming(source, new MemoryStream(), options with { Limits = PdfLimits.Default }, default, CancellationToken.None);
        Deadline deadline = Deadline.Start(limits);
        PdfOptimizer.StreamedOutcome late = PdfOptimizer.RunStreaming(source, new LateFlushStream(deadline), options, deadline, CancellationToken.None);

        Assert.AreEqual(OptimizationDisposition.Optimized, untimed.Disposition, untimed.Reason);
        Assert.AreEqual(OptimizationDisposition.LimitExceeded, late.Disposition, late.Reason);
        Assert.IsFalse(late.Rewritten, "The input is written instead.");
    }

    [TestMethod]
    public async Task StreamingSpoolStopsAtTheLimit()
    {
        byte[] input = PaddedPdf(1 << 20);
        var options = new PdfOptimizerOptions { Streaming = true, Limits = new PdfLimits { MaxInputBytes = 64 << 10 } };

        (PdfOptimizationResult result, byte[] output) = await OptimizeForwardOnly(input, options, 64 << 10);

        Assert.AreEqual(OptimizationDisposition.LimitExceeded, result.Disposition);
        CollectionAssert.AreEqual(input, output);
        Assert.AreEqual(PdfLimitKind.InputBytes, result.Diagnostics.Single().Limit);
    }

    [TestMethod]
    public async Task StreamingSpoolStopsAtTheOptionLimit()
    {
        byte[] input = PaddedPdf(1 << 20);
        var options = new PdfOptimizerOptions { Streaming = true, MaxInputBytes = 64 << 10 };

        (PdfOptimizationResult result, byte[] output) = await OptimizeForwardOnly(input, options, 64 << 10);

        Assert.AreEqual(OptimizationDisposition.UnsupportedRetained, result.Disposition);
        CollectionAssert.AreEqual(input, output);
    }

    [TestMethod]
    public async Task BufferedInputStopsAtTheLimit()
    {
        byte[] input = PaddedPdf(1 << 20);
        var options = new PdfOptimizerOptions { Limits = new PdfLimits { MaxInputBytes = 64 << 10 } };

        (PdfOptimizationResult result, byte[] output) = await OptimizeForwardOnly(input, options, 64 << 10);

        Assert.AreEqual(OptimizationDisposition.LimitExceeded, result.Disposition);
        CollectionAssert.AreEqual(input, output);
        Assert.AreEqual(PdfLimitKind.InputBytes, result.Diagnostics.Single().Limit);
    }

    [TestMethod]
    public async Task BufferedInputStopsAtTheOptionLimit()
    {
        byte[] input = PaddedPdf(1 << 20);
        var options = new PdfOptimizerOptions { MaxInputBytes = 64 << 10 };

        (PdfOptimizationResult result, byte[] output) = await OptimizeForwardOnly(input, options, 64 << 10);

        Assert.AreEqual(OptimizationDisposition.UnsupportedRetained, result.Disposition);
        CollectionAssert.AreEqual(input, output);
    }

    [TestMethod]
    public async Task SeekableInputOverTheLimitIsPassedThroughUnbuffered()
    {
        byte[] input = PaddedPdf(1 << 20);
        var options = new PdfOptimizerOptions { Limits = new PdfLimits { MaxInputBytes = 64 << 10 } };
        using var source = new MemoryStream(input);
        using var output = new MemoryStream();

        PdfOptimizationResult result = await PdfOptimizer.OptimizeAsync(source, output, options);

        Assert.AreEqual(OptimizationDisposition.LimitExceeded, result.Disposition);
        CollectionAssert.AreEqual(input, output.ToArray());
    }

    [TestMethod]
    public async Task InvalidOptionsAreRefusedBeforeTheInputIsRead()
    {
        using var output = new MemoryStream();
        using var guarded = new GuardedStream(PaddedPdf(1 << 16), 0, output);

        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() =>
            PdfOptimizer.OptimizeAsync(guarded, output, new PdfOptimizerOptions { MaxInputBytes = -1 }));

        Assert.AreEqual(0, guarded.Served);
    }

    [TestMethod]
    public async Task FileOverTheLimitIsCopiedThroughWithoutBeingRead()
    {
        string directory = Path.Combine(Path.GetTempPath(), "pdfnetstack-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string source = Path.Combine(directory, "in.pdf");
            string destination = Path.Combine(directory, "out.pdf");
            byte[] input = PaddedPdf(10 << 20);
            File.WriteAllBytes(source, input);
            var options = new PdfOptimizerOptions { Limits = new PdfLimits { MaxInputBytes = 1024 } };

            // Only the part before the first suspension runs on this thread, and it is where a read
            // of the whole file would allocate its buffer.
#if NET
            long before = GC.GetAllocatedBytesForCurrentThread();
#endif
            Task<PdfOptimizationResult> running = PdfOptimizer.OptimizeFileAsync(source, destination, options);
#if NET
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
#endif
            PdfOptimizationResult result = await running;

            Assert.AreEqual(OptimizationDisposition.LimitExceeded, result.Disposition);
            Assert.AreEqual(PdfLimitKind.InputBytes, result.Diagnostics.Single().Limit);
            CollectionAssert.AreEqual(input, File.ReadAllBytes(destination));
#if NET
            Assert.IsLessThan(2 << 20, allocated, "The file must not be read into memory.");
#endif
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    [DoNotParallelize] // measures what the whole process allocates
    public async Task FileThatGrowsPastTheLimitIsNotReadIntoMemory()
    {
        // A named pipe has a length of 0 and then serves whatever its writer sends, as a file that
        // grows after its length was read would.
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) Assert.Inconclusive("Named pipes in the file system are Unix only.");
        string directory = Path.Combine(Path.GetTempPath(), "pdfnetstack-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string source = Path.Combine(directory, "in.pdf");
        Task? writer = null;
        try
        {
            string destination = Path.Combine(directory, "out.pdf");
            MakeFifo(source);
            byte[] input = PaddedPdf(16 << 20);
            writer = WriteToFifo(source, input);
            var options = new PdfOptimizerOptions { Limits = new PdfLimits { MaxInputBytes = 256 << 10 } };

#if NET
            long before = GC.GetTotalAllocatedBytes(true);
#endif
            PdfOptimizationResult result = await PdfOptimizer.OptimizeFileAsync(source, destination, options);
#if NET
            long allocated = GC.GetTotalAllocatedBytes(true) - before;
#endif
            await writer;

            Assert.AreEqual(OptimizationDisposition.LimitExceeded, result.Disposition);
            Assert.AreEqual(PdfLimitKind.InputBytes, result.Diagnostics.Single().Limit);
            CollectionAssert.AreEqual(input, File.ReadAllBytes(destination));
#if NET
            Assert.IsLessThan(4 << 20, allocated, "The file is read one chunk past the limit at most, then copied through.");
#endif
        }
        finally
        {
            ReleaseFifoWriter(source, writer);
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Creates a named pipe at <paramref name="path"/>, which only Unix has in the file system.</summary>
    private static void MakeFifo(string path)
    {
        using Process mkfifo = Process.Start(new ProcessStartInfo("mkfifo", "\"" + path + "\"") { UseShellExecute = false })!;
        mkfifo.WaitForExit();
        Assert.AreEqual(0, mkfifo.ExitCode);
    }

    /// <summary>Writes <paramref name="data"/> into the named pipe at <paramref name="path"/> once a reader opens it.</summary>
    private static Task WriteToFifo(string path, byte[] data) => Task.Run(() =>
    {
        using var pipe = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read, 1);
        pipe.Write(data, 0, data.Length);
    });

    /// <summary>
    /// Lets a writer still waiting on the pipe go before its folder is removed. The reader that
    /// releases it is opened in the background: opening one waits for good when the writer has
    /// just gone, as it does when the call under test failed and closed its end.
    /// </summary>
    private static void ReleaseFifoWriter(string path, Task? writer)
    {
        if (writer is null || writer.IsCompleted) return;
        _ = Task.Run(() =>
        {
            using var reader = new FileStream(path, FileMode.Open, FileAccess.Read);
            reader.CopyTo(Stream.Null);
        });
        ((IAsyncResult)writer).AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(10));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task StreamingReadsAFileThatCannotSeek(bool overTheLimit)
    {
        // A named pipe cannot seek, so it cannot be read on demand where it is.
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) Assert.Inconclusive("Named pipes in the file system are Unix only.");
        string directory = Path.Combine(Path.GetTempPath(), "pdfnetstack-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string source = Path.Combine(directory, "in.pdf");
        Task? writer = null;
        try
        {
            string destination = Path.Combine(directory, "out.pdf");
            MakeFifo(source);
            byte[] input = PaddedPdf(overTheLimit ? 1 << 20 : 64 << 10);
            writer = WriteToFifo(source, input);
            var options = new PdfOptimizerOptions { Streaming = true, MinSavingPercent = 0, Limits = new PdfLimits { MaxInputBytes = 256 << 10 } };
            (byte[] expected, PdfOptimizationResult fromMemory) = PdfOptimizer.Optimize(input, options);

            PdfOptimizationResult result = await PdfOptimizer.OptimizeFileAsync(source, destination, options);
            await writer;

            Assert.AreEqual(overTheLimit ? OptimizationDisposition.LimitExceeded : fromMemory.Disposition, result.Disposition, result.Reason);
            CollectionAssert.AreEqual(expected, File.ReadAllBytes(destination));
        }
        finally
        {
            ReleaseFifoWriter(source, writer);
            Directory.Delete(directory, true);
        }
    }

    /// <summary>An output whose writes and flushes never finish and ignore any token, as a stalled connection would.</summary>
    private sealed class StalledOutput : Stream
    {
        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => new TaskCompletionSource<bool>().Task;

#if NET
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => new(new TaskCompletionSource<bool>().Task);
#endif

        public override Task FlushAsync(CancellationToken cancellationToken) => new TaskCompletionSource<bool>().Task;

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public async Task OutputThatStallsWhileTheInputIsPassedOnEndsAtTheTimeLimit(bool streaming, bool seekable)
    {
        // Over the limit the input is passed on as it is read, after what a forward-only input had
        // already handed over before it was known to be too long.
        byte[] data = PaddedPdf(1 << 20);
        var options = new PdfOptimizerOptions { Streaming = streaming, Limits = new PdfLimits { MaxInputBytes = 64 << 10, Timeout = TimeSpan.FromMilliseconds(200) } };
        using Stream input = seekable ? new MemoryStream(data) : new StalledStream(data);

        PdfLimitExceededException e = await EndsAtTheTimeLimit(() => PdfOptimizer.OptimizeAsync(input, new StalledOutput(), options));

        Assert.AreEqual(PdfLimitKind.Timeout, e.Limit);
    }

    /// <summary>A memory stream that counts the bytes read from it, synchronously or not.</summary>
    private sealed class CountingStream(byte[] data) : MemoryStream(data)
    {
        public long Served { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = base.Read(buffer, offset, count);
            Served += n;
            return n;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.FromResult(Read(buffer, offset, count));

#if NET
        public override int Read(Span<byte> buffer)
        {
            int n = base.Read(buffer);
            Served += n;
            return n;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Read(buffer.Span));
#endif
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task StreamingInputReadInPlaceOverTheLimitIsPassedOnWithoutAScan(bool optionLimit)
    {
        byte[] data = PaddedPdf(1 << 20);
        var options = optionLimit
            ? new PdfOptimizerOptions { Streaming = true, MaxInputBytes = 64 << 10 }
            : new PdfOptimizerOptions { Streaming = true, Limits = new PdfLimits { MaxInputBytes = 64 << 10 } };
        using var input = new CountingStream(data);
        using var output = new MemoryStream();

        PdfOptimizationResult result = await PdfOptimizer.OptimizeAsync(input, output, options);

        Assert.AreEqual(optionLimit ? OptimizationDisposition.UnsupportedRetained : OptimizationDisposition.LimitExceeded, result.Disposition, result.Reason);
        CollectionAssert.AreEqual(data, output.ToArray());
        Assert.AreEqual(data.Length, input.Served, "The input is read once, as it is passed on.");
    }

    /// <summary>One page drawing a photograph, 320 by 240 pixels, as a JPEG at 72 dpi.</summary>
    private static byte[] PhotoPdf()
    {
        var b = new PdfBuilder();
        b.Set(1, "<</Type/Catalog/Pages 2 0 R>>");
        b.Set(2, "<</Type/Pages/Kids[3 0 R]/Count 1>>");
        b.SetStream(10, "/Type/XObject/Subtype/Image/Width 320/Height 240/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode", JpegCodecTests.Fixture("photo-q95.jpg"));
        b.SetStream(4, "", "q 320 0 0 240 0 0 cm /Im0 Do Q"u8.ToArray());
        b.Set(3, "<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Resources<</XObject<</Im0 10 0 R>>>>/Contents 4 0 R>>");
        return b.Build();
    }

    // Downsampling decodes the JPEG; a lossless run only moves its coefficients.
    private static PdfOptimizerOptions Downsampling(PdfLimits limits) => new() { MinSavingPercent = 0, MaxImageDpi = 20, Limits = limits };

    [TestMethod]
    public void LossyImageDecodesSpendTheImagePixelBudget()
    {
        byte[] input = PhotoPdf();

        (_, PdfOptimizationResult result) = PdfOptimizer.Optimize(input, Downsampling(new PdfLimits { MaxTotalImagePixels = 50_000 }));

        Assert.AreEqual(OptimizationDisposition.LimitExceeded, result.Disposition, result.Reason);
        Assert.AreEqual(PdfLimitKind.TotalImagePixels, result.Diagnostics.Single().Limit);
    }

    [TestMethod]
    public void LossyPassOverALimitOtherThanTimeIsNotRepaidWithTheLosslessRewrite()
    {
        byte[] input = PhotoPdf();
        var limits = new PdfLimits { MaxTotalImagePixels = 50_000, Timeout = TimeSpan.FromSeconds(60) };

        (_, PdfOptimizationResult lossless) = PdfOptimizer.Optimize(input, new PdfOptimizerOptions { MinSavingPercent = 0, Limits = limits });
        (_, PdfOptimizationResult result) = PdfOptimizer.Optimize(input, Downsampling(limits));

        Assert.AreEqual(OptimizationDisposition.Optimized, lossless.Disposition, lossless.Reason);
        Assert.AreEqual(OptimizationDisposition.LimitExceeded, result.Disposition, result.Reason);
    }

    [TestMethod]
    public void ARunThatEndedAtAnotherLimitIsNotATimeoutWhenTheTimerFiresAfter()
    {
        // A lossy pass ends at the pixel limit, and the timer fires before the run is looked at:
        // the lossless rewrite must not stand in for it, as it would after a timeout.
        var limits = new PdfLimits { Timeout = TimeSpan.FromMilliseconds(50) };
        Deadline deadline = Deadline.Start(limits);
        using var pixels = new PdfOptimizer.RunGuard(limits, 0, deadline, CancellationToken.None);
        using var time = new PdfOptimizer.RunGuard(limits, 0, deadline, CancellationToken.None);

        (OptimizationDisposition endedAtPixels, _) = pixels.Failure(new PdfLimitExceededException(PdfLimitKind.TotalImagePixels, "Too many pixels."))!.Value;

        // The deadline passes after the pixel limit ended that run. ThrowIfStopped cancels by the
        // clock, as the timer does: waiting for the timer itself depends on the thread pool, which
        // a busy test host can hold up for seconds.
        Assert.IsTrue(SpinWait.SpinUntil(() => deadline.Passed, TimeSpan.FromSeconds(10)));
        Assert.ThrowsExactly<OperationCanceledException>(pixels.ThrowIfStopped);
        Assert.ThrowsExactly<OperationCanceledException>(time.ThrowIfStopped);
        (OptimizationDisposition endedAtTime, _) = time.Failure(new OperationCanceledException(time.Token))!.Value;

        Assert.AreEqual(OptimizationDisposition.LimitExceeded, endedAtPixels);
        Assert.IsFalse(pixels.TimedOut, "The run ended at the pixel limit.");
        Assert.AreEqual(OptimizationDisposition.LimitExceeded, endedAtTime);
        Assert.IsTrue(time.TimedOut, "The run ended at the time limit.");
    }

    /// <summary>
    /// A page tree of <paramref name="branches"/> branches that all share one /Kids array listing
    /// a page <paramref name="kids"/> times: branches times kids pages, from a file linear in both.
    /// </summary>
    private static byte[] SharedKidsPdf(int branches, int kids)
    {
        const int first = 10;
        var b = new PdfBuilder();
        b.Set(1, "<</Type/Catalog/Pages 2 0 R>>");
        b.Set(2, "<</Type/Pages/Kids[" + string.Join(" ", Enumerable.Range(first, branches).Select(n => n + " 0 R")) + "]>>");
        b.Set(3, "<</Type/Page/MediaBox[0 0 612 792]>>");
        b.Set(4, "[" + string.Join(" ", Enumerable.Repeat("3 0 R", kids)) + "]");
        for (int i = 0; i < branches; i++) b.Set(first + i, "<</Type/Pages/Kids 4 0 R>>");
        return b.Build();
    }

    [TestMethod]
    public void PageTreeReadAgainThroughSharedKidsSpendsTheOperationBudget()
    {
        byte[] input = SharedKidsPdf(100, 1000);
        var options = new PdfOptimizerOptions { MinSavingPercent = 0 };

        (_, PdfOptimizationResult fits) = PdfOptimizer.Optimize(input, options);
        (_, PdfOptimizationResult over) = PdfOptimizer.Optimize(input, options with { Limits = new PdfLimits { MaxOperationsPerDocument = 50_000 } });

        Assert.AreEqual(100_000, fits.PageCount, "Within the budget each listing is a page, as PdfDocument reads them.");
        Assert.AreEqual(OptimizationDisposition.LimitExceeded, over.Disposition, over.Reason);
        Assert.AreEqual(PdfLimitKind.OperationsPerDocument, over.Diagnostics.Single().Limit);
    }

    [TestMethod]
    public async Task PageTreeReadAgainThroughSharedKidsEndsAtTheTimeLimit()
    {
        // Four billion listings: only the time limit ends the count.
        byte[] input = SharedKidsPdf(20_000, 200_000);
        var options = new PdfOptimizerOptions { Limits = new PdfLimits { MaxOperationsPerDocument = long.MaxValue, Timeout = TimeSpan.FromMilliseconds(500) } };

        Task<(byte[] Output, PdfOptimizationResult Result)> run = Task.Run(() => PdfOptimizer.Optimize(input, options));
        Assert.AreSame(run, await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(30))), "The count ends at the time limit.");
        PdfOptimizationResult result = (await run).Result;

        Assert.AreEqual(OptimizationDisposition.LimitExceeded, result.Disposition, result.Reason);
        Assert.AreEqual(PdfLimitKind.Timeout, result.Diagnostics.Single().Limit);
    }

    [TestMethod]
    public async Task InspectingAPageTreeReadAgainThroughSharedKidsEndsAtTheTimeLimit()
    {
        byte[] input = SharedKidsPdf(20_000, 200_000);
        var limits = new PdfLimits { MaxOperationsPerDocument = long.MaxValue, Timeout = TimeSpan.FromMilliseconds(500) };

        Task<PdfInspection> run = Task.Run(() => PdfInspector.Inspect(input, limits));
        Assert.AreSame(run, await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(30))), "The count ends at the time limit.");
        PdfLimitExceededException e = await Assert.ThrowsExactlyAsync<PdfLimitExceededException>(() => run);

        Assert.AreEqual(PdfLimitKind.Timeout, e.Limit);
    }

    /// <summary>
    /// A one page file whose catalog also holds <paramref name="size"/> zeros in one Flate stream,
    /// hex encoded on top. The rewrite drops the hex layer, so the proof cannot take the stream as
    /// carried over and decodes both sides.
    /// </summary>
    private static byte[] ZerosPdf(int size)
    {
        PdfBuilder b = PdfBuilder.Simple("x");
        string hex = Compat.ToHex(PdfBuilder.Deflate(new byte[size])) + ">";
        int zeros = b.AddStream("/Filter[/ASCIIHexDecode/FlateDecode]", System.Text.Encoding.ASCII.GetBytes(hex));
        b.Set(1, $"<</Type/Catalog/Pages 2 0 R/Zeros {zeros} 0 R>>");
        return b.Build();
    }

    [TestMethod]
    public void LosslessAndLossyPassesShareOneBudget()
    {
        // A pass decodes the 4 MiB stream three times: to recompress it, and on both sides of the
        // proof. One pass fits in 16 MiB; the lossless pass a time limit runs first does not fit
        // beside it.
        byte[] input = ZerosPdf(4 << 20);
        var options = new PdfOptimizerOptions { MinSavingPercent = 0, JpegQuality = 80, Limits = new PdfLimits { MaxTotalDecodedBytes = 16 << 20 } };

        (_, PdfOptimizationResult once) = PdfOptimizer.Optimize(input, options);
        (_, PdfOptimizationResult twice) = PdfOptimizer.Optimize(input, options with { Limits = options.Limits with { Timeout = TimeSpan.FromMinutes(5) } });

        Assert.AreEqual(OptimizationDisposition.Optimized, once.Disposition, once.Reason);
        Assert.AreEqual(OptimizationDisposition.LimitExceeded, twice.Disposition, twice.Reason);
        Assert.AreEqual(PdfLimitKind.TotalDecodedBytes, twice.Diagnostics.Single().Limit);
    }

    [TestMethod]
    public void RequantizationGateSpendsTheImagePixelBudget()
    {
        // The gate decodes the 320 by 240 photograph and its requantized version: 153,600 pixels.
        // A lossless run only moves coefficients and decodes no pixels.
        var limits = new PdfLimits { MaxTotalImagePixels = 100_000 };
        byte[] input = PhotoPdf();

        (_, PdfOptimizationResult lossless) = PdfOptimizer.Optimize(input, new PdfOptimizerOptions { MinSavingPercent = 0, Limits = limits });
        (_, PdfOptimizationResult result) = PdfOptimizer.Optimize(input, new PdfOptimizerOptions { MinSavingPercent = 0, JpegQuality = 60, MinImageSsim = 0.5, Limits = limits });

        Assert.AreEqual(OptimizationDisposition.Optimized, lossless.Disposition, lossless.Reason);
        Assert.AreEqual(OptimizationDisposition.LimitExceeded, result.Disposition, result.Reason);
        Assert.AreEqual(PdfLimitKind.TotalImagePixels, result.Diagnostics.Single().Limit);
    }

    [TestMethod]
    public void RequantizationCheckChargesBothDecodes()
    {
        // The proof runs the same check on the source and the output, with the source's budget.
        byte[] jpeg = JpegCodecTests.Fixture("photo-q95.jpg");
        var enough = new ResourceBudget(new PdfLimits { MaxTotalImagePixels = 2 * 320 * 240 }, 0, new PdfDiagnostics());
        var tooSmall = new ResourceBudget(new PdfLimits { MaxTotalImagePixels = (2 * 320 * 240) - 1 }, 0, new PdfDiagnostics());

        Assert.IsTrue(LossyImages.RequantizationPasses(jpeg, jpeg, null, 0.9, 64 << 20, enough));
        PdfLimitExceededException e = Assert.ThrowsExactly<PdfLimitExceededException>(() => LossyImages.RequantizationPasses(jpeg, jpeg, null, 0.9, 64 << 20, tooSmall));

        Assert.AreEqual(PdfLimitKind.TotalImagePixels, e.Limit);
    }

    [TestMethod]
    public void ResamplingSpendsTheImagePixelBudget()
    {
        // Downsampling decodes the 320 by 240 photograph (76,800 pixels) and its 89 by 67 JPEG
        // (5,963). The proof does not decode them again: the rewrite carries the check it made
        // (ImageProof), so 120,000 pixels are enough. What the proof's own decodes cost when it does
        // run is covered by ResamplingProofChargesBothDecodes.
        byte[] input = PhotoPdf();

        (_, PdfOptimizationResult enough) = PdfOptimizer.Optimize(input, Downsampling(new PdfLimits { MaxTotalImagePixels = 120_000 }));
        (_, PdfOptimizationResult result) = PdfOptimizer.Optimize(input, Downsampling(new PdfLimits { MaxTotalImagePixels = 80_000 }));

        Assert.AreEqual(OptimizationDisposition.Optimized, enough.Disposition, enough.Reason);
        Assert.AreEqual(OptimizationDisposition.LimitExceeded, result.Disposition, result.Reason);
        Assert.AreEqual(PdfLimitKind.TotalImagePixels, result.Diagnostics.Single().Limit);
    }

    /// <summary>The 320 by 240 photograph, and a JPEG of it reduced to 160 by 120.</summary>
    private static (byte[] Source, Raster Reduced, byte[] Output) ReducedPhoto()
    {
        byte[] source = JpegCodecTests.Fixture("photo-q95.jpg");
        Raster reduced = Resampler.Downsample(JpegDecoder.Decode(source, null, 64 << 20), 160, 120);
        return (source, reduced, SyntheticImages.Jpeg(reduced, 90));
    }

    private static ResourceBudget PixelBudget(long pixels) => new(new PdfLimits { MaxTotalImagePixels = pixels }, 0, new PdfDiagnostics());

    [TestMethod]
    public void ResamplingProofChargesBothDecodes()
    {
        (byte[] source, _, byte[] output) = ReducedPhoto();
        var a = new ImageGeometry(320, 240, 3, ImageCoding.Jpeg, null);
        var b = new ImageGeometry(160, 120, 3, ImageCoding.Jpeg, null);
        const long Both = (320 * 240) + (160 * 120);

        Assert.IsNull(LossyImages.Verify(source, a, null, output, b, null, null, 64 << 20, PixelBudget(Both)));
        PdfLimitExceededException e = Assert.ThrowsExactly<PdfLimitExceededException>(() => LossyImages.Verify(source, a, null, output, b, null, null, 64 << 20, PixelBudget(Both - 1)));

        Assert.AreEqual(PdfLimitKind.TotalImagePixels, e.Limit);
    }

    [TestMethod]
    public void JpegCandidateCheckChargesItsDecode()
    {
        (_, Raster reduced, byte[] output) = ReducedPhoto();

        Assert.IsTrue(LossyImages.Passes(reduced, output, 3, null, 64 << 20, PixelBudget(160 * 120)));
        PdfLimitExceededException e = Assert.ThrowsExactly<PdfLimitExceededException>(() => LossyImages.Passes(reduced, output, 3, null, 64 << 20, PixelBudget((160 * 120) - 1)));

        Assert.AreEqual(PdfLimitKind.TotalImagePixels, e.Limit);
    }

    /// <summary>A black RGB image of <paramref name="side"/> pixels square under PNG prediction, which deflates to almost nothing.</summary>
    private static byte[] PredictedImagePdf(int side)
    {
        byte[] samples = new byte[side * side * 3];
        byte[] rows = new byte[side * (side * 3 + 1)];
        for (int y = 0; y < side; y++)
        {
            Buffer.BlockCopy(samples, y * side * 3, rows, y * (side * 3 + 1) + 1, side * 3);
        }

        var b = new PdfBuilder();
        b.Set(1, "<</Type/Catalog/Pages 2 0 R>>");
        b.Set(2, "<</Type/Pages/Kids[3 0 R]/Count 1>>");
        b.SetStream(10, $"/Type/XObject/Subtype/Image/Width {side}/Height {side}/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/FlateDecode/DecodeParms<</Predictor 15/Colors 3/Columns {side}>>", StreamCodec.Deflate(rows, CompressionLevel.Optimal));
        b.SetStream(4, "", Encoding.ASCII.GetBytes($"q {side} 0 0 {side} 0 0 cm /Im0 Do Q"));
        b.Set(3, "<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Resources<</XObject<</Im0 10 0 R>>>>/Contents 4 0 R>>");
        return b.Build();
    }

    [TestMethod]
    public void PredictorUndoneWhileChoosingIsChargedToTheBudget()
    {
        // The decoded rows take 12,352 bytes and the samples recovered from them 12,288 more.
        var budget = new ResourceBudget(new PdfLimits { MaxTotalDecodedBytes = 20_000 }, 0, new PdfDiagnostics());
        PdfFile file = PdfFile.Open(PredictedImagePdf(64), 64 << 20, budget);
        ObjectGraph graph = ObjectGraph.Collect(file, false, false, CancellationToken.None);
        StreamRecompressor.Work work = StreamRecompressor.Prepare(file, graph, RecompressionScope.All, CompressionLevel.Optimal, false, true, false, false, null, null, 64 << 20, CancellationToken.None);
        int image = work.IndexOf(10);

        PdfLimitExceededException exceeded = Assert.ThrowsExactly<PdfLimitExceededException>(() => work.Execute(image, false, CancellationToken.None));

        Assert.AreEqual(PdfLimitKind.TotalDecodedBytes, exceeded.Limit);
    }

    /// <summary>The objects of a one page file, numbered as the writers take them.</summary>
    private static (List<PdfObject> Objects, PdfDictionary Trailer, Func<PdfReference, int> Map) WriterInput()
    {
        PdfFile file = PdfFile.Open(PdfBuilder.Simple("x").Build(), 64 << 20);
        ObjectGraph graph = ObjectGraph.Collect(file, false, false, CancellationToken.None);
        var index = new Dictionary<int, int>();
        for (int i = 0; i < graph.Order.Count; i++) index[graph.Order[i]] = i + 1;
        var trailer = new PdfDictionary();
        trailer.Set("Root", file.Trailer["Root"]!);
        return ([.. graph.Order.Select(file.GetObject)], trailer, r => index.TryGetValue(r.Number, out int n) ? n : -1);
    }

    [TestMethod]
    public void WritersStopWhenCancelled()
    {
        (List<PdfObject> objects, PdfDictionary trailer, Func<PdfReference, int> map) = WriterInput();
        var settings = new WriterSettings(false, 200, "1.7", CompressionLevel.Optimal);

        Assert.ThrowsExactly<OperationCanceledException>(() => PdfDocumentWriter.Write(objects, trailer, map, settings, Cancelled()));
        Assert.ThrowsExactly<OperationCanceledException>(() => LinearizedWriter.Write(objects, trailer, map, settings, "1.7", Cancelled()));
        Assert.ThrowsExactly<OperationCanceledException>(() => LinearizedWriter.Write(objects, trailer, map, settings with { UseObjectStreams = true }, "1.7", Cancelled()));
        Assert.IsGreaterThan(0, PdfDocumentWriter.Write(objects, trailer, map, settings).Length);
    }

    private static PdfDocument TwoImages(string dictionary, byte[] first, byte[] second, PdfLimits limits)
    {
        var b = new PdfBuilder();
        b.Set(1, "<</Type/Catalog/Pages 2 0 R>>");
        b.Set(2, "<</Type/Pages/Kids[3 0 R]/Count 1>>");
        b.Set(3, "<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Resources<</XObject<</A 5 0 R/B 6 0 R>>>>/Contents 4 0 R>>");
        b.SetStream(4, "", "q 100 0 0 100 0 0 cm /A Do Q q 100 0 0 100 0 0 cm /B Do Q"u8.ToArray());
        b.SetStream(5, dictionary, first);
        b.SetStream(6, dictionary, second);
        return PdfDocument.Open(b.Build(), new PdfLoadOptions { Limits = limits });
    }

    [TestMethod]
    public void DecodedImagesSpendTheDecodedByteBudget()
    {
        // 3 MiB of samples each, decoded into the array that becomes the pixels. The array is not
        // given back to the budget when it is handed on, so the second image does not fit in 4 MiB.
        byte[] samples = new byte[1024 * 1024 * 3];
        using PdfDocument doc = TwoImages("/Type/XObject/Subtype/Image/Width 1024/Height 1024/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/FlateDecode",
            PdfBuilder.Deflate(samples), PdfBuilder.Deflate(samples), PdfLimits.Default with { MaxTotalDecodedBytes = 4 << 20 });
        IReadOnlyList<PdfPageImage> images = doc.Pages[0].GetImages();

        Assert.IsNotNull(images[0].Decode());
        PdfLimitExceededException e = Assert.ThrowsExactly<PdfLimitExceededException>(() => images[1].Decode());

        Assert.AreEqual(PdfLimitKind.TotalDecodedBytes, e.Limit);
    }

    private static void AssertSecondImageOverTheBudget(PdfDocument doc)
    {
        IReadOnlyList<PdfPageImage> images = doc.Pages[0].GetImages();

        Assert.IsNotNull(images[0].Decode());
        PdfLimitExceededException e = Assert.ThrowsExactly<PdfLimitExceededException>(() => images[1].Decode());

        Assert.AreEqual(PdfLimitKind.TotalImagePixels, e.Limit);
    }

    [TestMethod]
    public void JpegPixelsAreChargedAtTheirOwnSize()
    {
        // The dictionary says 1 by 1; the JPEG holds 100 by 100.
        using JpegImage encoded = JpegEncoder.Encode(SyntheticImages.Photo(100, 100, 3), 80, false);
        byte[] jpeg = JpegWriter.TryWriteSmallest(encoded, 0, false)!;
        using PdfDocument doc = TwoImages("/Type/XObject/Subtype/Image/Width 1/Height 1/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode",
            jpeg, jpeg, PdfLimits.Default with { MaxTotalImagePixels = 15_000 });

        AssertSecondImageOverTheBudget(doc);
    }

    [TestMethod]
    public void Jpeg2000PixelsAreChargedAtTheirOwnSize()
    {
        // 61 by 45 pixels under a dictionary that says 1 by 1.
        byte[] jpx = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Jpx", "gray-53.jp2"));
        using PdfDocument doc = TwoImages("/Type/XObject/Subtype/Image/Width 1/Height 1/ColorSpace/DeviceGray/BitsPerComponent 8/Filter/JPXDecode",
            jpx, jpx, PdfLimits.Default with { MaxTotalImagePixels = 4_000 });

        AssertSecondImageOverTheBudget(doc);
    }

    [TestMethod]
    public void CcittPixelsAreChargedAtTheirOwnSize()
    {
        // 301 by 97 pixels by the parameters, under a dictionary that says 1 by 1.
        byte[] g4 = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Ccitt", "g4.bin"));
        using PdfDocument doc = TwoImages("/Type/XObject/Subtype/Image/Width 1/Height 1/ColorSpace/DeviceGray/BitsPerComponent 1/Filter/CCITTFaxDecode/DecodeParms<</K -1/Columns 301/Rows 97>>",
            g4, g4, PdfLimits.Default with { MaxTotalImagePixels = 40_000 });

        AssertSecondImageOverTheBudget(doc);
    }

    [TestMethod]
    public void SampleConversionStopsWhenCancelled()
    {
        double[] decode = [0, 1];

        // Short data read as stored goes row by row, a bilevel image through a lookup table.
        Assert.ThrowsExactly<OperationCanceledException>(() => ImageSamples.Convert(new byte[10], 100, 100, 8, 100, ColorSpace.Gray, decode, false, Cancelled()));
        Assert.ThrowsExactly<OperationCanceledException>(() => ImageSamples.Convert(new byte[10], 100, 100, 1, 13, ColorSpace.Gray, decode, false, Cancelled()));
        Assert.AreEqual(100, ImageSamples.Convert(new byte[10], 100, 100, 1, 13, ColorSpace.Gray, decode, false, CancellationToken.None).Width);
    }

    [TestMethod]
    public void TimeoutBeyondWhatATimerTakesStillRuns()
    {
        // A timer takes at most int.MaxValue milliseconds, about 24.8 days, on .NET Framework.
        var limits = new PdfLimits { Timeout = TimeSpan.FromDays(60) };
        byte[] input = PdfBuilder.Simple("x").Build();

        (_, PdfOptimizationResult result) = PdfOptimizer.Optimize(input, new PdfOptimizerOptions { Limits = limits });
        using PdfDocument doc = PdfDocument.Open(input, new PdfLoadOptions { Limits = limits });
        PdfInspection inspection = PdfInspector.Inspect(input, limits);

        Assert.AreNotEqual(OptimizationDisposition.LimitExceeded, result.Disposition, result.Reason);
        Assert.AreEqual(1, doc.Pages.Count);
        Assert.AreEqual(1, inspection.PageCount);
    }

    [TestMethod]
    public void TimeLimitFurtherOffThanATimerCountsStillEndsAtItsDeadline()
    {
        // Timers of 50 ms stand in for the 24.8 days one timer counts at most: a deadline of
        // 500 ms is past what one of them reaches, and must still cancel the token, not before.
        var clock = Stopwatch.StartNew();
        Deadline deadline = Deadline.Start(new PdfLimits { Timeout = TimeSpan.FromMilliseconds(500) });
        using var time = new PdfOptimizer.TimeLimit(deadline, TimeSpan.FromMilliseconds(50), CancellationToken.None);

        Assert.IsTrue(time.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(30)), "The deadline cancels the token.");
        Assert.IsGreaterThanOrEqualTo(450, clock.ElapsedMilliseconds, "Not before the deadline.");
        Assert.IsTrue(time.TimedOut);
    }

    /// <summary>A planned stream of the work for a small image, and the work's memory gate.</summary>
    private static (StreamRecompressor.Work Work, int Stream) GatedWork()
    {
        PdfFile file = PdfFile.Open(PredictedImagePdf(64), 64 << 10);
        ObjectGraph graph = ObjectGraph.Collect(file, false, false, CancellationToken.None);
        StreamRecompressor.Work work = StreamRecompressor.Prepare(file, graph, RecompressionScope.All, CompressionLevel.Optimal, false, true, false, false, null, null, 64 << 10, CancellationToken.None);
        return (work, work.IndexOf(10));
    }

    [TestMethod]
    public void ContentKeysWaitForTheMemoryGate()
    {
        (StreamRecompressor.Work work, int image) = GatedWork();
        StreamRecompressor.MemoryGate.Share held = work.Gate.Enter(long.MaxValue, CancellationToken.None);
        try
        {
            Assert.ThrowsExactly<OperationCanceledException>(() => work.ContentKey(image, Cancelled()));

            Task<byte[]?> key = Task.Run(() => work.ContentKey(image, CancellationToken.None));
            Assert.IsFalse(key.Wait(300), "The decode waits while the gate's memory is spent.");
            work.Gate.Exit(held);
            held = default;
            Assert.IsTrue(key.Wait(10_000));
            Assert.IsNotNull(key.Result);
        }
        finally
        {
            work.Gate.Exit(held);
        }
    }

    /// <summary>The work for a file holding <paramref name="size"/> zeros in a Flate stream that says /DL 1, and that stream.</summary>
    private static (StreamRecompressor.Work Work, int Stream) UnderstatedWork(int size, long decodeLimit)
    {
        PdfBuilder b = PdfBuilder.Simple("x");
        int zeros = b.AddStream("/Filter/FlateDecode/DL 1", PdfBuilder.Deflate(new byte[size]));
        b.Set(1, $"<</Type/Catalog/Pages 2 0 R/Zeros {zeros} 0 R>>");
        PdfFile file = PdfFile.Open(b.Build(), decodeLimit);
        ObjectGraph graph = ObjectGraph.Collect(file, false, false, CancellationToken.None);
        StreamRecompressor.Work work = StreamRecompressor.Prepare(file, graph, RecompressionScope.All, CompressionLevel.Fastest, false, true, false, false, null, null, decodeLimit, CancellationToken.None);
        return (work, work.IndexOf(zeros));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void StreamThatUnderstatesItsLengthWaitsForTheMemoryItDecodesTo(bool contentKey)
    {
        // The gate has 1 MiB left; the stream claims one byte and decodes to 4 MiB.
        const long decodeLimit = 64 << 20;
        (StreamRecompressor.Work work, int stream) = UnderstatedWork(4 << 20, decodeLimit);
        StreamRecompressor.MemoryGate.Share held = work.Gate.Enter((2 * decodeLimit) - (1 << 20), CancellationToken.None);
        try
        {
            Task done = Task.Run(() =>
            {
                if (contentKey) work.ContentKey(stream, CancellationToken.None);
                else work.Execute(stream, false, CancellationToken.None);
            });
            Assert.IsFalse(done.Wait(300), "The stream waits until what it decodes to fits.");
            work.Gate.Exit(held);
            held = default;
            Assert.IsTrue(done.Wait(10_000));
        }
        finally
        {
            work.Gate.Exit(held);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void UnfilteredStreamWaitsForTheBytesItHolds(bool contentKey)
    {
        // The gate has 1 MiB left; the stream claims one byte and holds 4 MiB as they are, which
        // nothing decodes and so nothing measures before they are read.
        const long decodeLimit = 64 << 20;
        PdfBuilder b = PdfBuilder.Simple("x");
        int raw = b.AddStream("/DL 1", new byte[4 << 20]);
        b.Set(1, $"<</Type/Catalog/Pages 2 0 R/Raw {raw} 0 R>>");
        PdfFile file = PdfFile.Open(b.Build(), decodeLimit);
        StreamRecompressor.Work work = StreamRecompressor.Prepare(file, ObjectGraph.Collect(file, false, false, CancellationToken.None), RecompressionScope.All,
            CompressionLevel.Fastest, false, true, false, false, null, null, decodeLimit, CancellationToken.None);
        int stream = work.IndexOf(raw);
        StreamRecompressor.MemoryGate.Share held = work.Gate.Enter((2 * decodeLimit) - (1 << 20), CancellationToken.None);
        try
        {
            Task done = Task.Run(() =>
            {
                if (contentKey) work.ContentKey(stream, CancellationToken.None);
                else work.Execute(stream, false, CancellationToken.None);
            });
            Assert.IsFalse(done.Wait(300), "The stream waits until its bytes fit.");
            work.Gate.Exit(held);
            held = default;
            Assert.IsTrue(done.Wait(10_000));
        }
        finally
        {
            work.Gate.Exit(held);
        }
    }

    [TestMethod]
    public void JpegWaitsForTheCoefficientsItsFrameHolds()
    {
        // The gate has 2 MiB left; the dictionary says 1 by 1 and the JPEG's frame 1024 by 1024,
        // whose coefficients take 2 MiB on their own.
        const long decodeLimit = 64 << 20;
        byte[] jpeg = SyntheticImages.Jpeg(SyntheticImages.Photo(1024, 1024, 1), 50);
        PdfBuilder b = PdfBuilder.Simple("x");
        int image = b.AddStream("/Type/XObject/Subtype/Image/Width 1/Height 1/ColorSpace/DeviceGray/BitsPerComponent 8/Filter/DCTDecode", jpeg);
        b.Set(1, $"<</Type/Catalog/Pages 2 0 R/Image {image} 0 R>>");
        PdfFile file = PdfFile.Open(b.Build(), decodeLimit);
        StreamRecompressor.Work work = StreamRecompressor.Prepare(file, ObjectGraph.Collect(file, false, false, CancellationToken.None), RecompressionScope.All,
            CompressionLevel.Fastest, false, true, false, false, new JpegSettings(null), null, decodeLimit, CancellationToken.None);
        int stream = work.IndexOf(image);
        StreamRecompressor.MemoryGate.Share held = work.Gate.Enter((2 * decodeLimit) - (2 << 20), CancellationToken.None);
        try
        {
            Task<StreamRecompressor.Result?> done = Task.Run(() => work.Execute(stream, false, CancellationToken.None));
            Assert.IsFalse(done.Wait(300), "The JPEG waits until its coefficients fit.");
            work.Gate.Exit(held);
            held = default;
            Assert.IsTrue(done.Wait(10_000));
            Assert.IsTrue(done.Result is null or { Jpeg: true });
        }
        finally
        {
            work.Gate.Exit(held);
        }
    }

#if NET
    [TestMethod]
    public void LossyPassDecodesNoMorePixelsThanItCharged()
    {
        // The dictionary says 1 by 1, the pixels the pass charges; the JPEG 2000 image holds 61 by
        // 45 and must not be decoded past its header. (A JPEG's coefficients come from a shared
        // pool, which allocations do not show.)
        byte[] data = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Jpx", "gray-53.jp2"));
        var plan = new ImagePlan(1, 1, 1, ImageCoding.Jpx, null, null, MayConvert: true);
        var settings = new ImageSettings(null, ConvertToJpeg: true, Quality: 80, MinSsim: null, Progressive: false);

        long before = GC.GetAllocatedBytesForCurrentThread();
        List<LossyCandidate> candidates = LossyImages.Candidates(data, plan, settings, new Flate(CompressionLevel.Fastest, false), false, 64 << 20, int.MaxValue, null, out _);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.IsEmpty(candidates);
        Assert.IsLessThan(data.Length + (8 << 10), allocated, $"Decoding allocated {allocated} bytes.");
    }
#endif

    [TestMethod]
    public void WithoutRecompressionAJpegKeepsItsBytes()
    {
        byte[] jpeg = JpegCodecTests.Fixture("photo-q95.jpg");
        byte[] input = PhotoPdf();

        (byte[] kept, _) = PdfOptimizer.Optimize(input, new PdfOptimizerOptions { MinSavingPercent = 0, RecompressStreams = false });
        (byte[] recompressed, _) = PdfOptimizer.Optimize(input, new PdfOptimizerOptions { MinSavingPercent = 0 });

        Assert.AreNotEqual(-1, kept.AsSpan().IndexOf(jpeg), "The image is written as it was, a baseline JPEG.");
        Assert.AreEqual(-1, recompressed.AsSpan().IndexOf(jpeg), "With recompression the same image is coded afresh.");
    }
}
