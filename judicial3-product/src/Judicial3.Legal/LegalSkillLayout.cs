namespace Judicial3.Legal;

/// <summary>
/// Resolves the consolidated legal skill bundle. The skill root is explicit configuration,
/// never inferred from case data.
/// </summary>
public sealed class LegalSkillLayout
{
    public const string RootEnvironmentVariable = "JUDICIAL3_LEGAL_SKILL_ROOT";
    public const string PrivateKnowledgeEnvironmentVariable = "LST_PRIVATE_KNOWLEDGE";

    public LegalSkillLayout(string skillRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(skillRoot);
        SkillRoot = Path.GetFullPath(skillRoot);
    }

    public string SkillRoot { get; }

    public string PublicKnowledgeRoot => Path.Combine(SkillRoot, "knowledge", "public");

    public string PrivateKnowledgeRoot => Path.Combine(SkillRoot, "knowledge", "private");

    public string PrivateSourceDescriptorPath => Path.Combine(PrivateKnowledgeRoot, "PRIVATE_SOURCE.json");

    /// <summary>Private research data is external and optional; a missing path is not an error.</summary>
    public string? ResolvePrivateKnowledgePath()
    {
        string? configured = Environment.GetEnvironmentVariable(PrivateKnowledgeEnvironmentVariable);
        return string.IsNullOrWhiteSpace(configured) ? null : Path.GetFullPath(configured);
    }

    public static LegalSkillLayout Resolve(string? explicitRoot = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
            return new LegalSkillLayout(explicitRoot);

        string? configured = Environment.GetEnvironmentVariable(RootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(configured))
            return new LegalSkillLayout(configured);

        for (DirectoryInfo? current = new(AppContext.BaseDirectory); current is not null; current = current.Parent)
        {
            string candidate = Path.Combine(current.FullName, "legal-skill");
            if (Directory.Exists(candidate))
                return new LegalSkillLayout(candidate);
        }

        throw new DirectoryNotFoundException(
            $"Cannot locate legal-skill. Set {RootEnvironmentVariable} or place the skill under a parent of the application directory.");
    }
}