using PdfSharpScenarios;

string fixtures = args.Length > 0 ? args[0] : throw new ArgumentException("Give the path of tests/PdfNetStack.Tests/Fixtures.");
string target = Path.Combine(fixtures, "PdfSharp", "reference.txt");
File.WriteAllText(target, string.Concat(Scenarios.Run(Path.Combine(fixtures, "Fonts"), fixtures, PageFacts.Read).Select(line => line + "\n")));
Console.WriteLine(target);
