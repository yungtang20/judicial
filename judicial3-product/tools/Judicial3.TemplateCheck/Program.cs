using Judicial3.TemplateCheck;
using System.IO;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: Judicial3.TemplateCheck <template.docx> <document-type>");
    Console.Error.WriteLine("  document-type: reception-brief | indictment-brief | transfer-sheet");
    return 2;
}

var result = TemplateChecker.Check(Path.GetFullPath(args[0]), args[1]);
foreach (var error in result.Errors) Console.Error.WriteLine("ERROR: " + error);
if (result.ExitCode == 0)
{
    Console.WriteLine($"PASS: {Path.GetFullPath(args[0])}");
    Console.WriteLine($"sha256={result.Sha256}");
    Console.WriteLine($"tags={string.Join(",", result.Tags)}");
}
else
{
    Console.Error.WriteLine($"FAIL: {Path.GetFullPath(args[0])} sha256={result.Sha256}");
}
return result.ExitCode;
