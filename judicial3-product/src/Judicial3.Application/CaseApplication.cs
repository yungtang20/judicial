using System.Globalization;
using System.Security.Cryptography;
using Judicial3.Application.FollowUp;
using Judicial3.Application.LegalResearch;
using Judicial3.Domain;
using Judicial3.Legal;

namespace Judicial3.Application;

public sealed record CaseSummary(CaseId Id, string InitialName, long Revision);

/// <summary>問句中繼資料批量寫入的一筆（I-12：整批單一交易，取代逐筆交易）。</summary>
public sealed record QuestionMetaWrite(Guid QuestionId, string Status, int Round, int? FollowUpRound,
    string? Element, string? FactToAscertain, string? LegalBasis, string? ArticleKey, string? LawVersionId,
    bool ElementVerified, DateTimeOffset RecordedAt);

public interface ICaseStore
{
    void CreateCase(CaseId id, string initialName);
    IReadOnlyList<CaseSummary> ListCases();
    void RenameCase(CaseId id, string newName);
    IReadOnlyList<(string Name, DateTimeOffset RecordedAt)> ReadCaseNameHistory(CaseId id);
    SourceRecord AppendSource(CaseId id, long expectedRevision, string content, DateTimeOffset recordedAt);
    IReadOnlyList<SourceRecord> ReadSources(CaseId id);
    DateTimeOffset? GetCaseLastSourceRecordedAt(CaseId id);
    AnalysisDraft AddAnalysisDraft(CaseId id, string content, long sourceRevision);
    void ReviewAnalysis(CaseId id, Guid draftId, bool approve);
    IReadOnlyList<AnalysisDraft> ReadAnalysisDrafts(CaseId id);
    AnalysisRunRecord AddAnalysisRun(
        CaseId id, long sourceRevision, string ruleVersion, string modelVersion, string inputDigest,
        string? legalSourceDigest, string? operationId, bool requiresHumanReview, string rawJson,
        IReadOnlyList<AnalysisElementInput> elements, IReadOnlyList<AnalysisGapInput> gaps, DateTimeOffset recordedAt);
    AnalysisRunRecord AddAnalysisRun(
        CaseId id, long sourceRevision, string ruleVersion, string modelVersion, string inputDigest,
        string? legalSourceDigest, string? operationId, bool requiresHumanReview, string rawJson,
        IReadOnlyList<AnalysisElementInput> elements, IReadOnlyList<AnalysisGapInput> gaps,
        IReadOnlyList<CandidateOffenseInput> candidates, DateTimeOffset recordedAt);
    IReadOnlyList<AnalysisRunView> ListAnalysisRuns(CaseId id);
    string VerifySourceQuote(CaseId id, SourceId sourceId, long revision, int start, int length);
    Participant AddParticipant(CaseId id, string name, ParticipantRole role, IReadOnlyList<string> aliases);
    IReadOnlyList<Participant> ListParticipants(CaseId id);
    RoleAssignmentRecord AddRoleAssignment(CaseId id, Guid participantId, string roleCode, DateTimeOffset effectiveFrom,
        string basisKind, string basisRef, DateTimeOffset? effectiveTo = null, string? note = null, string? supersedesId = null);
    IReadOnlyList<RoleAssignmentRecord> ListRoleAssignments(CaseId id, Guid? participantId = null);
    IReadOnlyList<RoleAssignmentRecord> ListEffectiveRoleAssignments(CaseId id, Guid participantId, DateTimeOffset at);
    FactRecord AddFact(CaseId id, string text, FactConfidence confidence, IReadOnlyList<SourceReference> sources);
    FactRecord AddFact(CaseId id, string text, FactConfidence confidence, FactKind kind, IReadOnlyList<SourceReference> sources);
    IReadOnlyList<FactRecord> ListFacts(CaseId id);
    QuestionRecord AddQuestion(CaseId id, ParticipantId target, ParticipantId? createdBy, string text, string purpose, IReadOnlyList<SourceReference> sources);
    void ReviewQuestion(CaseId id, QuestionId questionId, bool approve);
    IReadOnlyList<QuestionRecord> ListQuestions(CaseId id);
    AnswerRecord RecordAnswer(CaseId id, QuestionId questionId, string text, DateTimeOffset recordedAt, ParticipantId? respondentId = null);
    IReadOnlyList<AnswerRecord> ListAnswers(CaseId id);
    Brief AddBrief(CaseId id, DocumentSlot slot, long sourceRevision, IReadOnlyList<BriefSection> sections);
    void ReviewBrief(CaseId id, BriefId briefId, DraftState state);
    IReadOnlyList<Brief> ListBriefs(CaseId id);
    DocumentVersion AddDocumentVersion(CaseId id, DocumentSlot slot, string fileName, string sha256, long bytes);
    void ActivateDocumentVersion(CaseId id, DocumentVersionId versionId);
    IReadOnlyList<DocumentVersion> ListDocumentVersions(CaseId id);
    string BackupSqliteToNewFile(string destinationPath);
    IReadOnlyList<SystemSetting> ListSystemSettings();
    SystemSetting GetSystemSetting(string key);
    void SetSystemSetting(string key, string value);
    CandidateOffense AddCandidateOffense(CaseId id, string runId, long sourceRevision, string inputDigest,
        string offense, string? status, string? reasonsFor, string? reasonsAgainst,
        IReadOnlyList<SourceReference> sources, DateTimeOffset recordedAt);
    CandidateOffense DecideCandidateOffense(CaseId id, Guid candidateId, OffenseDisposition decision,
        string decidedBy, string reason, DateTimeOffset decidedAt);
    IReadOnlyList<CandidateOffense> ListCandidateOffenses(CaseId id);
    IReadOnlyList<CandidateOffenseDecision> ListCandidateOffenseHistory(CaseId id);
    ReporterClaimedOffense AddReporterClaimedOffense(CaseId id, ParticipantId participantId, string offenseText,
        SourceReference source, DateTimeOffset recordedAt);
    IReadOnlyList<ReporterClaimedOffense> ListReporterClaimedOffenses(CaseId id);
    (string OperationId, string InputDigest) BeginAiOperation(
        CaseId id, long sourceRevision, string kind, string inputSnapshot,
        string? answerStateDigest, string? evidenceDigest, string? legalSourceDigest,
        string ruleVersion, string modelVersion, DateTimeOffset recordedAt);
    void CompleteAiOperation(string operationId, string inputDigest, string acceptedArtifactKind, string acceptedArtifactId, DateTimeOffset completedAt);
    void DiscardAiOperation(string operationId, string reason, string status = "Discarded");
    bool TryDiscardPendingAiOperation(string operationId, string reason, string status = "Discarded");
    QuestionRecord AddOpeningQuestion(CaseId id, ParticipantId target, string text, string purpose, IReadOnlyList<SourceReference> sources, DateTimeOffset recordedAt, ParticipantId? createdBy = null);
    QuestionTraceRecord MarkQuestionAsked(CaseId id, QuestionId questionId, DateTimeOffset askedAt, ParticipantId? expectedTarget = null);
    IReadOnlyList<QuestionTraceRecord> ListQuestionTraces(CaseId id);
    IReadOnlyList<QuestionRecord> AcceptAiQuestionBatch(CaseId id, long revision, IReadOnlyList<QuestionRecord> questions, string operationId, string inputDigest);
    (AnalysisRunRecord Run, IReadOnlyList<QuestionRecord> Questions) CommitOfflineResearch(
        CaseId caseId, long sourceRevision, string ruleVersion, string modelVersion,
        string inputDigest, string? legalSourceDigest, string rawJson,
        IReadOnlyList<AnalysisElementInput> elements, IReadOnlyList<AnalysisGapInput> gaps,
        IReadOnlyList<CandidateOffenseInput> candidates,
        string operationKind, string operationSnapshot, string? operationAnswerStateDigest,
        string? operationEvidenceDigest, string operationRuleVersion, string operationModelVersion,
        IReadOnlyList<QuestionRecord> questions, IReadOnlyList<QuestionMetaWrite> metas,
        DateTimeOffset recordedAt);
    void SaveQuestionMeta(CaseId caseId, Guid questionId, string status, int round, int? followUpRound,
        string? element, string? factToAscertain, string? legalBasis, string? articleKey, string? lawVersionId,
        bool elementVerified, DateTimeOffset recordedAt);
    void SaveQuestionMetaBatch(CaseId caseId, IReadOnlyList<QuestionMetaWrite> entries);
    IReadOnlyDictionary<string, (string Status, int Round, int? FollowUpRound, string? Element, string? FactToAscertain,
        string? LegalBasis, string? ArticleKey, string? LawVersionId, bool ElementVerified)> ReadAllQuestionMeta(CaseId caseId);
    FollowUpSessionRecord? ReadFollowUpSession(CaseId caseId);
    IReadOnlyList<FollowUpElementRecord> ReadFollowUpElements(CaseId caseId);
    IReadOnlyList<FollowUpDraftRecord> ReadFollowUpDrafts(CaseId caseId);
    IReadOnlyList<FollowUpAnswerRecord> ReadFollowUpAnswers(CaseId caseId);
    IReadOnlyList<FollowUpEventRecord> ReadFollowUpEvents(CaseId caseId);
    void CommitFollowUpStart(CaseId caseId, FollowUpSessionRecord session, IReadOnlyList<FollowUpElementRecord> elements,
        IReadOnlyList<FollowUpDraftRecord> drafts, IReadOnlyList<FollowUpEventWrite> events);
    void CommitFollowUpDecision(CaseId caseId, FollowUpSessionRecord session, FollowUpAnswerRecord answer,
        IReadOnlyList<FollowUpDraftRecord> drafts, IReadOnlyList<FollowUpEventWrite> events);
    void CommitFollowUpReview(CaseId caseId, Guid questionId, string disposition, string text, FollowUpEventWrite reviewEvent);
    void CommitFollowUpEnd(CaseId caseId, FollowUpSessionRecord session, FollowUpEventWrite endEvent);

