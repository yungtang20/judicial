namespace Judicial3.Legal.Analysis;

public sealed record ResearchCandidateDefinition(
    string CandidateId,
    string Offense,
    IReadOnlyList<string> ElementIds);

public sealed record SelectedCandidate(
    string CandidateId,
    string Offense,
    string Status,
    IReadOnlyList<string> ElementIds,
    IReadOnlyList<string> MatchedElementIds,
    IReadOnlyList<string> SourceIds)
{
    public double MatchRatio => ElementIds.Count == 0 ? 0 : (double)MatchedElementIds.Count / ElementIds.Count;
}

public sealed record CandidateSelectionResult(
    string CaseId,
    string SelectionStatus,
    IReadOnlyList<SelectedCandidate> Candidates,
    IReadOnlyList<string> ScopedElementIds,
    FraudDebtDraft ScopedDraft,
    int AssertedElementCount,
    int ConsideredCandidateCount);

/// <summary>Selects research candidates from explicit structured assertions, never from narrative text.</summary>
public static class CandidateSelection
{
    public const string Matched = "SELECTION_MATCHED";
    public const string EmptyInput = "SELECTION_EMPTY_INPUT";
    public const string NoMatch = "SELECTION_NO_MATCH";

    private static readonly ResearchCandidateDefinition[] Definitions = FraudDebtAnalyzer.CandidateDefinitions
        .Select(definition => new ResearchCandidateDefinition(definition.Id, definition.Offense, definition.Elements))
        .ToArray();

    public static IReadOnlyList<ResearchCandidateDefinition> ResearchCandidates => Definitions;

    public static CandidateSelectionResult Select(SyntheticFraudDebtCase input, FraudDebtDraft draft)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(draft);
        if (!string.Equals(input.CaseId, draft.CaseId, StringComparison.Ordinal))
            throw new LegalAnalysisException("SELECTION_CASE_MISMATCH");

        var asserted = input.Facts.SelectMany(fact => fact.ElementIds)
            .Concat(input.Evidence.SelectMany(item => item.ElementDirections.Keys))
            .ToHashSet(StringComparer.Ordinal);
        var explicitIds = (input.CandidateIds ?? []).ToHashSet(StringComparer.Ordinal);
        var candidatesById = draft.CandidateOffenses.ToDictionary(candidate => candidate.CandidateId, StringComparer.Ordinal);
        foreach (string candidateId in explicitIds)
        {
            if (!candidatesById.ContainsKey(candidateId))
                throw new LegalAnalysisException("UNKNOWN_CANDIDATE_ID");
        }
        if (asserted.Count == 0)
        {
            var emptyDraft = draft with { Elements = [], EvidenceRelations = [], Gaps = [], CandidateOffenses = [] };
            return new CandidateSelectionResult(input.CaseId, EmptyInput, [], [], emptyDraft, 0, draft.CandidateOffenses.Count);
        }

        var selected = new List<(CandidateOffenseDraft Candidate, string[] Matched, int Order)>();
        int order = 0;
        foreach (CandidateOffenseDraft candidate in draft.CandidateOffenses)
        {
            string[] matched = candidate.ElementIds.Where(asserted.Contains).ToArray();
            if (explicitIds.Contains(candidate.CandidateId) || matched.Length > 0)
                selected.Add((candidate, matched, order));
            order++;
        }

        selected.Sort((left, right) =>
        {
            int countCompare = right.Matched.Length.CompareTo(left.Matched.Length);
            if (countCompare != 0) return countCompare;
            double leftRatio = left.Candidate.ElementIds.Count == 0 ? 0 : (double)left.Matched.Length / left.Candidate.ElementIds.Count;
            double rightRatio = right.Candidate.ElementIds.Count == 0 ? 0 : (double)right.Matched.Length / right.Candidate.ElementIds.Count;
            int ratioCompare = rightRatio.CompareTo(leftRatio);
            return ratioCompare != 0 ? ratioCompare : left.Order.CompareTo(right.Order);
        });

        string status = selected.Count == 0 ? NoMatch : Matched;
        var scope = asserted.ToHashSet(StringComparer.Ordinal);
        foreach ((CandidateOffenseDraft candidate, _, _) in selected)
            scope.UnionWith(candidate.ElementIds);
        string[] scopedIds = OffenseCatalog.All.Select(element => element.Id).Where(scope.Contains).ToArray();
        var scopeSet = scopedIds.ToHashSet(StringComparer.Ordinal);
        var selectedCandidates = selected.Select(item => new SelectedCandidate(
            item.Candidate.CandidateId, item.Candidate.Offense, item.Candidate.Status,
            item.Candidate.ElementIds, item.Matched, item.Candidate.SourceIds)).ToArray();
        var scopedDraft = draft with
        {
            Elements = scopedIds.Select(id => FraudDebtAnalyzer.FindElement(draft, id)).ToArray(),
            EvidenceRelations = draft.EvidenceRelations.Where(relation => scopeSet.Contains(relation.ElementId)).ToArray(),
            Gaps = draft.Gaps.Where(gap => gap.ElementIds.Any(scopeSet.Contains)).ToArray(),
            CandidateOffenses = selected.Select(item => item.Candidate).ToArray()
        };
        return new CandidateSelectionResult(
            input.CaseId, status, selectedCandidates, scopedIds, scopedDraft,
            asserted.Count, draft.CandidateOffenses.Count);
    }
}
