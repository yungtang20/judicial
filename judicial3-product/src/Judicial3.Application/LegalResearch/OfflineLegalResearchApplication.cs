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

/// <summary>正式產品的離線詐欺／債務研究用例；不接觸 AI Provider 或網路。</summary>
public sealed class OfflineLegalResearchApplication(ICaseStore store)
{
    public const string RuleVersion = "offline-legal-research-v1";
    public const string ModelVersion = "none-deterministic";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private static readonly string[] CandidateIds = ["FRAUD_TAKING", "FRAUD_BENEFIT", "CIVIL_DELAY"];
    private static readonly string[] InputElementIds =
        ["FRAUD_DECEPTION", "FRAUD_DISPOSITION", "CIVIL_OBLIGATION", "CIVIL_NON_PERFORMANCE"];

    public OfflineLegalResearchResult Run(
        CaseId caseId, long revision, ParticipantId target, DateTimeOffset recordedAt, string? legalSkillRoot = null)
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
        var fact = new SyntheticFact("F1", personKey, source.Text, InputElementIds);
        var evidence = new SyntheticEvidence("E1", "案件來源（呼叫端未驗證主張）", ["F1"],
            InputElementIds.ToDictionary(id => id, _ => FraudDebtAnalyzer.Uncertain, StringComparer.Ordinal));

        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase(caseKey, [fact], [evidence]));
        FraudDebtDraft draft = Narrow(analysis.Draft);
        QuestionPlan fullPlan = QuestionPlanner.Plan(analysis.Draft, [new QuestionTarget(personKey, role)]);
        var allowedElementIds = FraudDebtCatalog.All.Select(element => element.Id).ToHashSet(StringComparer.Ordinal);
        PlannedQuestion[] selected = fullPlan.Questions
            .Where(question => allowedElementIds.Contains(question.ElementId)).Take(12).ToArray();
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(
            LegalSkillLayout.Resolve(legalSkillRoot).PublicKnowledgeRoot);
        var quote = new SourceReference(source.Id, revision, 0, source.Text.Length);
        var elements = draft.Elements.Select(element => ToStorageElement(element, draft, quote, catalog)).ToArray();
        var gaps = draft.Gaps.Select(gap => new AnalysisGapInput(Enum.Parse<GapCategory>(gap.Category), gap.Text)).ToArray();
        var candidates = draft.CandidateOffenses.Select(candidate => new CandidateOffenseInput(
            candidate.Offense,
            "unknown",
            EvidenceText(candidate.ElementIds, draft, FraudDebtAnalyzer.Supported),
            EvidenceText(candidate.ElementIds, draft, FraudDebtAnalyzer.Opposed),
            draft.Elements.Where(element => candidate.ElementIds.Contains(element.ElementId) && element.RelatedFactIds.Count > 0)
                .Select(_ => quote).Distinct().ToArray())).ToArray();

        var sources = ResolveSources(draft, catalog);
        string inputDigest = Digest(source.Text);
        string legalSourceDigest = ComputeSourceDigest(sources);
        string rawJson = JsonSerializer.Serialize(new { draft, sources }, JsonOptions);
        AnalysisRunRecord run = store.AddAnalysisRun(caseId, revision, RuleVersion, ModelVersion,
            inputDigest, legalSourceDigest, operationId: null, requiresHumanReview: true, rawJson,
            elements, gaps, candidates, recordedAt);

        (string operationId, string operationDigest) = store.BeginAiOperation(caseId, revision,
            "QuestionsGenerate", source.Text, answerStateDigest: null, evidenceDigest: null,
            legalSourceDigest, RuleVersion, ModelVersion, recordedAt);
        var batch = selected.Select(question => new QuestionRecord(
            QuestionId.New(), caseId, target, null, question.Text,
            question.Purpose + "；依據：" + question.Basis, [quote], DraftState.Draft)).ToArray();
        IReadOnlyList<QuestionRecord> saved;
        try
        {
            saved = store.AcceptAiQuestionBatch(caseId, revision, batch, operationId, operationDigest);
        }
        catch (Exception error)
        {
            try { store.TryDiscardPendingAiOperation(operationId, "OFFLINE_RESEARCH_QUESTIONS_FAILED"); }
            catch (Exception discardError)
            {
                throw new AggregateException("離線問句保存失敗，且操作狀態無法確認。", error, discardError);
            }
            throw;
        }
        // I-12：中繼資料整批單一交易寫入，任一筆失敗整批回滾，不留半套 meta。
        // 殘留窗口：run 與問句批次先前已各自交易落庫；meta 失敗不回滾前段（見 INVARIANT_REGISTRY I-12），
        // 但 meta 為 upsert 冪等，可在錯誤訊息指引下以相同參數補寫。
        try
        {
            store.SaveQuestionMetaBatch(caseId, saved.Select((savedQuestion, index) =>
            {
                PlannedQuestion question = selected[index];
                return new QuestionMetaWrite(savedQuestion.Id.Value, DraftState.Draft.ToString(), 1, null,
                    question.ElementId, question.Purpose, string.Join(";", question.SourceIds),
                    ArticleKeyForSource(question.SourceIds.FirstOrDefault(), catalog),
                    AnalysisElementInput.UnresolvedLawVersionId, false, recordedAt);
            }).ToArray());
        }
        catch (Exception error)
        {
            throw new InvalidOperationException(
                "離線研究問句中繼資料寫入失敗：analysis run 與問句已落庫（各自單一交易），meta 未寫入；" +
                "meta 為 upsert，以相同參數呼叫 SaveQuestionMetaBatch 可安全補寫。", error);
        }

        return new OfflineLegalResearchResult(run, saved, sources, legalSourceDigest);
    }

    private static FraudDebtDraft Narrow(FraudDebtDraft draft)
    {
        var elementIds = FraudDebtCatalog.All.Select(element => element.Id).ToHashSet(StringComparer.Ordinal);
        return draft with
        {
            Elements = draft.Elements.Where(element => elementIds.Contains(element.ElementId)).ToArray(),
            EvidenceRelations = draft.EvidenceRelations.Where(relation => elementIds.Contains(relation.ElementId)).ToArray(),
            Gaps = draft.Gaps.Where(gap => gap.ElementIds.Any(elementIds.Contains)).ToArray(),
            CandidateOffenses = draft.CandidateOffenses.Where(candidate => CandidateIds.Contains(candidate.CandidateId)).ToArray()
        };
    }

    private static AnalysisElementInput ToStorageElement(
        ElementFinding element, FraudDebtDraft draft, SourceReference quote, PublicSourceCatalog catalog)
    {
        string offenses = string.Join("／", draft.CandidateOffenses
            .Where(candidate => candidate.ElementIds.Contains(element.ElementId))
            .Select(candidate => candidate.Offense));
        return new AnalysisElementInput(
            offenses.Length == 0 ? "詐欺／債務研究" : offenses,
            element.Name,
            EvidenceText([element.ElementId], draft, FraudDebtAnalyzer.Supported, includeUncertain: true),
            EvidenceText([element.ElementId], draft, FraudDebtAnalyzer.Opposed),
            ElementStatus.Unknown,
            ElementInference.SourceMissing,
            element.RelatedFactIds.Count > 0 ? [quote] : [],
            FactIds: [],
            ArticleKey: ArticleKeyForSource(element.SourceIds.FirstOrDefault(), catalog),
            LawVersionId: AnalysisElementInput.UnresolvedLawVersionId,
            VerificationStatus: LegalVerificationStatus.LegalSourceUnverified);
    }

    private static string EvidenceText(
        IEnumerable<string> elementIds, FraudDebtDraft draft, string direction, bool includeUncertain = false)
    {
        var ids = elementIds.ToHashSet(StringComparer.Ordinal);
        var relations = draft.EvidenceRelations.Where(relation => ids.Contains(relation.ElementId) &&
            (relation.Direction == direction || (includeUncertain && relation.Direction == FraudDebtAnalyzer.Uncertain)));
        return string.Join("；", relations.Select(relation =>
            $"未驗證 {relation.Direction} {relation.EvidenceId}"));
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

    private static string ComputeSourceDigest(IEnumerable<OfflineLegalResearchSource> sources)
    {
        string canonical = string.Join("\n", sources.Select(source =>
            $"{source.Id}|{source.TextSha256 ?? "MISSING"}|{source.EventDateApplicability}|{source.IsVerified}"));
        return Digest(canonical);
    }

    private static string Digest(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
