using System.Text.Json.Serialization;

namespace Judicial3.Legal.Sources;

public sealed record ImpactReason(
    [property: JsonPropertyName("source_id")] string SourceId,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("change")] string Change,
    [property: JsonPropertyName("changed_fields")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? ChangedFields = null,
    [property: JsonPropertyName("effect_metadata_changes")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, MetadataValueChange>? EffectMetadataChanges = null);

public sealed record ImpactTarget(
    [property: JsonPropertyName("target")] string Target,
    [property: JsonPropertyName("reasons")] IReadOnlyList<ImpactReason> Reasons,
    [property: JsonPropertyName("status")] string Status);

public sealed record ImpactCounts(
    [property: JsonPropertyName("law_changes")] int LawChanges,
    [property: JsonPropertyName("article_changes")] int ArticleChanges,
    [property: JsonPropertyName("review_targets")] int ReviewTargets);

public sealed record LawImpactReport(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("feeds")] SnapshotDiffFeeds Feeds,
    [property: JsonPropertyName("counts")] ImpactCounts Counts,
    [property: JsonPropertyName("review_targets")] IReadOnlyList<ImpactTarget> ReviewTargets,
    [property: JsonPropertyName("without_mapped_laws")] IReadOnlyList<string> WithoutMappedLaws,
    [property: JsonPropertyName("without_mapped_articles")] IReadOnlyList<string> WithoutMappedArticles,
    [property: JsonPropertyName("event_date_applicability")] string EventDateApplicability,
    [property: JsonPropertyName("rules_changed")] bool RulesChanged);

/// <summary>
/// Screens which research targets reference changed statutes. The mapping mirrors the Python
/// module constants; a hit only routes work to a human reviewer and never changes legal rules.
/// </summary>
public static class LawImpact
{
    public static LawImpactReport Assess(
        string beforePath,
        string afterPath,
        string? pcode = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? targets = null)
    {
        SnapshotDiff diff = LawSnapshot.Diff(beforePath, afterPath, pcode);
        var laws = diff.Laws.ToDictionary(change => change.Pcode, StringComparer.Ordinal);
        var articles = diff.Articles.ToDictionary(
            change => change.Pcode + ":" + change.Number, change => change.Status, StringComparer.Ordinal);

        var coveredLaws = new HashSet<string>(StringComparer.Ordinal);
        var coveredArticles = new HashSet<string>(StringComparer.Ordinal);
        var effects = new List<ImpactTarget>();

        IReadOnlyDictionary<string, IReadOnlyList<string>> mapping = targets ?? ImpactTargetRegistry.Default;
        foreach ((string target, IReadOnlyList<string> sources) in mapping
                     .OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var reasons = new List<ImpactReason>();
            foreach (string source in sources)
            {
                int separator = source.IndexOf(':');
                if (separator < 0)
                    continue;
                string code = source[..separator];

                if (articles.TryGetValue(source, out string? articleChange))
                {
                    coveredArticles.Add(source);
                    reasons.Add(new ImpactReason(source, "ARTICLE_TEXT", articleChange));
                }

                if (laws.TryGetValue(code, out SnapshotLawChange? lawChange))
                {
                    coveredLaws.Add(code);
                    reasons.Add(new ImpactReason(source, "LAW_METADATA", lawChange.Status,
                        lawChange.MetadataChangedFields ?? Array.Empty<string>(),
                        lawChange.EffectMetadataChanges ??
                        new Dictionary<string, MetadataValueChange>(StringComparer.Ordinal)));
                }
            }

            if (reasons.Count > 0)
            {
                effects.Add(new ImpactTarget(target, reasons, LawSourcesContract.HumanReviewRequired));
            }
        }

        return new LawImpactReport(
            LawSourcesContract.ImpactStatus,
            diff.Feeds,
            new ImpactCounts(laws.Count, articles.Count, effects.Count),
            effects,
            laws.Keys.Where(code => !coveredLaws.Contains(code)).OrderBy(code => code, StringComparer.Ordinal).ToList(),
            articles.Keys.Where(key => !coveredArticles.Contains(key)).OrderBy(key => key, StringComparer.Ordinal).ToList(),
            LawSourcesContract.EventDateApplicability,
            RulesChanged: false);
    }
}