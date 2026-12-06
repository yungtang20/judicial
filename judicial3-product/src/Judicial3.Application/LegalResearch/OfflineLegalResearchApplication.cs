using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Judicial3.Domain;
using Judicial3.Legal;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Catalog;
using Judicial3.Legal.Questions;

namespace Judicial3.Application.LegalResearch;

public sealed record OfflineLegalResearchSource(
    string Id,
    bool Found,
    string? Name,
    string? Url,
    string? TextSha256,
    string EventDateApplicability,
    bool IsVerified);

public sealed record OfflineLegalResearchResult(
    AnalysisRunRecord Run,
    IReadOnlyList<QuestionRecord> Questions,
    IReadOnlyList<OfflineLegalResearchSource> Sources,
    string LegalSourceDigest);

/// <summary>正式產品的離線候選法律研究用例；不接觸 AI Provider 或網路。</summary>
public sealed class OfflineLegalResearchApplication(ICaseStore store)
{
    public const string CandidateRuleVersion = "offline-candidate-research-v3";
    public const string ModelVersion = "none-deterministic";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public OfflineLegalResearchResult Run(
        CaseId caseId, long revision, ParticipantId target, IReadOnlyList<string> candidateIds, DateTimeOffset recordedAt,
        string? legalSkillRoot = null, DateTimeOffset? eventAt = null, DateTimeOffset? procedureAt = null,
        IReadOnlyList<string>? factElementIds = null, IReadOnlyList<string>? evidenceElementIds = null)
    {
        SourceRecord source = store.ReadSources(caseId).SingleOrDefault(item => item.Revision == revision)
            ?? throw new InvalidOperationException("RESEARCH_SOURCE_NOT_FOUND");
        Participant participant = store.ListParticipants(caseId).SingleOrDefault(item => item.Id == target)
            ?? throw new InvalidOperationException("RESEARCH_TARGET_NOT_FOUND");
        string role = participant.Role switch
        {
            ParticipantRole.Victim or ParticipantRole.Complainant => QuestionPlanner.Victim,
            ParticipantRole.Suspect => QuestionPlanner.Suspect,
            ParticipantRole.Witness => QuestionPlanner.Witness,
            _ => QuestionPlanner.Other
        };
        string caseKey = "TEST-" + caseId.Value.ToString("N");
        string personKey = participant.Id.Value.ToString("D");
        string[] requestedIds = candidateIds.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if (requestedIds.Length == 0)
            throw new InvalidOperationException("RESEARCH_CANDIDATE_REQUIRED");
        ResearchCandidateDefinition[] requestedDefinitions = CandidateSelection.ResearchCandidates
            .Where(candidate => requestedIds.Contains(candidate.CandidateId, StringComparer.Ordinal)).ToArray();
        if (requestedDefinitions.Length != requestedIds.Length)
            throw new InvalidOperationException("UNKNOWN_CANDIDATE_ID");
        if (requestedDefinitions.Any(candidate => !QuestionPlanner.RolesForElements(candidate.ElementIds).Contains(role)))
            throw new InvalidOperationException("RESEARCH_QUESTIONS_EMPTY_FOR_ROLE");
        var allowedInputIds = requestedDefinitions.SelectMany(candidate => candidate.ElementIds)
            .ToHashSet(StringComparer.Ordinal);
        string[] inputFactElementIds = ValidateInputElements(factElementIds ?? [], allowedInputIds);
        string[] inputEvidenceElementIds = ValidateInputElements(evidenceElementIds ?? [], allowedInputIds);
        if (inputFactElementIds.Length == 0 && inputEvidenceElementIds.Length == 0)
            throw new InvalidOperationException("RESEARCH_FACT_ELEMENTS_REQUIRED");
        var fact = new SyntheticFact("F1", personKey, source.Text, inputFactElementIds);
        var evidence = new SyntheticEvidence("E1", "案件來源（呼叫端未驗證主張）", ["F1"],
            inputEvidenceElementIds.ToDictionary(id => id, _ => FraudDebtAnalyzer.Insufficient, StringComparer.Ordinal));
        var temporal = TemporalContext.ForAnalysis(eventAt, procedureAt, recordedAt);
        var input = new SyntheticFraudDebtCase(caseKey, [fact], [evidence], requestedIds, temporal);

        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(input);
        CandidateSelectionResult selection = CandidateSelection.Select(input, analysis.Draft);
        FraudDebtDraft draft = selection.ScopedDraft;
        QuestionPlan fullPlan = QuestionPlanner.Plan(draft, [new QuestionTarget(personKey, role)],
            elementScope: selection.ScopedElementIds);
        PlannedQuestion[] selected = fullPlan.Questions.Take(12).ToArray();
        if (selected.Length == 0)
            throw new InvalidOperationException("RESEARCH_QUESTIONS_EMPTY_FOR_ROLE");
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(
            LegalSkillLayout.Resolve(legalSkillRoot).PublicKnowledgeRoot);
        var quote = new SourceReference(source.Id, revision, 0, source.Text.Length);
        var elements = draft.Elements.Select(element => ToStorageElement(element, draft, quote, catalog)).ToArray();
        var gaps = draft.Gaps.Select(gap => new AnalysisGapInput(Enum.Parse<GapCategory>(gap.Category), gap.Text)).ToArray();
        var candidates = draft.CandidateOffenses.Select(candidate => new CandidateOffenseInput(
            candidate.Offense,
            "unknown",
            EvidenceText(candidate.ElementIds, draft, FraudDebtAnalyzer.Supports),
            EvidenceText(candidate.ElementIds, draft, FraudDebtAnalyzer.Contradicts),
            draft.Elements.Where(element => candidate.ElementIds.Contains(element.ElementId) && element.RelatedFactIds.Count > 0)
                .Select(_ => quote).Distinct().ToArray())).ToArray();

        var sources = ResolveSources(draft, catalog);
        var batch = selected.Select(question => new QuestionRecord(
            QuestionId.New(), caseId, target, null, question.Text,
            question.Purpose + "；依據：" + question.Basis, [quote], DraftState.Draft)).ToArray();
        string[] questionIds = batch.Select(question => question.Id.Value.ToString("D")).ToArray();
        string inputSnapshot = JsonSerializer.Serialize(new
        {
            sourceRevision = revision,
            sourceText = source.Text,
            targetId = personKey,
            role,
            candidateIds = requestedIds,
            factElementIds = inputFactElementIds,
            evidenceElementIds = inputEvidenceElementIds
        }, JsonOptions);
        string inputDigest = Digest(inputSnapshot);
        string legalSourceDigest = ComputeSourceDigest(sources, temporal);
        string rawJson = JsonSerializer.Serialize(new { draft, sources, selection, questionIds }, JsonOptions);
        AnalysisRunRecord run = store.AddAnalysisRun(caseId, revision, CandidateRuleVersion, ModelVersion,
            inputDigest, legalSourceDigest, operationId: null, requiresHumanReview: true, rawJson,
            elements, gaps, candidates, recordedAt, generationKind: "OfflineResearch",
            completionStatus: AnalysisCompletionStatus.Incomplete);

        IReadOnlyList<QuestionRecord> saved = store.AcceptOfflineResearchQuestionBatch(caseId, revision, batch, inputDigest);
        for (int index = 0; index < saved.Count; index++)
        {
            PlannedQuestion question = selected[index];
            store.SaveQuestionMeta(caseId, saved[index].Id.Value, DraftState.Draft.ToString(), 1, null,
                question.ElementId, question.Purpose, string.Join(";", question.SourceIds),
                ArticleKeyForSource(question.SourceIds.FirstOrDefault(), catalog),
                AnalysisElementInput.UnresolvedLawVersionId, elementVerified: false, recordedAt);
        }
        store.MarkAnalysisRunComplete(caseId, run.RunId);
        run = run with { CompletionStatus = AnalysisCompletionStatus.Complete };
        return new OfflineLegalResearchResult(run, saved, sources, legalSourceDigest);
    }

