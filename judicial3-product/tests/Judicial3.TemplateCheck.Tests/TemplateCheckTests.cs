using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Judicial3.TemplateCheck;
using Xunit;

namespace Judicial3.TemplateCheck.Tests;

public sealed class TemplateCheckTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-TemplateTests-" + Guid.NewGuid().ToString("N"));
    public TemplateCheckTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);

    private string MakeDocx(string name, Action<MainDocumentPart> configure, bool macroEnabled = false)
    {
        string path = Path.Combine(directory, name);
        using var document = WordprocessingDocument.Create(path, macroEnabled ? WordprocessingDocumentType.MacroEnabledDocument : WordprocessingDocumentType.Document);
        var main = document.AddMainDocumentPart();
        main.Document = new Document(new Body(new Paragraph(new Run(new Text("範本內容")))));
        configure(main);
        main.Document.Save();
        return path;
    }

    private static void AddTag(MainDocumentPart main, string tag)
    {
        var sdt = new SdtBlock(new SdtProperties(new Tag { Val = tag }), new SdtContentBlock(new Paragraph(new Run(new Text("值")))));
        main.Document!.Body!.Append(sdt);
    }

    [Fact]
    public void ValidTemplateWithRequiredTagPasses()
    {
        string path = MakeDocx("ok.docx", m => AddTag(m, "case_reason"));
        var result = TemplateChecker.Check(path, ["case_reason"]);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("case_reason", result.Tags);
        Assert.NotEqual("", result.Sha256);
    }

    [Fact]
    public void MissingTagFails()
    {
        string path = MakeDocx("missing.docx", _ => { });
        var result = TemplateChecker.Check(path, ["case_reason"]);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains(result.Errors, e => e.Contains("missing required tag: case_reason"));
    }

    [Fact]
    public void DuplicateTagFails()
    {
        string path = MakeDocx("dup.docx", m => { AddTag(m, "case_reason"); AddTag(m, "case_reason"); });
        var result = TemplateChecker.Check(path, ["case_reason"]);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains(result.Errors, e => e.Contains("duplicate required tag"));
    }

    [Fact]
    public void MacroEnabledDocumentFails()
    {
        string path = MakeDocx("macro.docx", m => AddTag(m, "case_reason"), macroEnabled: true);
        var result = TemplateChecker.Check(path, ["case_reason"]);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains(result.Errors, e => e.Contains("macro-enabled part"));
    }

    [Fact]
    public void NotADocxFails()
    {
        string path = Path.Combine(directory, "bad.docx");
        File.WriteAllText(path, "not a zip");
        Assert.Equal(1, TemplateChecker.Check(path, ["case_reason"]).ExitCode);
    }

    [Fact]
    public void MissingFileFails()
    {
        Assert.Equal(1, TemplateChecker.Check(Path.Combine(directory, "nope.docx"), ["case_reason"]).ExitCode);
    }
}
