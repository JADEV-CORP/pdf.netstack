using System.IO.Compression;

namespace PdfSharp.Pdf.Filters;

/// <summary>A way of storing data in a PDF file.</summary>
public abstract class Filter
{
    public abstract byte[] Encode(byte[] data);

    /// <summary>The data as it was before <see cref="Encode(byte[])"/>. The predictor of a stream is not undone: <see cref="PdfDictionary.PdfStream.UnfilteredValue"/> does that.</summary>
    public abstract byte[] Decode(byte[] data);

    /// <summary>The decoded data as text, one character a byte.</summary>
    public string DecodeToString(byte[] data) => Compat.Latin1.GetString(Decode(data));

    public byte[] Encode(string rawString) => Encode(Compat.Latin1.GetBytes(rawString));
}

/// <summary>Deflate compression with a zlib header, the usual one in PDF files.</summary>
public class FlateDecode : Filter
{
    public override byte[] Encode(byte[] data) => Encode(data, PdfFlateEncodeMode.Default);

    public byte[] Encode(byte[] data, PdfFlateEncodeMode mode)
    {
        Compat.ThrowIfNull(data, nameof(data));
        using var output = new MemoryStream();
        output.WriteByte(0x78);
        output.WriteByte(0x9C);
        using (var deflate = new DeflateStream(output, mode == PdfFlateEncodeMode.BestSpeed ? CompressionLevel.Fastest : CompressionLevel.Optimal, leaveOpen: true))
        {
            deflate.Write(data, 0, data.Length);
        }

        uint a = 1, b = 0;
        foreach (byte value in data) b = (b + (a = (a + value) % 65521)) % 65521;
        foreach (uint part in new[] { b >> 8, b & 255, a >> 8, a & 255 }) output.WriteByte((byte)part);
        return output.ToArray();
    }

    public override byte[] Decode(byte[] data)
    {
        Compat.ThrowIfNull(data, nameof(data));
        if (data.Length < 2) return [];
        using var input = new DeflateStream(new MemoryStream(data, 2, data.Length - 2), CompressionMode.Decompress);
        using var output = new MemoryStream();
        input.CopyTo(output);
        return output.ToArray();
    }
}
