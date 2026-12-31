namespace PdfSharp.Drawing;

/// <summary>
/// The name PDFsharp 1.x and PdfSharpCore give to <see cref="XFontStyleEx"/>. It converts both ways,
/// so <c>new XFont("Arial", 10, XFontStyle.Bold)</c> compiles as it did there.
/// </summary>
public readonly struct XFontStyle : IEquatable<XFontStyle>
{
    private readonly XFontStyleEx _style;

    private XFontStyle(XFontStyleEx style) => _style = style;

    public static XFontStyle Regular => XFontStyleEx.Regular;

    public static XFontStyle Bold => XFontStyleEx.Bold;

    public static XFontStyle Italic => XFontStyleEx.Italic;

    public static XFontStyle BoldItalic => XFontStyleEx.BoldItalic;

    public static XFontStyle Underline => XFontStyleEx.Underline;

    public static XFontStyle Strikeout => XFontStyleEx.Strikeout;

    public static implicit operator XFontStyleEx(XFontStyle style) => style._style;

    public static implicit operator XFontStyle(XFontStyleEx style) => new(style);

    public static XFontStyle operator |(XFontStyle left, XFontStyle right) => left._style | right._style;

    public static XFontStyle operator &(XFontStyle left, XFontStyle right) => left._style & right._style;

    public static bool operator ==(XFontStyle left, XFontStyle right) => left._style == right._style;

    public static bool operator !=(XFontStyle left, XFontStyle right) => left._style != right._style;

    public bool Equals(XFontStyle other) => _style == other._style;

    public override bool Equals(object? obj) => obj is XFontStyle s && Equals(s);

    public override int GetHashCode() => (int)_style;

    public override string ToString() => _style.ToString();
}