    IssueRecord AddIssue(
        CaseId id, Guid? runId, IssueKind kind, string text, DateTimeOffset createdAt,
        IReadOnlyList<Guid> elementIds, IReadOnlyList<string> candidateOffenseIds,
        IReadOnlyList<SourceReference> basisQuotes);
    void UpdateIssueStatus(
        CaseId id, IssueId issueId, IssueStatus newStatus,
        string basis, string recordedBy, DateTimeOffset recordedAt);
    void ConfirmIssue(
        CaseId id, IssueId issueId, string confirmedBy, DateTimeOffset confirmedAt,
        IssueId? supersededBy = null);
    GapRecord AddGap(
        CaseId id, Guid? runId, GapCategory category, string text, DateTimeOffset createdAt,
        IReadOnlyList<IssueId> issueIds, IReadOnlyList<Guid> elementIds);
    void UpdateGapStatus(
        CaseId id, GapId gapId, GapStatus newStatus,
        string basis, string recordedBy, DateTimeOffset recordedAt);
    void RecordEvidenceEvent(EvidenceEventRecord record, IReadOnlyList<EvidenceRunImpact> runImpacts, IReadOnlyList<Guid> questionIds);
    IReadOnlyList<EvidenceEventView> ListEvidenceEvents(CaseId id);
    IReadOnlyList<IssueRecord> ListIssues(CaseId id);
    IReadOnlyList<GapRecord> ListGaps(CaseId id);
}

