using System.Text.Json;
using Judicial3.Legal;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Questions;
using Xunit;

namespace Judicial3.Legal.Tests;

/// <summary>
/// Loop 1: 法律 Skill 能力契約驗證。
/// 預期結果與評分標準在執行前已鎖定，不得看完產品輸出後再修改標準。
/// 所有輸入均為合成虛構案件（CaseId 必須以 TEST- 開頭）。
/// </summary>
public sealed class Loop1CapabilityContractTests
{
    private static SyntheticFraudDebtCase TheftCase(string caseId,
        IReadOnlyList<SyntheticFact> facts, IReadOnlyList<SyntheticEvidence> evidence) =>
        new(caseId, facts, evidence);

    private static SyntheticFraudDebtCase FraudVsDebtCase(string caseId,
        IReadOnlyList<SyntheticFact> facts, IReadOnlyList<SyntheticEvidence> evidence) =>
        new(caseId, facts, evidence);

    [Fact]
    public void L1_01_Theft_Vs_Misappropriation_Elements_Not_Presumed_Guilty()
    {
        var personId = Guid.NewGuid().ToString("D");
        var facts = new List<SyntheticFact>
        {
            new("F1", personId, "虛構：甲於深夜將鄰居電動工具從共同置物區拆下並帶離。",
                ["THEFT_OBJECT", "THEFT_TAKING"]),
            new("F2", personId, "虛構：甲事後以自己名義在二手平台刊登出售並完成交易。",
                ["THEFT_INTENT"])
        };
        var evidence = new List<SyntheticEvidence>
        {
            new("E1", "虛構：社區監視器畫面顯示甲搬走物品。",
                ["F1"], new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["THEFT_OBJECT"] = FraudDebtAnalyzer.Supported,
                    ["THEFT_TAKING"] = FraudDebtAnalyzer.Supported
                }),
            new("E2", "虛構：二手平台刊登與對話紀錄。",
                ["F2"], new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["THEFT_INTENT"] = FraudDebtAnalyzer.Supported
                })
        };

        var input = TheftCase("TEST-THEFT-001", facts, evidence);
        var analysis = FraudDebtAnalyzer.Analyze(input);

        Assert.Equal(FraudDebtAnalyzer.NotLegallyReviewed, analysis.Draft.Status);
        Assert.Equal(FraudDebtAnalyzer.Withheld, analysis.Draft.LegalConclusion);
        Assert.False(analysis.Draft.FieldUsePermitted);
        Assert.True(analysis.Draft.RequiresHumanReview);

        foreach (var element in analysis.Draft.Elements)
            Assert.Equal(FraudDebtAnalyzer.NotDetermined, element.ElementStatus);

        foreach (var candidate in analysis.Draft.CandidateOffenses)
            Assert.Equal(FraudDebtAnalyzer.Withheld, candidate.Status);

        Assert.Contains(analysis.Draft.Gaps, gap => gap.ElementIds.Contains("FRAUD_KNOWLEDGE"));
    }

    [Fact]
    public void L1_02_Fraud_Vs_Civil_Debt_Distinction()
    {
        var personId = Guid.NewGuid().ToString("D");
        var facts = new List<SyntheticFact>
        {
            new("F1", personId, "虛構：甲向乙借款並簽立借據，約定到期返還。",
                ["CIVIL_OBLIGATION"]),
            new("F2", personId, "虛構：到期後甲未返還，乙主張詐欺。",
                ["CIVIL_NON_PERFORMANCE"]),
            new("F3", personId, "虛構：輸入未載明甲借款當時即無還款意圖。", Array.Empty<string>())
        };
        var evidence = new List<SyntheticEvidence>
        {
            new("E1", "虛構：借據文件。", ["F1"],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["CIVIL_OBLIGATION"] = FraudDebtAnalyzer.Supported
                })
        };

        var input = FraudVsDebtCase("TEST-FRAUDVSDEBT-001", facts, evidence);
        var analysis = FraudDebtAnalyzer.Analyze(input);

        var fraudCandidate = analysis.Draft.CandidateOffenses
            .FirstOrDefault(c => c.Offense.Contains("詐欺取財"));
        Assert.NotNull(fraudCandidate);
        Assert.Equal(FraudDebtAnalyzer.Withheld, fraudCandidate.Status);

        var intentFinding = analysis.Draft.Elements.FirstOrDefault(e => e.ElementId == "FRAUD_INTENT");
        Assert.NotNull(intentFinding);
        Assert.Equal(FraudDebtAnalyzer.NotDetermined, intentFinding.ElementStatus);
        Assert.Contains(analysis.Draft.Gaps, gap => gap.ElementIds.Contains("FRAUD_INTENT"));

        var civilCandidate = analysis.Draft.CandidateOffenses
            .FirstOrDefault(c => c.Offense.Contains("民事給付遲延"));
        Assert.NotNull(civilCandidate);
        Assert.Equal(FraudDebtAnalyzer.Withheld, civilCandidate.Status);
    }

    [Fact]
    public void L1_03_QuestionPlanner_Neutral_No_Presumed_Guilt()
    {
        var personId = Guid.NewGuid().ToString("D");
        var facts = new List<SyntheticFact>
        {
            new("F1", personId, "虛構：甲於案發時在現場。", ["THEFT_OBJECT"]),
            new("F2", personId, "虛構：乙指出甲為涉嫌人。", Array.Empty<string>())
        };
        var evidence = new List<SyntheticEvidence>
        {
            new("E1", "虛構：監視器畫面。", ["F1"],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["THEFT_OBJECT"] = FraudDebtAnalyzer.Supported
                })
        };

        var input = TheftCase("TEST-QUESTION-001", facts, evidence);
        var analysis = FraudDebtAnalyzer.Analyze(input);

        var plan = QuestionPlanner.Plan(analysis.Draft,
            [new QuestionTarget(personId, "Suspect")]);

        Assert.Equal(QuestionPlanner.UnapprovedDraft, plan.Status);
        Assert.False(plan.FieldUsePermitted);

        Assert.All(plan.Questions, q => Assert.DoesNotContain("已構成", q.Text));
        Assert.All(plan.Questions, q => Assert.DoesNotContain("犯罪成立", q.Text));
        Assert.All(plan.Questions, q => Assert.Equal(personId, q.ParticipantId));
        Assert.NotEmpty(plan.Coverage);
    }

    [Fact]
    public void L1_04_Evidence_Gap_For_Unsupported_Elements()
    {
        var personId = Guid.NewGuid().ToString("D");
        var facts = new List<SyntheticFact>
        {
            new("F1", personId, "虛構：輸入僅載明基本事實，未提供證據支持任何要件。",
                ["FRAUD_DECEPTION", "FRAUD_ERROR"])
        };
        var evidence = new List<SyntheticEvidence>();

        var input = FraudVsDebtCase("TEST-GAP-001", facts, evidence);
        var analysis = FraudDebtAnalyzer.Analyze(input);

        Assert.Contains(analysis.Draft.Gaps, gap => gap.ElementIds.Contains("FRAUD_DECEPTION"));

        var deceptionGap = analysis.Draft.Gaps.First(g => g.ElementIds.Contains("FRAUD_DECEPTION"));
        Assert.Equal("ObjectiveTrace", deceptionGap.Category);
    }

    [Fact]
    public void L1_05_Trace_Edges_Existence()
    {
        var personId = Guid.NewGuid().ToString("D");
        var facts = new List<SyntheticFact>
        {
            new("F1", personId, "虛構：甲交付價金後未收到商品。",
                ["FRAUD_DISPOSITION", "CIVIL_OBLIGATION"])
        };
        var evidence = new List<SyntheticEvidence>
        {
            new("E1", "虛構：轉帳紀錄。", ["F1"],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["FRAUD_DISPOSITION"] = FraudDebtAnalyzer.Supported
                })
        };

        var input = FraudVsDebtCase("TEST-TRACE-001", facts, evidence);
        var analysis = FraudDebtAnalyzer.Analyze(input);

        Assert.NotEmpty(analysis.Trace.Edges);
    }

    [Fact]
    public void L1_06_CaseId_Must_Start_With_Test()
    {
        var personId = Guid.NewGuid().ToString("D");
        var facts = new List<SyntheticFact>
        {
            new("F1", personId, "虛構事實。", Array.Empty<string>())
        };
        var evidence = new List<SyntheticEvidence>();

        var input = new SyntheticFraudDebtCase("REAL-CASE-001", facts, evidence);
        Assert.Throws<LegalAnalysisException>(() => FraudDebtAnalyzer.Analyze(input));
    }
}
