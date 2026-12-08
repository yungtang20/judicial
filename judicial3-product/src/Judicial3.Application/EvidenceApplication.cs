using System.Text.Json;
using Judicial3.Domain;
using Judicial3.Legal.Analysis;

namespace Judicial3.Application;

public sealed class EvidenceApplication(ICaseStore store)
{
    public EvidenceEventView Record(
        CaseId caseId,
        string evidenceId,
        EvidenceEventKind kind,
        IReadOnlyList<string> elementIds,
        string? note,
        DateTimeOffset recordedAt)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (string.IsNullOrWhiteSpace(evidenceId) || evidenceId.Length > 200)
            throw new ArgumentException("Evidence ID is required and must be at most 200 characters.", nameof(evidenceId));
        if (!Enum.IsDefined(kind)) throw new ArgumentException("Unknown evidence event kind.", nameof(kind));
        ArgumentNullException.ThrowIfNull(elementIds);
        if (note?.Length > 2000) throw new ArgumentException("Evidence note is too long.", nameof(note));
        string[] elements = elementIds.Distinct(StringComparer.Ordinal).ToArray();
        if (elements.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("Element IDs must not be empty.", nameof(elementIds));
        foreach (string elementId in elements)
        {
            if (!OffenseCatalog.TryFind(elementId, out _))
                throw new LegalAnalysisException("UNKNOWN_ELEMENT_ID");
        }

        var change = new EvidenceChange(evidenceId, kind switch
        {
            EvidenceEventKind.Added => EvidenceChangeKind.Added,
            EvidenceEventKind.Withdrawn => EvidenceChangeKind.Withdrawn,
            EvidenceEventKind.Modified => EvidenceChangeKind.Modified,
            _ => throw new ArgumentException("Unknown evidence event kind.", nameof(kind))
        }, elements);
        var runs = store.ListAnalysisRuns(caseId);
        if (runs.Count == 0 && elements.Length == 0)
            throw new LegalAnalysisException("EVIDENCE_NOT_FOUND");

        Guid eventId = Guid.NewGuid();
        var impacts = new List<EvidenceRunImpact>();
        var unassessed = new List<Guid>();
        var affectedElements = new HashSet<string>(StringComparer.Ordinal);
        foreach (AnalysisRunView run in runs)
        {
            FraudDebtDraft? draft = ReadDraft(run.Run.RawJson);
            if (draft is null)
            {
                unassessed.Add(run.Run.RunId);
                continue;
            }
            EvidenceStaleness staleness;
            try
            {
                staleness = EvidenceInvalidation.Assess(draft, null, [change]);
            }
            catch (LegalAnalysisException error) when (error.Code == "EVIDENCE_NOT_FOUND")
            {
                continue;
            }
            var runElements = draft.Elements.Select(element => element.ElementId).ToHashSet(StringComparer.Ordinal);
            string[] affected = staleness.AffectedElementIds.Where(runElements.Contains).ToArray();
            if (affected.Length == 0) continue;
            affectedElements.UnionWith(affected);
            impacts.Add(new EvidenceRunImpact(eventId, run.Run.RunId, string.Join(";", affected),
                staleness.AffectedCandidateIds, staleness.Reasons));
        }

        if (elements.Length == 0 && impacts.Count == 0)
            throw new LegalAnalysisException("EVIDENCE_NOT_FOUND");

        var questionIds = store.ReadAllQuestionMeta(caseId)
            .Where(item => item.Value.Element is not null && affectedElements.Contains(item.Value.Element))
            .Select(item => Guid.Parse(item.Key)).Distinct().ToArray();
        var record = new EvidenceEventRecord(eventId, caseId, evidenceId, kind, elements, note, unassessed, recordedAt);
        store.RecordEvidenceEvent(record, impacts, questionIds);
        return new EvidenceEventView(record, impacts, questionIds);
    }

    private static FraudDebtDraft? ReadDraft(string rawJson)
    {
        try
        {
            using var document = JsonDocument.Parse(rawJson);
            return document.RootElement.TryGetProperty("draft", out JsonElement draft)
                ? draft.Deserialize<FraudDebtDraft>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
