using Judicial3.Application;
using Judicial3.Domain;

namespace Judicial3.Storage;

/// <summary>
/// I-12：離線研究單一交易提交——analysis run、AI 操作、問句批次與中繼資料
/// 全有全無，任一步失敗整筆回滾（取代先前四段各自交易的中間窗口）。
/// </summary>
public sealed partial class SourceStore
{
    public (AnalysisRunRecord Run, IReadOnlyList<QuestionRecord> Questions) CommitOfflineResearch(
        CaseId caseId, long sourceRevision, string ruleVersion, string modelVersion,
        string inputDigest, string? legalSourceDigest, string rawJson,
        IReadOnlyList<AnalysisElementInput> elements, IReadOnlyList<AnalysisGapInput> gaps,
        IReadOnlyList<CandidateOffenseInput> candidates,
        string operationKind, string operationSnapshot, string? operationAnswerStateDigest,
        string? operationEvidenceDigest, string operationRuleVersion, string operationModelVersion,
        IReadOnlyList<QuestionRecord> questions, IReadOnlyList<QuestionMetaWrite> metas,
        DateTimeOffset recordedAt)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (sourceRevision <= 0) throw new ArgumentOutOfRangeException(nameof(sourceRevision));
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelVersion);
        if (string.IsNullOrWhiteSpace(inputDigest) || inputDigest.Length != 64)
            throw new ArgumentException("input digest must be 64 hex characters.", nameof(inputDigest));
        ArgumentException.ThrowIfNullOrWhiteSpace(rawJson);
        if (elements is null || elements.Count == 0)
            throw new ArgumentException("An analysis run requires at least one element.", nameof(elements));
        gaps ??= [];
        candidates ??= [];
        ArgumentNullException.ThrowIfNull(questions);
        ArgumentNullException.ThrowIfNull(metas);

        var run = new AnalysisRunRecord(
            Guid.NewGuid(), caseId, sourceRevision, ruleVersion, modelVersion, inputDigest,
            legalSourceDigest, null, true, rawJson, recordedAt);

        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        try
        {
            InsertAnalysisRun(connection, transaction, run, elements, gaps, candidates);
            var operation = AddAiOperationCore(connection, transaction, caseId, sourceRevision, operationKind,
                operationSnapshot, operationAnswerStateDigest, operationEvidenceDigest, legalSourceDigest,
                operationRuleVersion, operationModelVersion, recordedAt);
            AcceptAiQuestionBatchCore(connection, transaction, caseId, sourceRevision, questions,
                operation.OperationId, operation.InputDigest);
            foreach (var meta in metas)
                SaveQuestionMetaCore(connection, transaction, caseId, meta);
            transaction.Commit();
            return (run, questions);
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
}
