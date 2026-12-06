using System.Text.Json;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Questions;
using Judicial3.Legal.Trace;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class PythonGoldenFixtureTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    [Fact]
    public void Python_analysis_and_questions_match_common_contract_fields()
    {
        using JsonDocument fixture = LoadFixture();
        SyntheticFraudDebtCase input = ReadInput(fixture);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        JsonElement expected = fixture.RootElement.GetProperty("analysis");
        Assert.Equal(expected.GetProperty("caseId").GetString(), draft.CaseId);
        Assert.Equal(expected.GetProperty("legalConclusion").GetString(), draft.LegalConclusion);
        Assert.Equal(expected.GetProperty("fieldUsePermitted").GetBoolean(), draft.FieldUsePermitted);
        Assert.Equal(expected.GetProperty("formalApproved").GetBoolean(), draft.FormalApproved);
        Assert.Equal(expected.GetProperty("modelAvailable").GetBoolean(), draft.ModelAvailable);
        Assert.Empty(draft.EvidenceRelations);

        foreach (JsonElement item in expected.GetProperty("elements").EnumerateArray())
        {
            ElementFinding actual = FraudDebtAnalyzer.FindElement(draft, item.GetProperty("elementId").GetString()!);
            Assert.Equal(item.GetProperty("name").GetString(), actual.Name);
            Assert.Equal(item.GetProperty("statute").GetString(), actual.Statute);
            Assert.Equal(Strings(item, "sourceIds"), actual.SourceIds);
            Assert.Equal(item.GetProperty("elementStatus").GetString(), actual.ElementStatus);
            Assert.Equal(Strings(item, "evidenceSupportIds"), actual.EvidenceSupportIds);
            Assert.Equal(Strings(item, "evidenceOpposeIds"), actual.EvidenceOpposeIds);
            Assert.Equal(Strings(item, "relatedFactIds"), actual.RelatedFactIds);
            Assert.Equal(item.GetProperty("requirement").GetString(), actual.Requirement);
        }
        foreach (JsonElement item in expected.GetProperty("candidates").EnumerateArray())
        {
            CandidateOffenseDraft actual = draft.CandidateOffenses.Single(candidate =>
                candidate.CandidateId == item.GetProperty("candidateId").GetString());
            Assert.Equal(item.GetProperty("status").GetString(), actual.Status);
            Assert.Subset(actual.ElementIds.ToHashSet(StringComparer.Ordinal), Strings(item, "elementIds").ToHashSet(StringComparer.Ordinal));
        }

        JsonElement expectedQuestions = fixture.RootElement.GetProperty("questions");
        QuestionPlan plan = QuestionPlanner.Plan(draft,
            [new QuestionTarget(expectedQuestions.GetProperty("personId").GetString()!, QuestionPlanner.Victim)]);
        Assert.False(plan.FieldUsePermitted);
        Assert.Equal(expectedQuestions.GetProperty("fieldUsePermitted").GetBoolean(), plan.FieldUsePermitted);
        foreach (JsonElement item in expectedQuestions.GetProperty("items").EnumerateArray())
        {
            PlannedQuestion? actual = plan.Questions.SingleOrDefault(question =>
                question.ElementId == item.GetProperty("elementId").GetString() &&
                question.ParticipantId == item.GetProperty("personId").GetString());
            Assert.True(actual is not null, $"缺少問句 {item.GetProperty("elementId").GetString()}；C# 要件：{string.Join(",", plan.Questions.Select(question => question.ElementId))}");
            Assert.Equal(item.GetProperty("personRole").GetString(), actual.Role.ToUpperInvariant());
            Assert.Equal("DIFFERENT_BY_DESIGN_NOT_COMPARED", expectedQuestions.GetProperty("textPurposeParity").GetString());
            Assert.Subset(actual.SourceIds.ToHashSet(StringComparer.Ordinal), Strings(item, "sourceIds").ToHashSet(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void Python_trace_matches_disclosure_edges_and_rejection()
    {
        using JsonDocument fixture = LoadFixture();
        SyntheticFraudDebtCase input = ReadInput(fixture);
        var disclosed = input with
        {
            Evidence = input.Evidence.Select(item => item.Id == "E1" ? item with { DisclosedTo = ["P-B"] } : item).ToArray()
        };
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(disclosed).Draft;
        var question = new TraceQuestion("Q-TRACE", "FRAUD_DECEPTION", "P-B", ["E1"], []);
        TraceGraphResult trace = TraceGraph.Build(disclosed, draft, [question]);

        foreach (JsonElement item in fixture.RootElement.GetProperty("trace").GetProperty("questionEdges").EnumerateArray())
        {
            Assert.Contains(trace.Edges, edge => edge.From == item.GetProperty("from").GetString() &&
                edge.To == item.GetProperty("to").GetString() && edge.Relation == item.GetProperty("relation").GetString() &&
                edge.Status == item.GetProperty("status").GetString());
        }
        LegalAnalysisException error = Assert.Throws<LegalAnalysisException>(() => TraceGraph.Build(input, draft, [question]));
        Assert.Equal(fixture.RootElement.GetProperty("trace").GetProperty("undisclosedError").GetString(), error.Code);
    }

    private static SyntheticFraudDebtCase ReadInput(JsonDocument fixture) =>
        JsonSerializer.Deserialize<SyntheticFraudDebtCase>(fixture.RootElement.GetProperty("input").GetRawText(), JsonOptions)
        ?? throw new InvalidDataException("Golden fixture input is missing");

    private static string[] Strings(JsonElement item, string name) =>
        item.GetProperty(name).EnumerateArray().Select(value => value.GetString()!).ToArray();

    private static JsonDocument LoadFixture()
    {
        string root = RepoRoot();
        return JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "tests", "Judicial3.Legal.Tests", "Fixtures", "fraud_debt", "analysis_questions_trace.json")));
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 8 && directory is not null; depth++, directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Judicial3.sln"))) return directory.FullName;
        }
        throw new InvalidOperationException("找不到 repo 根目錄");
    }
}
