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
public sealed class OfflineLegalResearchApplication(ICaseStore store, ILegalSkillClient? legalSkillClient = null)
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
        PublicSourceCatalog catalog = legalSkillClient is null
            ? PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve(legalSkillRoot).PublicKnowledgeRoot)
            : LoadCatalogFromProvider();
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
        if (legalSkillClient is not null)
        {
            sources = VerifySourcesWithProvider(sources, catalog);
        }
        string inputDigest = Digest(source.Text);
        string legalSourceDigest = ComputeSourceDigest(sources);
        string rawJson = JsonSerializer.Serialize(new { draft, sources }, JsonOptions);
        var batch = selected.Select(question => new QuestionRecord(
            QuestionId.New(), caseId, target, null, question.Text,
            question.Purpose + "；依據：" + question.Basis, [quote], DraftState.Draft)).ToArray();
        var metas = batch.Select((savedQuestion, index) =>
        {
            PlannedQuestion question = selected[index];
            return new QuestionMetaWrite(savedQuestion.Id.Value, DraftState.Draft.ToString(), 1, null,
                question.ElementId, question.Purpose, string.Join(";", question.SourceIds),
                ArticleKeyForSource(question.SourceIds.FirstOrDefault(), catalog),
                AnalysisElementInput.UnresolvedLawVersionId, false, recordedAt);
        }).ToArray();
        // I-12：run＋操作＋問句批次＋meta 單一交易全有全無（CommitOfflineResearch）；
        // 任一步失敗整筆回滾，不留孤兒 run 或半套 meta，亦無需事後 Discard 操作。
        var (run, saved) = store.CommitOfflineResearch(caseId, revision, RuleVersion, ModelVersion,
            inputDigest, legalSourceDigest, rawJson, elements, gaps, candidates,
            "QuestionsGenerate", source.Text, null, null, RuleVersion, ModelVersion,
            batch, metas, recordedAt);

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

    // ADR-0013 Phase 3.6：provider 在場時 catalog 改由 MCP 取得（權威快照），
    // 不讀本機 legal-skill 目錄；Parse 沿用同一 integrity 驗證（fail closed）。
    private PublicSourceCatalog LoadCatalogFromProvider() =>
        PublicSourceCatalog.Parse(
            legalSkillClient!.PublicCatalogAsync().GetAwaiter().GetResult().GetRawText(),
            "provider:lst_public_catalog");

    // ADR-0013 Phase 3.5：provider 可用時以 VerifySource 交叉驗證快照來源文字；
    // Run 為既有同步 API，client 內部 await 均 ConfigureAwait(false)，阻塞等待不 deadlock。
    // provider 例外直接上拋：驗證在 CommitOfflineResearch 之前，失敗即整批不落庫（fail closed）。
    private IReadOnlyList<OfflineLegalResearchSource> VerifySourcesWithProvider(
        IReadOnlyList<OfflineLegalResearchSource> sources, PublicSourceCatalog catalog)
    {
        var verified = new List<OfflineLegalResearchSource>(sources.Count);
        foreach (OfflineLegalResearchSource source in sources)
        {
            if (!source.Found || legalSkillClient is null
                || !catalog.TryGet(source.Id, out PublicSource publicSource)
                || !TrySplitSourceId(source.Id, out string pcode, out string article))
            {
                verified.Add(source);
                continue;
            }

            JsonElement payload = legalSkillClient.VerifySourceAsync(
                source.Id, BuildVerifyResponse(publicSource, pcode, article)).GetAwaiter().GetResult();
            bool matches = payload.ValueKind == JsonValueKind.Object
                && payload.TryGetProperty("matches_catalog", out JsonElement flag)
                && flag.ValueKind == JsonValueKind.True;
            verified.Add(source with { IsVerified = matches });
        }

        return verified;
    }

    private static JsonElement BuildVerifyResponse(PublicSource source, string pcode, string article)
    {
        var response = new
        {
            success = true,
            cached = false,
            law = new { pcode, status = "現行法規" },
            source_url = source.Url,
            articles = new[] { new { number = article, content = source.Text } },
        };
        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(response));
        return document.RootElement.Clone();
    }

    private static bool TrySplitSourceId(string id, out string pcode, out string article)
    {
        int separator = id.IndexOf(':');
        pcode = separator > 0 ? id[..separator] : string.Empty;
        article = separator >= 0 && separator + 1 < id.Length ? id[(separator + 1)..] : string.Empty;
        return pcode.Length > 0 && article.Length > 0;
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