    private static AnalysisElementInput ToStorageElement(
        ElementFinding element, FraudDebtDraft draft, SourceReference quote, PublicSourceCatalog catalog)
    {
        string offenses = string.Join("／", draft.CandidateOffenses
            .Where(candidate => candidate.ElementIds.Contains(element.ElementId))
            .Select(candidate => candidate.Offense));
        return new AnalysisElementInput(
            offenses.Length == 0 ? "離線法律研究" : offenses,
            element.Name,
            EvidenceText([element.ElementId], draft, FraudDebtAnalyzer.Supports, includeInsufficient: true),
            EvidenceText([element.ElementId], draft, FraudDebtAnalyzer.Contradicts),
            ElementStatus.Unknown,
            ElementInference.SourceMissing,
            element.RelatedFactIds.Count > 0 ? [quote] : [],
            FactIds: [],
            ArticleKey: ArticleKeyForSource(element.SourceIds.FirstOrDefault(), catalog),
            LawVersionId: AnalysisElementInput.UnresolvedLawVersionId,
            VerificationStatus: LegalVerificationStatus.LegalSourceUnverified);
    }

    private static string EvidenceText(
        IEnumerable<string> elementIds, FraudDebtDraft draft, string direction, bool includeInsufficient = false)
    {
        var ids = elementIds.ToHashSet(StringComparer.Ordinal);
        var relations = draft.EvidenceRelations.Where(relation => ids.Contains(relation.ElementId) &&
            (relation.Direction == direction || (includeInsufficient && relation.Direction == FraudDebtAnalyzer.Insufficient)));
        return string.Join("；", relations.Select(relation =>
            $"未驗證 {relation.Direction} {relation.EvidenceId}；{relation.AdmissibilityStatus}；{relation.ProbativeValueStatus}"));
    }

