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
    private const string RuleTextMarker = "basisQuotes 複製規則";

    [Fact]
    public void ProductPromptRendersSharedTemplateWithPseudonymNote()
    {
        string prompt = AnalysisRuleSet.AnalysisSystemPrompt;

        Assert.Contains(AnalysisRuleSet.PseudonymizedInputNote, prompt);
        Assert.DoesNotContain(AnalysisRuleSet.InputNotePlaceholder, prompt);
        // D 組三項規則：候選罪名正向列表、條號強制、證據缺口分類。
        Assert.Contains("14. 不確定是否成立時仍可列出候選（status 標 unknown）。", prompt);
        Assert.Contains("13. offense 欄必須為「罪名（刑法第N條第M項）」格式", prompt);
        Assert.Contains("evidenceGaps 分類規則（重要，至少各一條，除非輸入已載明）：", prompt);
        Assert.Contains("9. 「主觀證據」", prompt);
        Assert.Contains("10. 「客觀跡證」", prompt);
        Assert.Contains("11. 「程序查核」", prompt);
        // 負面指令「不得列無涉罪名」已由正向列表取代（PLAN v8.1 §4）。
        Assert.DoesNotContain("不得列出與案情類型完全無涉的罪名", prompt);
    }

    [Fact]
    public void PlainInputRenderingKeepsTheSameRulesWithoutPseudonymNote()
    {
        string prompt = AnalysisRuleSet.Render(AnalysisRuleSet.PlainInputNote);

        Assert.Contains("輸入是案件來源文字。\n只根據輸入文字做構成要件分析", prompt);
        Assert.DoesNotContain(AnalysisRuleSet.PseudonymizedInputNote, prompt);
        Assert.DoesNotContain(AnalysisRuleSet.InputNotePlaceholder, prompt);
        Assert.Contains("14. 不確定是否成立時仍可列出候選（status 標 unknown）。", prompt);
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
