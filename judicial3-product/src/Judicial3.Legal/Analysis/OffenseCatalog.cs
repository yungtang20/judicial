namespace Judicial3.Legal.Analysis;

/// <summary>
/// Single element lookup used by analysis, tracing, invalidation and question planning.
/// Case-type catalogs own their elements; this class only composes them without changing them.
/// </summary>
public static class OffenseCatalog
{
    private static readonly LegalElementDefinition[] Elements =
        [.. FraudDebtCatalog.All, .. HarassmentCatalog.All, .. EvidenceCatalog.All, .. CivilRemedyCatalog.All,
         .. TheftCatalog.All, .. HarmCatalog.All, .. DefamationCatalog.All, .. DrugCatalog.All, .. SearchSeizureCatalog.All,
         .. PublicDangerCatalog.All, .. LibertyCoercionCatalog.All, .. ForgeryCatalog.All, .. ViolenceCatalog.All, .. RobberyCatalog.All, .. PrivacyImageCatalog.All, .. WeaponsOrganizationCatalog.All, .. JusticeCatalog.All, .. CyberMoneyCatalog.All, .. SexualAutonomyCatalog.All];

    private static readonly IReadOnlyDictionary<string, LegalElementDefinition> Index =
        Elements.ToDictionary(element => element.Id, StringComparer.Ordinal);

    public static IReadOnlyList<LegalElementDefinition> All => Elements;

    public static bool TryFind(string id, out LegalElementDefinition element) =>
        Index.TryGetValue(id, out element!);

    public static LegalElementDefinition Find(string id) =>
        Index.TryGetValue(id, out LegalElementDefinition? element)
            ? element
            : throw new LegalAnalysisException("UNKNOWN_ELEMENT_ID");
}