public interface ICaseStoreFactory
{
    ICaseStore CreateNew(string databasePath);
    ICaseStore OpenExisting(string databasePath);
}

public sealed class CaseApplication(ICaseStore store, ICaseStoreFactory factory, string databasePath, ILegalSkillClient? legalSkillClient = null)
{
    private const string DatabaseFileName = "development.sqlite3";
    private readonly FollowUpApplication followUps = new(store);
    private readonly OfflineLegalResearchApplication offlineResearch = new(store, legalSkillClient);
    private readonly ProviderResearchApplication providerResearch = new(store, legalSkillClient);
    private readonly EvidenceApplication evidenceEvents = new(store);

    public static CaseApplication OpenOrCreate(ICaseStoreFactory factory, string dataDirectory, ILegalSkillClient? legalSkillClient = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Directory.CreateDirectory(dataDirectory);
        string path = DatabasePathFor(dataDirectory);
        ICaseStore store = File.Exists(path) ? factory.OpenExisting(path) : factory.CreateNew(path);
        return new CaseApplication(store, factory, path, legalSkillClient);
    }

    public static string DatabasePathFor(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        return Path.Combine(dataDirectory, DatabaseFileName);
    }

    public string DatabasePath { get; } = databasePath;

    public string DataDirectory { get; } = Path.GetDirectoryName(databasePath) ?? databasePath;

