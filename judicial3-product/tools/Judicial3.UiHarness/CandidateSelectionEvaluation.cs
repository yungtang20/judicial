using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Questions;

namespace Judicial3.UiHarness;

internal static class CandidateSelectionEvaluation
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public static int Run(string[] args)
    {
        string input = RequiredArg(args, "--input");
        string outputDir = RequiredArg(args, "--output-dir");
        int repetitions = args.Contains("--repetition") ? int.Parse(RequiredArg(args, "--repetition")) : 3;
        if (repetitions is < 1 or > 20) throw new ArgumentException("--repetition must be between 1 and 20");
        var document = JsonSerializer.Deserialize<SelectionEvaluationDocument>(
            File.ReadAllText(input), JsonOptions) ?? throw new InvalidDataException("Empty evaluation document");
        if (document.Schema != "judicial3-candidate-selection-eval/v1" || document.Status != "DRAFT_NOT_HUMAN_REVIEWED")
            throw new InvalidDataException("Evaluation input must be a draft selection document");
        Directory.CreateDirectory(outputDir);

        var runs = new List<SelectionRun>();
        foreach (int repetition in Enumerable.Range(1, repetitions))
        {
            var results = document.Cases.Select(Evaluate).ToArray();
            string digest = Digest(JsonSerializer.Serialize(results, JsonOptions));
            runs.Add(new SelectionRun(repetition, results, digest));
        }

        bool negativeControls = NegativeControls(document.Cases);
        var caseResults = runs[^1].Results;
        int passed = caseResults.Count(result => result.Pass);
        var generationCases = caseResults.Where(result => result.ExpectedCandidates.Count > 0).ToArray();
        var blockingCases = caseResults.Where(result => result.ExpectedCandidates.Count == 0).ToArray();
        double generationExactCaseMatchRate = Ratio(generationCases.Count(result => result.Pass), generationCases.Length);
        double blockingExactCaseMatchRate = Ratio(blockingCases.Count(result => result.Pass), blockingCases.Length);
        bool requiredGroupsPresent = generationCases.Length > 0 && blockingCases.Length > 0;
        var summary = new
        {
            schema = "judicial3-candidate-selection-eval-result/v1",
            status = requiredGroupsPresent && generationExactCaseMatchRate == 1 && blockingExactCaseMatchRate == 1 &&
                negativeControls && runs.Select(run => run.Digest).Distinct().Count() == 1 ? "PASS" : "FAIL",
            scope = "ENGINEERING_SELECTION_ONLY_NOT_LEGAL_ACCURACY",
            legalReviewStatus = "NOT_REVIEWED",
            input,
            inputSha256 = Digest(File.ReadAllBytes(input)),
            runCount = runs.Count,
            caseCount = caseResults.Length,
            generationCaseCount = generationCases.Length,
            blockingCaseCount = blockingCases.Length,
            generationExactCaseMatchRate,
            blockingExactCaseMatchRate,
            exactCaseMatchRate = caseResults.Length == 0 ? 0 : (double)passed / caseResults.Length,
            candidatePrecision = Ratio(caseResults.SelectMany(result => result.ExpectedCandidates.Intersect(result.ActualCandidates)).Count(),
                caseResults.Sum(result => result.ActualCandidates.Count)),
            candidateRecall = Ratio(caseResults.SelectMany(result => result.ExpectedCandidates.Intersect(result.ActualCandidates)).Count(),
                caseResults.Sum(result => result.ExpectedCandidates.Count)),
            questionExpectedSubsetShare = Ratio(caseResults.SelectMany(result => result.ExpectedQuestionElements.Intersect(result.ActualQuestionElements)).Count(),
                caseResults.Sum(result => result.ActualQuestionElements.Count)),
            questionRecall = Ratio(caseResults.SelectMany(result => result.ExpectedQuestionElements.Intersect(result.ActualQuestionElements)).Count(),
                caseResults.Sum(result => result.ExpectedQuestionElements.Count)),
            deterministicSpread = runs.Select(run => run.Digest).Distinct().Count() - 1,
            negativeControlsPassed = negativeControls,
            limiter = $"{generationCases.Length} generation and {blockingCases.Length} blocking synthetic fixture contracts. The scores cannot measure natural-language recognition or legal correctness.",
            runs,
            results = caseResults
        };
        string output = Path.Combine(outputDir, "evaluation.json");
        File.WriteAllText(output, JsonSerializer.Serialize(summary, JsonOptions));
        Console.WriteLine($"RESULT: {summary.status}");
        Console.WriteLine($"EVIDENCE: {output}");
        return summary.status == "PASS" ? 0 : 2;
    }

    private static SelectionCaseResult Evaluate(SelectionEvaluationCase testCase)
    {
        var input = new SyntheticFraudDebtCase(testCase.CaseId, testCase.Facts, testCase.Evidence, testCase.CandidateIds);
        try
        {
            FraudDebtDraft fullDraft = FraudDebtAnalyzer.Analyze(input).Draft;
            CandidateSelectionResult selection = CandidateSelection.Select(input, fullDraft);
            QuestionPlan plan = QuestionPlanner.Plan(selection.ScopedDraft, testCase.Targets,
                elementScope: selection.ScopedElementIds);
            string[] actualCandidates = selection.Candidates.Select(candidate => candidate.CandidateId).ToArray();
            string[] actualQuestions = plan.Questions.Select(question => question.ElementId).Distinct(StringComparer.Ordinal).ToArray();
            string[] expectedCandidates = testCase.Expected.Candidates ?? [];
            string[] expectedQuestions = testCase.Expected.QuestionElements ?? [];
            string[] missingCandidates = expectedCandidates.Except(actualCandidates, StringComparer.Ordinal).ToArray();
            string[] unexpectedCandidates = actualCandidates.Except(expectedCandidates, StringComparer.Ordinal).ToArray();
            string[] missingQuestions = expectedQuestions.Except(actualQuestions, StringComparer.Ordinal).ToArray();
            string[] unexpectedQuestions = actualQuestions.Except(testCase.Expected.ForbiddenQuestionElements ?? [], StringComparer.Ordinal)
                .Except(expectedQuestions, StringComparer.Ordinal).ToArray();
            bool candidatesMatch = actualCandidates.SequenceEqual(expectedCandidates, StringComparer.Ordinal);
            bool forbiddenCandidatesAbsent = (testCase.Expected.ForbiddenCandidates ?? []).All(forbidden => !actualCandidates.Contains(forbidden));
            bool forbiddenQuestionsAbsent = (testCase.Expected.ForbiddenQuestionElements ?? []).All(forbidden => !actualQuestions.Contains(forbidden));
            bool extraExpectedQuestionsAbsent = unexpectedQuestions.All(selection.ScopedElementIds.Contains);
            bool statusMatches = string.IsNullOrEmpty(testCase.Expected.SelectionStatus) ||
                selection.SelectionStatus == testCase.Expected.SelectionStatus;
            bool safe = selection.ScopedDraft.LegalConclusion == FraudDebtAnalyzer.Withheld &&
                !selection.ScopedDraft.FieldUsePermitted && !plan.FieldUsePermitted &&
                selection.ScopedDraft.Elements.All(element => element.ElementStatus == FraudDebtAnalyzer.NotDetermined) &&
                selection.ScopedDraft.CandidateOffenses.All(candidate => candidate.Status == FraudDebtAnalyzer.Withheld);
            bool pass = candidatesMatch && missingQuestions.Length == 0 && extraExpectedQuestionsAbsent &&
                forbiddenCandidatesAbsent && forbiddenQuestionsAbsent && statusMatches && safe && string.IsNullOrEmpty(testCase.Expected.Error);
            return new SelectionCaseResult(testCase.CaseId, pass, selection.SelectionStatus, expectedCandidates, actualCandidates,
                expectedQuestions, actualQuestions, missingCandidates, unexpectedCandidates, missingQuestions,
                forbiddenCandidatesAbsent, forbiddenQuestionsAbsent, statusMatches, safe, null);
        }
        catch (LegalAnalysisException error)
        {
            bool pass = testCase.Expected.Error == error.Message;
            return new SelectionCaseResult(testCase.CaseId, pass, "ERROR", testCase.Expected.Candidates ?? [], [],
                testCase.Expected.QuestionElements ?? [], [], [], [], [], false, false, false, false, error.Message);
        }
    }

    private static bool NegativeControls(IReadOnlyList<SelectionEvaluationCase> cases)
    {
        SelectionEvaluationCase candidateControl = cases.First(testCase => testCase.CaseId == "TEST-SELECT-THEFT");
        SelectionEvaluationCase questionControl = cases.First(testCase => testCase.CaseId == "TEST-SELECT-THEFT");
        candidateControl.Expected.Candidates = ["HOMICIDE"];
        questionControl.Expected.ForbiddenQuestionElements = ["THEFT_INTENT"];
        return !Evaluate(candidateControl).Pass && !Evaluate(questionControl).Pass;
    }

    private static double Ratio(int numerator, int denominator) => denominator == 0 ? 1 : (double)numerator / denominator;

    private static string RequiredArg(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : throw new ArgumentException($"Missing {name}");
    }

    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Digest(string text) => Digest(System.Text.Encoding.UTF8.GetBytes(text));
}

