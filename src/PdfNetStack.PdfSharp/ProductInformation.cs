using System.Reflection;
using PdfSharp.Drawing;
using PdfSharp.Fonts;

namespace PdfSharp
{
    /// <summary>Name and version of this library.</summary>
    public static class PdfSharpProductVersionInformation
    {
        /// <summary>The version, such as "1.5.0".</summary>
        public static string Version { get; } =
            typeof(PdfSharpProductVersionInformation).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";

        public const string Title = "PdfNetStack.PdfSharp";

        public const string Url = "https://jadev-corp.com/pdfnetstack";

        public static string Producer => $"{Title} {Version}";

        public static string Creator => Producer;
    }

    /// <summary>What can be done here. The answers are those of PDFsharp's Core build, which this library replaces.</summary>
    public static class Capabilities
    {
        /// <summary>The PDFsharp build this library stands for: not the GDI+ nor the WPF one.</summary>
        public static class Build
        {
            public static string BuildName => "CORE";

            public static bool IsCoreBuild => true;

            public static bool IsGdiBuild => false;

            public static bool IsWpfBuild => false;
        }

        /// <summary>Whether a feature works.</summary>
        public static class IsAvailable
        {
            /// <summary>False: <see cref="XGraphicsPath.AddString(string, XFontFamily, XFontStyleEx, double, XRect, XStringFormat)"/> is not supported.</summary>
            public static bool GlyphsToPathFrom(XFontFamily family) => false;
        }
    }
}

namespace PdfSharp.Diagnostics
{
    /// <summary>Returns the library to how it starts.</summary>
    public static class PdfSharpCore
    {
        public static void ResetAll() => GlobalFontSettings.ResetFontManagement();

        public static void ResetFontManagement() => GlobalFontSettings.ResetFontManagement();
    }
}
