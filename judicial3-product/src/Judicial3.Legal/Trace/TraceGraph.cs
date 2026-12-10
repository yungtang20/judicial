using Judicial3.Legal.Analysis;

namespace Judicial3.Legal.Trace;

public sealed record TraceEdge(
    string From,
    string To,
    string Relation,
    string Status);

public sealed record TraceGraphResult(
    string CaseId,
    IReadOnlyList<TraceEdge> Edges,
    IReadOnlyDictionary<string, IReadOnlyList<int>> Neighbors);

public sealed record TraceQuestion(
    string QuestionId,
    string ElementId,
    IReadOnlyList<string> EvidenceIds,
    IReadOnlyList<string> ProcedureSourceIds,
    bool Retired = false)
{
    /// <summary>GAP-010 契約對齊：提問對象 person；其所引證據須已揭露予此 person（見 DisclosedTo）。</summary>
    public string PersonId { get; init; } = "";
}

/// <summary>
/// Typed index over facts, evidence, elements, legal sources and drafted questions. Every edge
/// carries an unverified status; a reference to a missing node fails instead of being dropped.
/// </summary>
public static class TraceGraph
{
    public const string ReferencesStatement = "REFERENCES_STATEMENT";
    public const string LegalBasis = "LEGAL_BASIS";
    public const string RelatesToElement = "RELATES_TO_ELEMENT";
    public const string AsksAboutElement = "ASKS_ABOUT_ELEMENT";
    public const string ReviewsDisclosedEvidence = "REVIEWS_DISCLOSED_EVIDENCE";
    public const string ProcedureReference = "PROCEDURE_REFERENCE";
    public const string CallerAsserted = "CALLER_ASSERTED_UNVERIFIED";
    public const string EventDateUnverified = "EVENT_DATE_APPLICABILITY_UNVERIFIED";
    public const string ResearchLinkUnverified = "RESEARCH_LINK_UNVERIFIED";
    public const string RetiredDraft = "RETIRED_DRAFT";
    public const string ProcedureUnverified = "PROCEDURE_APPLICABILITY_UNVERIFIED";
    public const string ReferenceNotFound = "TRACE_REFERENCE_NOT_FOUND";
    public const string TraceQuestionEvidenceNotDisclosed = "TRACE_QUESTION_EVIDENCE_NOT_DISCLOSED";

    public static TraceGraphResult Build(
        SyntheticFraudDebtCase input,
        FraudDebtDraft draft,
        IReadOnlyList<TraceQuestion>? questions = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(draft);

        var neighbors = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        void Node(string key) => neighbors.TryAdd(key, []);

        foreach (SyntheticFact fact in input.Facts)
            Node("fact:" + fact.Id);
        foreach (SyntheticEvidence evidence in input.Evidence)
            Node("evidence:" + evidence.Id);
        foreach (LegalElementDefinition element in OffenseCatalog.All)
        {
            Node("element:" + element.Id);
            foreach (string sourceId in element.SourceIds)
                Node("source:" + sourceId);
        }
        foreach (TraceQuestion question in questions ?? [])
            Node("question:" + question.QuestionId);

        var edges = new List<TraceEdge>();
        void Add(string left, string right, string relation, string status)
        {
            if (!neighbors.TryGetValue(left, out List<int>? leftNeighbors) ||
                !neighbors.TryGetValue(right, out List<int>? rightNeighbors))
                throw new LegalAnalysisException(ReferenceNotFound);
            int index = edges.Count;
            edges.Add(new TraceEdge(left, right, relation, status));
            leftNeighbors.Add(index);
            rightNeighbors.Add(index);
        }

        foreach (SyntheticEvidence item in input.Evidence)
        {
            foreach (string factId in item.FactIds)
                Add("evidence:" + item.Id, "fact:" + factId, ReferencesStatement, CallerAsserted);
        }

        foreach (LegalElementDefinition element in OffenseCatalog.All)
        {
            foreach (string sourceId in element.SourceIds)
                Add("element:" + element.Id, "source:" + sourceId, LegalBasis, EventDateUnverified);
        }

        foreach (SyntheticFact fact in input.Facts)
        {
            foreach (string elementId in fact.ElementIds)
                Add("fact:" + fact.Id, "element:" + elementId, RelatesToElement, ResearchLinkUnverified);
        }

        foreach (EvidenceRelation relation in draft.EvidenceRelations)
            Add("evidence:" + relation.EvidenceId, "element:" + relation.ElementId,
                relation.Direction, relation.DirectionStatus);

        foreach (TraceQuestion question in questions ?? [])
        {
            string key = "question:" + question.QuestionId;
            string status = question.Retired ? RetiredDraft : ResearchLinkUnverified;
            Add(key, "element:" + question.ElementId, AsksAboutElement, status);
            foreach (string evidenceId in question.EvidenceIds)
            {
                // GAP-010：未揭露證據不得標為已揭露——person 不在 evidence.DisclosedTo 即 fail-closed（對齊 Python build_trace）。
                var evidence = input.Evidence.FirstOrDefault(item => item.Id == evidenceId);
                if (evidence is not null && !evidence.DisclosedTo.Contains(question.PersonId, StringComparer.Ordinal))
                    throw new LegalAnalysisException(TraceQuestionEvidenceNotDisclosed);
                Add(key, "evidence:" + evidenceId, ReviewsDisclosedEvidence,
                    question.Retired ? RetiredDraft : CallerAsserted);
            }
            foreach (string sourceId in question.ProcedureSourceIds)
                Add(key, "source:" + sourceId, ProcedureReference,
                    question.Retired ? RetiredDraft : ProcedureUnverified);
        }

        IReadOnlyDictionary<string, IReadOnlyList<int>> frozen = neighbors.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<int>)pair.Value.AsReadOnly(),
            StringComparer.Ordinal);
        return new TraceGraphResult(input.CaseId, edges.AsReadOnly(), frozen);
    }
}
