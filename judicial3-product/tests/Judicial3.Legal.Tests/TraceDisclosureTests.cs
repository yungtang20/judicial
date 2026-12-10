using System.Text.Json;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Trace;
using Xunit;

namespace Judicial3.Legal.Tests;

/// <summary>
/// GAP-010 黃金對照：同一 fixture 輸入下，已揭露證據_question 邊標 REVIEWS_DISCLOSED_EVIDENCE，
/// 未揭露即 TRACE_QUESTION_EVIDENCE_NOT_DISCLOSED（與 Python build_trace 語意對齊）。
/// Python 側 golden 由 datasys 倉庫產出時以同一 fixture 逐欄比對。
/// </summary>
public sealed class TraceDisclosureTests
{
    private static (SyntheticFraudDebtCase Input, FraudDebtDraft Draft, JsonElement[] Questions) LoadFixture()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "TraceGoldenFixture.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement.Clone();
        var fact = root.GetProperty("fact");
        var evidence = root.GetProperty("evidence");
        var input = new SyntheticFraudDebtCase(
            root.GetProperty("case_id").GetString()!,
            [new SyntheticFact(
                fact.GetProperty("id").GetString()!,
                fact.GetProperty("person_id").GetString()!,
                fact.GetProperty("text").GetString()!,
                fact.GetProperty("element_ids").EnumerateArray().Select(e => e.GetString()!).ToArray())],
            [new SyntheticEvidence(
                evidence.GetProperty("id").GetString()!,
                evidence.GetProperty("description").GetString()!,
                evidence.GetProperty("fact_ids").EnumerateArray().Select(e => e.GetString()!).ToArray(),
                new Dictionary<string, string>())
            {
                DisclosedTo = evidence.GetProperty("disclosed_to").EnumerateArray().Select(e => e.GetString()!).ToArray(),
            }]);
        var draft = new FraudDebtDraft(
            root.GetProperty("case_id").GetString()!, "DRAFT", "WITHHELD",
            FieldUsePermitted: false, FormalApproved: false, ModelAvailable: false,
            RequiresHumanReview: true, EventDateApplicability: "NOT_VERIFIED",
            Elements: [], EvidenceRelations: [], Gaps: [], CandidateOffenses: []);
        var questions = root.GetProperty("questions").EnumerateArray().Select(q => q.Clone()).ToArray();
        return (input, draft, questions);
    }

    private static TraceQuestion ToTraceQuestion(JsonElement q) => new(
        q.GetProperty("question_id").GetString()!,
        q.GetProperty("element_id").GetString()!,
        q.GetProperty("evidence_ids").EnumerateArray().Select(e => e.GetString()!).ToArray(),
        [])
    {
        PersonId = q.GetProperty("person_id").GetString()!,
    };

    [Fact]
    public void DisclosedEvidenceQuestionProducesDisclosedEdge()
    {
        var (input, draft, questions) = LoadFixture();
        var disclosed = questions.Single(q => q.GetProperty("expected").GetString() == "REVIEWS_DISCLOSED_EVIDENCE");
        var result = TraceGraph.Build(input, draft, [ToTraceQuestion(disclosed)]);
        Assert.Contains(result.Edges, edge =>
            edge.From == "question:Q-DISCLOSED" && edge.To == "evidence:E1" &&
            edge.Relation == TraceGraph.ReviewsDisclosedEvidence &&
            edge.Status == TraceGraph.CallerAsserted);
    }

    [Fact]
    public void UndisclosedEvidenceQuestionIsRejected()
    {
        var (input, draft, questions) = LoadFixture();
        var undisclosed = questions.Single(q => q.GetProperty("expected").GetString() == "TRACE_QUESTION_EVIDENCE_NOT_DISCLOSED");
        var error = Assert.Throws<LegalAnalysisException>(() =>
            TraceGraph.Build(input, draft, [ToTraceQuestion(undisclosed)]));
        Assert.Equal(TraceGraph.TraceQuestionEvidenceNotDisclosed, error.Code);
    }
}
