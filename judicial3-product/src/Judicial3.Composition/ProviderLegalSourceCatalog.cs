using System.Globalization;
using System.Text.RegularExpressions;
using Judicial3.Ai;
using Judicial3.Legal;
using Judicial3.Legal.Catalog;

namespace Judicial3.Composition;

/// <summary>
/// Builds the Ai <see cref="LegalSourceCatalog"/> from the provider public
/// catalog (ADR-0013 frozen-manifest retirement, runtime phase). Only
/// provider records verified TEXT_MATCH_OFFICIAL become verified snapshots;
/// records whose name does not parse as law + article are skipped (never
/// guess a law/article key).
/// </summary>
public static class ProviderLegalSourceCatalog
{
    private static readonly Regex NamePattern = new(
        @"^(?<law>.+?)第(?<article>[0-9]+(?:-[0-9]+)?)條(?:之(?<sub>[0-9]+))?(?:第(?<paragraph>[0-9]+)項)?$",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// Loads the catalog through the provider client; a null client (provider
    /// not configured) yields the fail-open empty catalog. Version-handshake
    /// failures propagate so callers can fail closed (I2). The synchronous
    /// wait mirrors OfflineLegalResearchApplication: client awaits use
    /// ConfigureAwait(false), so blocking here does not deadlock.
    /// </summary>
    public static LegalSourceCatalog Load(ILegalSkillClient? client)
    {
        if (client is null)
        {
            return LegalSourceCatalog.Empty;
        }

        PublicSourceCatalog catalog = PublicSourceCatalog.Parse(
            client.PublicCatalogAsync().GetAwaiter().GetResult().GetRawText(),
            "provider:lst_public_catalog");
        return ToLegalSourceCatalog(catalog.Sources.Values);
    }

    public static LegalSourceCatalog ToLegalSourceCatalog(IEnumerable<PublicSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var snapshots = new List<LegalArticleSnapshot>();
        foreach (PublicSource source in sources)
        {
            if (!string.Equals(source.VerificationStatus, "TEXT_MATCH_OFFICIAL", StringComparison.Ordinal))
            {
                continue;
            }

            Match match = NamePattern.Match(source.Name.Trim());
            if (!match.Success)
            {
                continue;
            }

            string lawName = match.Groups["law"].Value;
            string articleNumber = match.Groups["article"].Value;
            if (match.Groups["sub"].Success)
            {
                articleNumber += "-" + match.Groups["sub"].Value;
            }
            int? paragraph = match.Groups["paragraph"].Success
                ? int.Parse(match.Groups["paragraph"].Value, CultureInfo.InvariantCulture)
                : null;
            string versionDate = string.IsNullOrWhiteSpace(source.EffectiveDate)
                ? "UNKNOWN"
                : source.EffectiveDate.Trim();
            snapshots.Add(new LegalArticleSnapshot(
                $"{lawName}#{articleNumber}",
                lawName,
                articleNumber,
                paragraph,
                null,
                versionDate,
                source.TextSha256,
                source.Id));
        }

        return LegalSourceCatalog.FromSnapshots(snapshots);
    }
}