    private static string[] ValidateInputElements(IReadOnlyList<string> elementIds, HashSet<string> allowedIds)
    {
        string[] distinct = elementIds.Distinct(StringComparer.Ordinal).ToArray();
        if (distinct.Any(id => !allowedIds.Contains(id)))
            throw new InvalidOperationException("RESEARCH_FACT_ELEMENT_OUT_OF_SCOPE");
        return distinct;
    }

    private static IReadOnlyList<OfflineLegalResearchSource> ResolveSources(
        FraudDebtDraft draft, PublicSourceCatalog catalog)
    {
        return draft.Elements.SelectMany(element => element.SourceIds).Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal).Select(id =>
            {
                if (catalog.TryGet(id, out PublicSource source))
                    return new OfflineLegalResearchSource(id, true, source.Name, source.Url,
                        source.TextSha256, source.EventDateApplicability, IsVerified: false);
                return new OfflineLegalResearchSource(id, false, null, null, null, "NOT_VERIFIED", false);
            }).ToArray();
    }

    private static string ArticleKeyForSource(string? sourceId, PublicSourceCatalog catalog)
    {
        if (sourceId is null || !catalog.TryGet(sourceId, out PublicSource source))
            return AnalysisElementInput.UnspecifiedArticleKey;
        Match match = Regex.Match(source.Name,
            @"^(?<law>.+?)第(?<article>[0-9]+(?:-[0-9]+)?)條(?:第(?<paragraph>[0-9]+)項)?$",
            RegexOptions.CultureInvariant);
        if (!match.Success) return AnalysisElementInput.UnspecifiedArticleKey;
        string key = $"{match.Groups["law"].Value}#{match.Groups["article"].Value}";
        return match.Groups["paragraph"].Success ? $"{key}#{match.Groups["paragraph"].Value}" : key;
    }

    private static string ComputeSourceDigest(IEnumerable<OfflineLegalResearchSource> sources, TemporalContext temporal)
    {
        string canonical = string.Join("\n", sources.Select(source =>
            $"{source.Id}|{source.TextSha256 ?? "MISSING"}|{source.EventDateApplicability}|{source.IsVerified}"));
        string temporalKey = $"{temporal.EventAt?.ToString("O") ?? "UNKNOWN"}|{temporal.ProcedureAt?.ToString("O") ?? "UNKNOWN"}|{temporal.TemporalRuleStatus}";
        return Digest($"{canonical}\n{temporalKey}");
    }

    private static string Digest(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