    public string BackupSqliteToNewFile(string destinationPath) => store.BackupSqliteToNewFile(destinationPath);

    public void VerifyExistingDatabase(string databasePath) => factory.OpenExisting(databasePath);

    public string RestoreBackupToNewDirectory(string backupPath, string targetDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetDirectory);
        string backup = Path.GetFullPath(backupPath);
        string target = Path.GetFullPath(targetDirectory);
        if (!File.Exists(backup)) throw new FileNotFoundException("Case backup file not found.", backup);
        if (string.Equals(target, DataDirectory, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Restore destination must not be the current data directory; specify another empty directory.");
        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
            throw new InvalidOperationException("Restore destination directory must be empty.");
        Directory.CreateDirectory(target);
        string restoredDb = DatabasePathFor(target);
        // I-06：先複製到暫存檔名、完成後以 rename 換入正式名；COPY 中途被殺只留暫存檔，
        // 不會留下半成品 development.sqlite3。驗證失敗連同 -wal/-shm/-journal 一併清理，
        // 避免殘檔使目標目錄永久非空而無法再還原。
        string tempDb = restoredDb + ".restore-tmp";
        File.Copy(backup, tempDb, overwrite: true);
        File.Move(tempDb, restoredDb, overwrite: true);
        try
        {
            VerifyExistingDatabase(restoredDb);
        }
        catch
        {
            foreach (string candidate in new[] { tempDb, restoredDb, restoredDb + "-wal", restoredDb + "-shm", restoredDb + "-journal" })
                if (File.Exists(candidate)) File.Delete(candidate);
            throw;
        }
        return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(restoredDb)));
    }

    public CaseSummary CreateCase(DateTimeOffset now, string? name = null)
    {
        var id = CaseId.New();
        string initialName = name ?? now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        store.CreateCase(id, initialName);
        return new CaseSummary(id, initialName, 0);
    }

    public IReadOnlyList<CaseSummary> ListCases() => store.ListCases();
    public void RenameCase(CaseId id, string newName) => store.RenameCase(id, newName);
    public IReadOnlyList<(string Name, DateTimeOffset RecordedAt)> ReadCaseNameHistory(CaseId id) => store.ReadCaseNameHistory(id);
    public IReadOnlyList<SourceRecord> ReadSources(CaseId id) => store.ReadSources(id);
    public DateTimeOffset? GetCaseLastSourceRecordedAt(CaseId id) => store.GetCaseLastSourceRecordedAt(id);
    public SourceRecord AppendSource(CaseId id, long expectedRevision, string content, DateTimeOffset now) => store.AppendSource(id, expectedRevision, content, now);
    public IReadOnlyList<AnalysisDraft> ReadAnalysisDrafts(CaseId id) => store.ReadAnalysisDrafts(id);
    public AnalysisDraft AddAnalysisDraft(CaseId id, string content, long sourceRevision) => store.AddAnalysisDraft(id, content, sourceRevision);
    public void ReviewAnalysis(CaseId id, Guid draftId, bool approve) => store.ReviewAnalysis(id, draftId, approve);
    public AnalysisRunRecord AddAnalysisRun(
        CaseId id, long sourceRevision, string ruleVersion, string modelVersion, string inputDigest,
        string? legalSourceDigest, string? operationId, bool requiresHumanReview, string rawJson,
        IReadOnlyList<AnalysisElementInput> elements, IReadOnlyList<AnalysisGapInput> gaps, DateTimeOffset recordedAt) =>
        store.AddAnalysisRun(id, sourceRevision, ruleVersion, modelVersion, inputDigest, legalSourceDigest, operationId, requiresHumanReview, rawJson, elements, gaps, recordedAt);
    public AnalysisRunRecord AddAnalysisRun(
        CaseId id, long sourceRevision, string ruleVersion, string modelVersion, string inputDigest,
        string? legalSourceDigest, string? operationId, bool requiresHumanReview, string rawJson,
        IReadOnlyList<AnalysisElementInput> elements, IReadOnlyList<AnalysisGapInput> gaps,
        IReadOnlyList<CandidateOffenseInput> candidates, DateTimeOffset recordedAt) =>
        store.AddAnalysisRun(id, sourceRevision, ruleVersion, modelVersion, inputDigest, legalSourceDigest, operationId, requiresHumanReview, rawJson, elements, gaps, candidates, recordedAt);
    public IReadOnlyList<AnalysisRunView> ListAnalysisRuns(CaseId id) => store.ListAnalysisRuns(id);
    public string VerifySourceQuote(CaseId id, SourceId sourceId, long revision, int start, int length) => store.VerifySourceQuote(id, sourceId, revision, start, length);
    public Participant AddParticipant(CaseId id, string name, ParticipantRole role, IReadOnlyList<string> aliases) => store.AddParticipant(id, name, role, aliases);
    public IReadOnlyList<Participant> ListParticipants(CaseId id) => store.ListParticipants(id);
    public RoleAssignmentRecord AddRoleAssignment(CaseId id, Guid participantId, string roleCode, DateTimeOffset effectiveFrom,
        string basisKind, string basisRef, DateTimeOffset? effectiveTo = null, string? note = null, string? supersedesId = null) =>
        store.AddRoleAssignment(id, participantId, roleCode, effectiveFrom, basisKind, basisRef, effectiveTo, note, supersedesId);
    public IReadOnlyList<RoleAssignmentRecord> ListRoleAssignments(CaseId id, Guid? participantId = null) => store.ListRoleAssignments(id, participantId);
    public IReadOnlyList<RoleAssignmentRecord> ListEffectiveRoleAssignments(CaseId id, Guid participantId, DateTimeOffset at) => store.ListEffectiveRoleAssignments(id, participantId, at);
    public FactRecord AddFact(CaseId id, string text, FactConfidence confidence, IReadOnlyList<SourceReference> sources) => store.AddFact(id, text, confidence, sources);
    public FactRecord AddFact(CaseId id, string text, FactConfidence confidence, FactKind kind, IReadOnlyList<SourceReference> sources) => store.AddFact(id, text, confidence, kind, sources);
    public IReadOnlyList<FactRecord> ListFacts(CaseId id) => store.ListFacts(id);
    public QuestionRecord AddQuestion(CaseId id, ParticipantId target, ParticipantId? createdBy, string text, string purpose, IReadOnlyList<SourceReference> sources) => store.AddQuestion(id, target, createdBy, text, purpose, sources);
    public void ReviewQuestion(CaseId id, QuestionId questionId, bool approve) => store.ReviewQuestion(id, questionId, approve);
    public IReadOnlyList<QuestionRecord> ListQuestions(CaseId id) => store.ListQuestions(id);
    public AnswerRecord RecordAnswer(CaseId id, QuestionId questionId, string text, DateTimeOffset recordedAt, ParticipantId? respondentId = null) => store.RecordAnswer(id, questionId, text, recordedAt, respondentId);
    public IReadOnlyList<AnswerRecord> ListAnswers(CaseId id) => store.ListAnswers(id);
    public Brief AddBrief(CaseId id, DocumentSlot slot, long sourceRevision, IReadOnlyList<BriefSection> sections) => store.AddBrief(id, slot, sourceRevision, sections);
    public void ReviewBrief(CaseId id, BriefId briefId, DraftState state) => store.ReviewBrief(id, briefId, state);
    public IReadOnlyList<Brief> ListBriefs(CaseId id) => store.ListBriefs(id);
    public DocumentVersion AddDocumentVersion(CaseId id, DocumentSlot slot, string fileName, string sha256, long bytes) => store.AddDocumentVersion(id, slot, fileName, sha256, bytes);
    public void ActivateDocumentVersion(CaseId id, DocumentVersionId versionId) => store.ActivateDocumentVersion(id, versionId);
    public IReadOnlyList<DocumentVersion> ListDocumentVersions(CaseId id) => store.ListDocumentVersions(id);
    public IReadOnlyList<SystemSetting> ListSystemSettings() => store.ListSystemSettings();
    public SystemSetting GetSystemSetting(string key) => store.GetSystemSetting(key);
    public void SetSystemSetting(string key, string value) => store.SetSystemSetting(key, value);
    public CandidateOffense AddCandidateOffense(CaseId id, string runId, long sourceRevision, string inputDigest,
        string offense, string? status, string? reasonsFor, string? reasonsAgainst,
        IReadOnlyList<SourceReference> sources, DateTimeOffset recordedAt) =>
        store.AddCandidateOffense(id, runId, sourceRevision, inputDigest, offense, status, reasonsFor, reasonsAgainst, sources, recordedAt);
    public CandidateOffense DecideCandidateOffense(CaseId id, Guid candidateId, OffenseDisposition decision,
        string decidedBy, string reason, DateTimeOffset decidedAt) =>
        store.DecideCandidateOffense(id, candidateId, decision, decidedBy, reason, decidedAt);
    public IReadOnlyList<CandidateOffense> ListCandidateOffenses(CaseId id) => store.ListCandidateOffenses(id);
    public IReadOnlyList<CandidateOffenseDecision> ListCandidateOffenseHistory(CaseId id) => store.ListCandidateOffenseHistory(id);
    public ReporterClaimedOffense AddReporterClaimedOffense(CaseId id, ParticipantId participantId, string offenseText,
        SourceReference source, DateTimeOffset recordedAt) => store.AddReporterClaimedOffense(id, participantId, offenseText, source, recordedAt);
    public IReadOnlyList<ReporterClaimedOffense> ListReporterClaimedOffenses(CaseId id) => store.ListReporterClaimedOffenses(id);
    public (string OperationId, string InputDigest) BeginAiOperation(
        CaseId id, long sourceRevision, string kind, string inputSnapshot,
        string? answerStateDigest, string? evidenceDigest, string? legalSourceDigest,
        string ruleVersion, string modelVersion, DateTimeOffset recordedAt) =>
        store.BeginAiOperation(id, sourceRevision, kind, inputSnapshot, answerStateDigest, evidenceDigest, legalSourceDigest, ruleVersion, modelVersion, recordedAt);
    public void CompleteAiOperation(string operationId, string inputDigest, string acceptedArtifactKind, string acceptedArtifactId, DateTimeOffset completedAt) => store.CompleteAiOperation(operationId, inputDigest, acceptedArtifactKind, acceptedArtifactId, completedAt);
    public void DiscardAiOperation(string operationId, string reason, string status = "Discarded") => store.DiscardAiOperation(operationId, reason, status);
    public bool TryDiscardPendingAiOperation(string operationId, string reason, string status = "Discarded") => store.TryDiscardPendingAiOperation(operationId, reason, status);
    public QuestionRecord AddOpeningQuestion(CaseId id, ParticipantId target, string text, string purpose, IReadOnlyList<SourceReference> sources, DateTimeOffset recordedAt, ParticipantId? createdBy = null) => store.AddOpeningQuestion(id, target, text, purpose, sources, recordedAt, createdBy);
    public QuestionTraceRecord MarkQuestionAsked(CaseId id, QuestionId questionId, DateTimeOffset askedAt, ParticipantId? expectedTarget = null) => store.MarkQuestionAsked(id, questionId, askedAt, expectedTarget);
    public IReadOnlyList<QuestionTraceRecord> ListQuestionTraces(CaseId id) => store.ListQuestionTraces(id);
    public IReadOnlyList<QuestionRecord> AcceptAiQuestionBatch(CaseId id, long revision, IReadOnlyList<QuestionRecord> questions, string operationId, string inputDigest) => store.AcceptAiQuestionBatch(id, revision, questions, operationId, inputDigest);
    public (AnalysisRunRecord Run, IReadOnlyList<QuestionRecord> Questions) CommitOfflineResearch(
        CaseId caseId, long sourceRevision, string ruleVersion, string modelVersion,
        string inputDigest, string? legalSourceDigest, string rawJson,
        IReadOnlyList<AnalysisElementInput> elements, IReadOnlyList<AnalysisGapInput> gaps,
        IReadOnlyList<CandidateOffenseInput> candidates,
        string operationKind, string operationSnapshot, string? operationAnswerStateDigest,
        string? operationEvidenceDigest, string operationRuleVersion, string operationModelVersion,
        IReadOnlyList<QuestionRecord> questions, IReadOnlyList<QuestionMetaWrite> metas,
        DateTimeOffset recordedAt) => store.CommitOfflineResearch(caseId, sourceRevision, ruleVersion, modelVersion,
        inputDigest, legalSourceDigest, rawJson, elements, gaps, candidates, operationKind, operationSnapshot,
        operationAnswerStateDigest, operationEvidenceDigest, operationRuleVersion, operationModelVersion,
        questions, metas, recordedAt);
    public void SaveQuestionMeta(CaseId caseId, Guid questionId, string status, int round, int? followUpRound,
        string? element, string? factToAscertain, string? legalBasis, string? articleKey, string? lawVersionId,
        bool elementVerified, DateTimeOffset recordedAt) =>
        store.SaveQuestionMeta(caseId, questionId, status, round, followUpRound, element, factToAscertain, legalBasis, articleKey, lawVersionId, elementVerified, recordedAt);
    public void SaveQuestionMetaBatch(CaseId caseId, IReadOnlyList<QuestionMetaWrite> entries) =>
        store.SaveQuestionMetaBatch(caseId, entries);
    public IReadOnlyDictionary<string, (string Status, int Round, int? FollowUpRound, string? Element, string? FactToAscertain,
        string? LegalBasis, string? ArticleKey, string? LawVersionId, bool ElementVerified)> ReadAllQuestionMeta(CaseId caseId) =>
        store.ReadAllQuestionMeta(caseId);

    public OfflineLegalResearchResult RunOfflineResearch(
        CaseId caseId, long revision, ParticipantId target, DateTimeOffset recordedAt) =>
        offlineResearch.Run(caseId, revision, target, recordedAt);

    public ProviderAnalyzeResult AnalyzeWithProvider(CaseId caseId, long revision, ParticipantId target) =>
        providerResearch.Analyze(caseId, revision, target);

    public ProviderReplayResult ReplayWithProvider(CaseId caseId, long revision, ParticipantId target) =>
        providerResearch.Replay(caseId, revision, target);

    public ProviderLawLookupResult LawLookupWithProvider(string pcode, string? article, string? snapshotPath) =>
        providerResearch.LawLookup(pcode, article, snapshotPath);

    public FollowUpSessionView? ReadFollowUp(CaseId caseId) => followUps.Read(caseId);

    public FollowUpSessionView StartFollowUp(CaseId caseId, Guid targetId, Guid runId,
        int? maxFollowUpRounds, int? maxQuestionsPerRound, DateTimeOffset now) =>
        followUps.Start(caseId, targetId, runId, maxFollowUpRounds, maxQuestionsPerRound, now);

    public FollowUpDecisionView AnswerFollowUp(CaseId caseId, Guid questionId, string answerText, DateTimeOffset now) =>
        followUps.Answer(caseId, questionId, answerText, now);

    public FollowUpSessionView ReviewFollowUp(CaseId caseId, Guid questionId, string action, string? newText, string reviewer, DateTimeOffset now) =>
        followUps.Review(caseId, questionId, action, newText, reviewer, now);

    public FollowUpSessionView EndFollowUp(CaseId caseId, string reviewer, DateTimeOffset now) =>
        followUps.End(caseId, reviewer, now);

    public IssueRecord AddIssue(
        CaseId id, Guid? runId, Judicial3.Domain.IssueKind kind, string text, DateTimeOffset createdAt,
        IReadOnlyList<Guid> elementIds, IReadOnlyList<string> candidateOffenseIds,
        IReadOnlyList<Judicial3.Domain.SourceReference> basisQuotes) =>
        store.AddIssue(id, runId, kind, text, createdAt, elementIds, candidateOffenseIds, basisQuotes);

    public void UpdateIssueStatus(
        CaseId id, Judicial3.Domain.IssueId issueId, Judicial3.Domain.IssueStatus newStatus,
        string basis, string recordedBy, DateTimeOffset recordedAt) =>
        store.UpdateIssueStatus(id, issueId, newStatus, basis, recordedBy, recordedAt);

    public void ConfirmIssue(
        CaseId id, Judicial3.Domain.IssueId issueId, string confirmedBy, DateTimeOffset confirmedAt,
        Judicial3.Domain.IssueId? supersededBy = null) =>
        store.ConfirmIssue(id, issueId, confirmedBy, confirmedAt, supersededBy);

    public GapRecord AddGap(
        CaseId id, Guid? runId, Judicial3.Domain.GapCategory category, string text, DateTimeOffset createdAt,
        IReadOnlyList<Judicial3.Domain.IssueId> issueIds, IReadOnlyList<Guid> elementIds) =>
        store.AddGap(id, runId, category, text, createdAt, issueIds, elementIds);

    public void UpdateGapStatus(
        CaseId id, Judicial3.Domain.GapId gapId, Judicial3.Domain.GapStatus newStatus,
        string basis, string recordedBy, DateTimeOffset recordedAt) =>
        store.UpdateGapStatus(id, gapId, newStatus, basis, recordedBy, recordedAt);

    public EvidenceEventView RecordEvidenceEvent(CaseId id, string evidenceId, EvidenceEventKind kind,
        IReadOnlyList<string> elementIds, string? note, DateTimeOffset recordedAt) =>
        evidenceEvents.Record(id, evidenceId, kind, elementIds, note, recordedAt);
    public IReadOnlyList<EvidenceEventView> ListEvidenceEvents(CaseId id) => store.ListEvidenceEvents(id);

    public IReadOnlyList<IssueRecord> ListIssues(CaseId id) => store.ListIssues(id);
    public IReadOnlyList<GapRecord> ListGaps(CaseId id) => store.ListGaps(id);
}
