namespace Judicial3.Legal;

/// <summary>
/// Thrown when the provider's initialize handshake reports a missing or
/// unsupported serverInfo.version (ADR-0013 I2 version handshake).
/// Derives from <see cref="InvalidOperationException"/> so existing
/// fail-closed handling keeps working; Desktop maps it to a friendly
/// actionable error. Supported providers report a 0.1.x version.
/// </summary>
public sealed class LegalSkillProviderVersionException : InvalidOperationException
{
    public const string ErrorCode = "LEGAL_SKILL_PROVIDER_VERSION_INCOMPATIBLE";

    public const string SupportedRange = "0.1.x";

    public LegalSkillProviderVersionException(string? providerVersion)
        : base($"{ErrorCode}: provider reported version '{providerVersion ?? "<missing>"}', supported range is {SupportedRange}.")
    {
        ProviderVersion = providerVersion;
    }

    public string? ProviderVersion { get; }
}
