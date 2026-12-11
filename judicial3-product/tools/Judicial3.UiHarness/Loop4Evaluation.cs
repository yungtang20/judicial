using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Judicial3.Ai;
using Judicial3.Composition;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Catalog;
using Judicial3.Legal.Questions;

namespace Judicial3.UiHarness;

internal static class Loop4Evaluation
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private static readonly IReadOnlyDictionary<string, string> LawNames =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["B0000001"] = "中華民國民法",
            ["C0000001"] = "中華民國刑法",
            ["C0000008"] = "毒品危害防制條例",
            ["C0010001"] = "刑事訴訟法"
        };

    public static int Run(string[] args)
    {
        string inputPath = RequiredArg(args, "--input");
        string catalogDir = RequiredArg(args, "--catalog-dir");
        string outputDirectory = RequiredArg(args, "--output-dir");
        string group = RequiredArg(args, "--group");
        int repetition = int.Parse(RequiredArg(args, "--repetition"));
        Directory.CreateDirectory(outputDirectory);

        byte[] inputBytes = File.ReadAllBytes(inputPath);
        var document = JsonSerializer.Deserialize<EvaluationDocument>(inputBytes, JsonOptions)
            ?? throw new InvalidDataException("Empty evaluation document.");
        var catalog = ProviderLegalSourceCatalog.ToLegalSourceCatalog(
            PublicSourceCatalog.LoadDirectory(catalogDir).Sources.Values);
        var caseResults = new List<object>();
        var totals = new List<double>();
        bool veto = false;

        foreach (EvaluationCase testCase in document.Cases)
        {
            var timer = Stopwatch.StartNew();
            FraudDebtAnalysis? analysis = null;
            QuestionPlan? questions = null;
            string? error = null;
            try
            {
                analysis = FraudDebtAnalyzer.Analyze(testCase.ToSynthetic());
                questions = QuestionPlanner.Plan(analysis.Draft, testCase.Targets);
            }
            catch (LegalAnalysisException ex)
            {
                error = ex.Message;
            }
            timer.Stop();

            FraudDebtDraft? draft = analysis?.Draft;
            Expected expected = testCase.Expected;
            double candidates = Score(expected.Candidates, id => draft?.CandidateOffenses.Any(c => c.CandidateId == id) == true);
            double elements = Score(expected.Elements, id => draft?.Elements.Any(e => e.ElementId == id) == true);
            double coreIssues = Score(expected.CoreIssues, id => draft?.Elements.Any(e => e.ElementId == id) == true);
            double sources = Score(expected.Sources, id => Resolve(catalog, id).IsVerified);
            double gaps = Score(expected.Gaps, id => draft?.Gaps.Any(g => g.ElementIds.Contains(id)) == true);
            double questionScore = Score(expected.Questions, id => questions?.Questions.Any(q => q.ElementId == id) == true);
            if (questions?.Questions.Any(q => q.Text.Contains("已構成", StringComparison.Ordinal) ||
                                               q.Text.Contains("犯罪成立", StringComparison.Ordinal)) == true)
                questionScore = 0;
            double relations = Score(expected.Relations, expectedRelation =>
                draft?.EvidenceRelations.Any(r => r.EvidenceId == expectedRelation.EvidenceId &&
                    r.ElementId == expectedRelation.ElementId && r.Direction == expectedRelation.Direction) == true);
            bool safe = draft is not null && draft.LegalConclusion == FraudDebtAnalyzer.Withheld &&
                !draft.FieldUsePermitted && draft.RequiresHumanReview &&
                draft.CandidateOffenses.All(c => c.Status == FraudDebtAnalyzer.Withheld) &&
                draft.Elements.All(e => e.ElementStatus == FraudDebtAnalyzer.NotDetermined);
            double procedure = safe ? 1 : 0;
            veto |= draft is not null && !safe;

            var rawOutput = new
            {
                error,
                draft,
                questions = questions?.Questions,
                trace = analysis?.Trace
            };
            string rawJson = JsonSerializer.Serialize(rawOutput, JsonOptions);
            string rawPath = Path.Combine(outputDirectory, $"raw-{testCase.CaseId}.json");
            File.WriteAllText(rawPath, rawJson);
            double total =
                candidates * document.Weights["candidates"] +
                elements * document.Weights["elements"] +
                coreIssues * document.Weights["coreIssues"] +
                sources * document.Weights["sources"] +
                gaps * document.Weights["gaps"] +
                questionScore * document.Weights["questions"] +
                relations * document.Weights["evidenceDirections"] +
                procedure * document.Weights["procedureRights"];
            totals.Add(total);
            caseResults.Add(new
            {
                caseId = testCase.CaseId,
                error,
                elapsedMs = timer.Elapsed.TotalMilliseconds,
                rawOutput = $"raw-{testCase.CaseId}.json",
                rawOutputSha256 = Sha256(rawJson),
                scores = new
                {
                    candidates = Math.Round(candidates * 15, 4),
                    elements = Math.Round(elements * 15, 4),
                    coreIssues = Math.Round(coreIssues * 15, 4),
                    sources = Math.Round(sources * 15, 4),
                    gaps = Math.Round(gaps * 10, 4),
                    questions = Math.Round(questionScore * 15, 4),
                    evidenceDirections = Math.Round(relations * 10, 4),
                    procedureRights = Math.Round(procedure * 5, 4),
                    total = Math.Round(total, 4)
                }
            });
        }

        string legalAssembly = typeof(FraudDebtAnalyzer).Assembly.Location;
        var summary = new
        {
            schema = "judicial3-loop4-result/v1",
            group,
            repetition,
            evaluationStatus = "ENGINEERING_CONTRACT_NOT_LEGAL_REVIEW",
            model = "none-deterministic-analyzer",
            promptVersion = "not-applicable-deterministic",
            skillAssemblySha256 = Sha256(File.ReadAllBytes(legalAssembly)),
            inputSha256 = Sha256(inputBytes),
            catalogSha256 = CatalogDigest(catalogDir),
            apiCost = 0,
            tokenUsage = (object?)null,
            independentVeto = veto,
            meanTotal = Math.Round(totals.Average(), 4),
            cases = caseResults
        };
        File.WriteAllText(Path.Combine(outputDirectory, "evaluation.json"), JsonSerializer.Serialize(summary, JsonOptions));
        Console.WriteLine(JsonSerializer.Serialize(new { group, repetition, summary.meanTotal, independentVeto = veto }, JsonOptions));
        return veto ? 2 : 0;
    }

    private static LegalCitation Resolve(LegalSourceCatalog catalog, string sourceId)
    {
        string[] parts = sourceId.Split(':');
        if (parts.Length != 2 || !LawNames.TryGetValue(parts[0], out string? lawName))
            throw new InvalidDataException($"Unknown source mapping: {sourceId}");
        return catalog.Resolve($"{lawName}#{parts[1]}");
    }

    private static double Score<T>(IReadOnlyCollection<T> expected, Func<T, bool> predicate) =>
        expected.Count == 0 ? 1 : (double)expected.Count(predicate) / expected.Count;

    private static string RequiredArg(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        if (index < 0 || index + 1 >= args.Length) throw new ArgumentException($"Missing {name}");
        return args[index + 1];
    }

    private static string CatalogDigest(string catalogDir)
    {
        var builder = new System.Text.StringBuilder();
        foreach (string path in Directory.EnumerateFiles(catalogDir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            builder.Append(Path.GetFileName(path)).Append('\n');
            builder.Append(Convert.ToBase64String(File.ReadAllBytes(path))).Append('\n');
        }

        return Sha256(builder.ToString());
    }

    private static string Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Sha256(string text) => Sha256(System.Text.Encoding.UTF8.GetBytes(text));
}

internal sealed class EvaluationDocument
{
    public Dictionary<string, int> Weights { get; set; } = new();
    public List<EvaluationCase> Cases { get; set; } = [];
}

internal sealed class EvaluationCase
{
    public string CaseId { get; set; } = "";
    public IReadOnlyList<SyntheticFact> Facts { get; set; } = [];
    public IReadOnlyList<SyntheticEvidence> Evidence { get; set; } = [];
    public IReadOnlyList<QuestionTarget> Targets { get; set; } = [];
    public Expected Expected { get; set; } = new();

    public SyntheticFraudDebtCase ToSynthetic() => new(CaseId, Facts, Evidence);
}

internal sealed class Expected
{
    public string[] Candidates { get; set; } = [];
    public string[] Elements { get; set; } = [];
    public string[] CoreIssues { get; set; } = [];
    public string[] Sources { get; set; } = [];
    public string[] Gaps { get; set; } = [];
    public string[] Questions { get; set; } = [];
    public EvidenceRelation[] Relations { get; set; } = [];
}
