// Both libraries call their types PdfDocument, PdfPage and so on. In this project a plain name is
// always the PDFsharp one, and the engine's types are written Core.PdfDocument, CoreDrawing.PdfPath...
global using Compat = PdfNetStack.Compat;
global using Core = PdfNetStack;
global using CoreDrawing = PdfNetStack.Drawing;
global using CoreFonts = PdfNetStack.Fonts;
global using CoreObjects = PdfNetStack.Objects;
