using Judicial3.Legal.Questions;

namespace Judicial3.Legal.Analysis;

public enum EvidenceChangeKind
{
    Added,
    Withdrawn,
    Modified
}

public sealed record EvidenceChange(
    string EvidenceId,
    EvidenceChangeKind Kind,
    IReadOnlyList<string> ElementIds);

public sealed record EvidenceStaleness(
    bool RequiresRecompute,
    IReadOnlyList<string> AffectedElementIds,
    IReadOnlyList<string> AffectedQuestionIds,
    IReadOnlyList<string> AffectedCandidateIds,
    IReadOnlyList<string> Reasons);

/// <summary>
/// Marks existing analysis and questions as stale when evidence is added, withdrawn or modified.
/// It never rewrites a conclusion; the caller must rerun analysis and keep the old run visible.
/// </summary>
public static class EvidenceInvalidation
{
    public static EvidenceStaleness Assess(
        FraudDebtDraft draft,
        QuestionPlan? plan,
        IReadOnlyList<EvidenceChange> changes)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(changes);

        var affectedElements = new HashSet<string>(StringComparer.Ordinal);
        var reasons = new List<string>();
        foreach (EvidenceChange change in changes)
        {
            if (string.IsNullOrWhiteSpace(change.EvidenceId))
                throw new LegalAnalysisException("INVALID_EVIDENCE_CHANGE");
            foreach (string elementId in change.ElementIds)
            {
                if (!OffenseCatalog.TryFind(elementId, out _))
                    throw new LegalAnalysisException("UNKNOWN_ELEMENT_ID");
            }

            string[] related = draft.EvidenceRelations
                .Where(relation => relation.EvidenceId == change.EvidenceId)
                .Select(relation => relation.ElementId)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (related.Length == 0 && (change.Kind != EvidenceChangeKind.Added || change.ElementIds.Count == 0))
                throw new LegalAnalysisException("EVIDENCE_NOT_FOUND");

            foreach (string elementId in related.Concat(change.ElementIds).Distinct(StringComparer.Ordinal))
                affectedElements.Add(elementId);
            reasons.Add(change.Kind switch
            {
                EvidenceChangeKind.Added => "EVIDENCE_ADDED:" + change.EvidenceId,
                EvidenceChangeKind.Withdrawn => "EVIDENCE_WITHDRAWN:" + change.EvidenceId,
                EvidenceChangeKind.Modified => "EVIDENCE_MODIFIED:" + change.EvidenceId,
                _ => throw new LegalAnalysisException("INVALID_EVIDENCE_CHANGE")
            });
        }

        string[] questions = plan is null
            ? []
            : plan.Questions
                .Where(question => affectedElements.Contains(question.ElementId))
                .Select(question => question.QuestionId)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        string[] candidates = draft.CandidateOffenses
            .Where(candidate => candidate.ElementIds.Any(affectedElements.Contains))
            .Select(candidate => candidate.CandidateId)
            .ToArray();
        return new EvidenceStaleness(
            affectedElements.Count > 0,
            affectedElements.Order(StringComparer.Ordinal).ToArray(),
            questions,
            candidates,
            reasons);
    }
}
