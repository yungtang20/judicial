using Judicial3.Ai;
using Xunit;

namespace Judicial3.Ai.Tests;

/// <summary>
/// 票 02：產品正式分析 prompt 來自單一事實來源
/// （src/Judicial3.Ai/Rules/analysis-prompt.txt，內嵌於 Judicial3.Ai），
/// 評測管線（evaluation/round0/pipeline/analysis-ruleset.mjs）讀同一檔案，不得另立第二份規則。
/// </summary>
public sealed class AnalysisRuleSetTests
{
    private const string RuleTextMarker = "硬性規則：";

    [Fact]
    public void ProductPromptRendersSharedTemplateWithPseudonymNote()
    {
        string prompt = AnalysisRuleSet.AnalysisSystemPrompt;

        Assert.Contains(AnalysisRuleSet.PseudonymizedInputNote, prompt);
        Assert.DoesNotContain(AnalysisRuleSet.InputNotePlaceholder, prompt);
        Assert.Contains("requiresHumanReview 必須是 JSON 布林值 true", prompt);
        Assert.Contains("offense 不確定條號時用「罪名（條號待查）」", prompt);
        Assert.Contains("中華民國刑法#339#1", prompt);
        Assert.Contains("evidenceGaps 必為陣列", prompt);
        Assert.Contains("SubjectiveEvidence（認知、意圖、動機）", prompt);
        Assert.Contains("ObjectiveTrace（監視器、物證、鑑定、紀錄）", prompt);
        Assert.Contains("ProcedureCheck（登記、流程、通報、筆錄）", prompt);
        // 負面指令「不得列無涉罪名」已由正向列表取代（PLAN v8.1 §4）。
        Assert.DoesNotContain("不得列出與案情類型完全無涉的罪名", prompt);
    }

    [Fact]
    public void PlainInputRenderingKeepsTheSameRulesWithoutPseudonymNote()
    {
        string prompt = AnalysisRuleSet.Render(AnalysisRuleSet.PlainInputNote);

        Assert.Contains("輸入是案件來源文字。\n只使用輸入明載的事實", prompt);
        Assert.DoesNotContain(AnalysisRuleSet.PseudonymizedInputNote, prompt);
        Assert.DoesNotContain(AnalysisRuleSet.InputNotePlaceholder, prompt);
        Assert.Contains("offense 不確定條號時用「罪名（條號待查）」", prompt);
    }

    [Fact]
    public void EvaluationPipelineReadsTheSameSingleSourceFile()
    {
        string root = RepoRoot();
        string rulesFile = Path.Combine(root, "src", "Judicial3.Ai", "Rules", "analysis-prompt.txt");
        Assert.True(File.Exists(rulesFile), $"共用規則檔不存在：{rulesFile}");
        Assert.Equal(File.ReadAllText(rulesFile).Replace("\r\n", "\n"), AnalysisRuleSet.SharedTemplate);

        string module = File.ReadAllText(Path.Combine(root, "evaluation", "round0", "pipeline", "analysis-ruleset.mjs"));
        Assert.Contains("analysis-prompt.txt", module); // 模組指向產品端同一檔案
        Assert.Contains($"\"{AnalysisRuleSet.PseudonymizedInputNote}\"", module);
        Assert.Contains($"\"{AnalysisRuleSet.PlainInputNote}\"", module);

        foreach (string script in new[] { "run.mjs" })
        {
            string pipeline = File.ReadAllText(Path.Combine(root, "evaluation", "round0", "pipeline", script));
            Assert.Contains("analysis-ruleset.mjs", pipeline);
            Assert.DoesNotContain(RuleTextMarker, pipeline); // 不得在評測腳本內另立第二份規則
        }
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 8 && directory is not null; depth++, directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Judicial3.sln"))) return directory.FullName;
        }
        throw new InvalidOperationException($"找不到 repo 根目錄（起點：{AppContext.BaseDirectory}）");
    }
}
