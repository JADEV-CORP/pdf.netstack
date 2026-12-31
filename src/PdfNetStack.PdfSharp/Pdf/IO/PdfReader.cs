namespace PdfSharp.Pdf.IO;

/// <summary>What a document is opened for.</summary>
public enum PdfDocumentOpenMode
{
    /// <summary>To change and save it. Needs the owner password when it has one.</summary>
    Modify = 0,

    /// <summary>To copy its pages into another document.</summary>
    Import = 1,

    ReadOnly = 2,

    InformationOnly = 3,
}

/// <summary>A password that is missing or does not open the document.</summary>
public class PdfReaderException : Exception
{
    public PdfReaderException()
    {
    }

    public PdfReaderException(string message)
        : base(message)
    {
    }

    public PdfReaderException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Asked for a password when a document needs one.</summary>
public delegate void PdfPasswordProvider(PdfPasswordProviderArgs args);

/// <summary>Carries the password back.</summary>
public class PdfPasswordProviderArgs
{
    public string? Password { get; set; }

    /// <summary>True to give up; <see cref="PdfReader.Open(string, PdfDocumentOpenMode, PdfPasswordProvider)"/> then returns null.</summary>
    public bool Abort { get; set; }
}

/// <summary>Kept for code that sets it: files are always written compactly.</summary>
public enum PdfWriterLayout
{
    Compact = 0,
    Standard = 1,
    Indented = 2,
    Verbose = 3,
}

/// <summary>Opens PDF files.</summary>
public static class PdfReader
{
    public static PdfDocument Open(string path) => Open(path, null, PdfDocumentOpenMode.Modify);

    public static PdfDocument Open(string path, PdfDocumentOpenMode openMode) => Open(path, null, openMode);

    public static PdfDocument Open(string path, string? password) => Open(path, password, PdfDocumentOpenMode.Modify);

    public static PdfDocument Open(string path, string? password, PdfDocumentOpenMode openMode)
    {
        using FileStream file = File.OpenRead(path);
        PdfDocument document = Open(file, password, openMode);
        document.FullPath = Path.GetFullPath(path);
        return document;
    }

    public static PdfDocument? Open(string path, PdfDocumentOpenMode openMode, PdfPasswordProvider passwordProvider)
    {
        using FileStream file = File.OpenRead(path);
        return Open(file, openMode, passwordProvider);
    }

    public static PdfDocument Open(Stream stream) => Open(stream, null, PdfDocumentOpenMode.Modify);

    public static PdfDocument Open(Stream stream, PdfDocumentOpenMode openMode) => Open(stream, null, openMode);

    /// <summary>
    /// Reads a document. The whole stream is read, from its start when it can seek, and left open.
    /// A document opened to be changed is no longer protected: set its passwords again before saving.
    /// </summary>
    public static PdfDocument Open(Stream stream, string? password, PdfDocumentOpenMode openMode)
    {
        Compat.ThrowIfNull(stream, nameof(stream));
        if (stream.CanSeek) stream.Position = 0;
        long size = stream.CanSeek ? stream.Length : 0;
        Core.PdfDocument core = OpenCore(stream, password);
        if (openMode == PdfDocumentOpenMode.Modify && !core.Security.HasOwnerAccess)
        {
            core.Dispose();
            throw new PdfReaderException("To modify the document the owner password is required.");
        }

        var document = new PdfDocument(core) { OpenMode = openMode, FileSize = size };
        if (openMode == PdfDocumentOpenMode.Modify) document.SecuritySettings.ForgetPasswords();
        return document;
    }

    public static PdfDocument? Open(Stream stream, PdfDocumentOpenMode openMode, PdfPasswordProvider passwordProvider)
    {
        Compat.ThrowIfNull(stream, nameof(stream));
        Compat.ThrowIfNull(passwordProvider, nameof(passwordProvider));
        using var copy = new MemoryStream();
        if (stream.CanSeek) stream.Position = 0;
        stream.CopyTo(copy);
        string? password = null;
        while (true)
        {
            try
            {
                return Open(copy, password, openMode);
            }
            catch (PdfReaderException e) when (e.InnerException is Core.PdfPasswordException)
            {
                var args = new PdfPasswordProviderArgs();
                passwordProvider(args);
                if (args.Abort) return null;
                password = args.Password ?? "";
            }
        }
    }

    /// <summary>The version of a PDF file times ten, such as 17; 0 when it is not one.</summary>
    public static int TestPdfFile(string path)
    {
        if (!File.Exists(path)) return 0;
        using FileStream file = File.OpenRead(path);
        return TestPdfFile(file);
    }

    public static int TestPdfFile(Stream stream)
    {
        Compat.ThrowIfNull(stream, nameof(stream));
        long start = stream.CanSeek ? stream.Position : 0;
        byte[] head = new byte[1024];
        int length = 0, read;
        while (length < head.Length && (read = stream.Read(head, length, head.Length - length)) > 0) length += read;
        if (stream.CanSeek) stream.Position = start;
        return TestPdfFile(length == head.Length ? head : [.. head.Take(length)]);
    }

    public static int TestPdfFile(byte[] data)
    {
        Compat.ThrowIfNull(data, nameof(data));
        string head = Compat.Latin1.GetString(data, 0, Math.Min(data.Length, 1024));
        int at = head.IndexOf("%PDF-", StringComparison.Ordinal);
        return at >= 0 && at + 8 <= head.Length && char.IsDigit(head[at + 5]) && char.IsDigit(head[at + 7]) ? (head[at + 5] - '0') * 10 + head[at + 7] - '0' : 0;
    }

    internal static Core.PdfDocument OpenCore(Stream stream, string? password)
    {
        try
        {
            return Core.PdfDocument.Open(stream, password);
        }
        catch (Core.PdfPasswordException e)
        {
            throw new PdfReaderException(password is null ? "A password is required to open the PDF document." : "The specified password is invalid.", e);
        }
        catch (Core.PdfException e)
        {
            throw new InvalidOperationException("The file is not a valid PDF document. " + e.Message, e);
        }
    }
}
