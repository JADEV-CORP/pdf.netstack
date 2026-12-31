using System.Globalization;

namespace PdfSharp;

/// <summary>Parsing and formatting shared by the value types: always the invariant culture.</summary>
internal static class Numbers
{
    private static readonly char[] Separators = [' ', ',', ';', '\t', '\r', '\n'];

    public static string Format(IFormatProvider? provider, params double[] values)
    {
        IFormatProvider culture = provider ?? CultureInfo.InvariantCulture;
        string separator = NumberFormatInfo.GetInstance(culture).NumberDecimalSeparator == "," ? ";" : ",";
        return string.Join(separator, values.Select(v => v.ToString("R", culture)));
    }

    public static double[] Parse(string text, int count)
    {
        double[] values = ParseAll(text);
        return values.Length == count ? values : throw new FormatException($"Expected {count} numbers in '{text}'.");
    }

    public static double[] ParseAll(string text)
    {
        Compat.ThrowIfNull(text, nameof(text));
        return [.. text.Split(Separators, StringSplitOptions.RemoveEmptyEntries).Select(t => double.Parse(t, CultureInfo.InvariantCulture))];
    }
}