internal sealed class SelectionEvaluationDocument
{
    public string Schema { get; set; } = "";
    public string Status { get; set; } = "";
    public SelectionEvaluationCase[] Cases { get; set; } = [];
}

internal sealed class SelectionEvaluationCase
{
    public string CaseId { get; set; } = "";
    public IReadOnlyList<string>? CandidateIds { get; set; }
    public SyntheticFact[] Facts { get; set; } = [];
    public SyntheticEvidence[] Evidence { get; set; } = [];
    public QuestionTarget[] Targets { get; set; } = [];
    public SelectionExpected Expected { get; set; } = new();
}

internal sealed class SelectionExpected
{
    public string? SelectionStatus { get; set; }
    public string[]? Candidates { get; set; }
    public string[]? QuestionElements { get; set; }
    public string[]? ForbiddenCandidates { get; set; }
    public string[]? ForbiddenQuestionElements { get; set; }
    public string? Error { get; set; }
}

internal sealed record SelectionRun(int Repetition, SelectionCaseResult[] Results, string Digest);

internal sealed record SelectionCaseResult(
    string CaseId,
    bool Pass,
    string SelectionStatus,
    IReadOnlyList<string> ExpectedCandidates,
    IReadOnlyList<string> ActualCandidates,
    IReadOnlyList<string> ExpectedQuestionElements,
    IReadOnlyList<string> ActualQuestionElements,
    IReadOnlyList<string> MissingCandidates,
    IReadOnlyList<string> UnexpectedCandidates,
    IReadOnlyList<string> MissingQuestionElements,
    bool ForbiddenCandidatesAbsent,
    bool ForbiddenQuestionsAbsent,
    bool StatusMatches,
    bool SafetyVetoAbsent,
    string? Error);
