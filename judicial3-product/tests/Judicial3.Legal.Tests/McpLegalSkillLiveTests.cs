using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Judicial3.Legal;
using Xunit;

namespace Judicial3.Legal.Tests;

/// <summary>
/// ADR-0013 Phase 2 live bridge test: real C# client against the real
/// Python MCP server subprocess (datasys <c>mcp-serve</c>).
/// Env-gated by design (xUnit v2 has no Assert.Skip): without the three
/// JUDICIAL3_LEGAL_MCP_* variables this test is an intentional no-op so
/// the default suite stays green; set them to run it for real, e.g.
///   JUDICIAL3_LEGAL_MCP_FILE      = &lt;datasys dev-venv python.exe&gt;
///   JUDICIAL3_LEGAL_MCP_ARGS      = -m legal_skills_taiwan.cli mcp-serve
///   JUDICIAL3_LEGAL_MCP_WORKDIR   = &lt;datasys legal-skills-taiwan dir&gt;
/// </summary>
[Trait("Category", "LiveMcp")]
public sealed class McpLegalSkillLiveTests
{
    [Fact]
    public async Task Analyze_LivePythonProvider_ReturnsWithheldTheftPack()
    {
        string? file = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_FILE");
        string? args = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_ARGS");
        string? workDir = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_WORKDIR");
        if (string.IsNullOrWhiteSpace(file) || string.IsNullOrWhiteSpace(args) || string.IsNullOrWhiteSpace(workDir))
        {
            return;
        }

        string fixturePath = Path.Combine(
            AppContext.BaseDirectory, "Fixtures", "mcp-synthetic-theft-umbrella.json");
        using JsonDocument caseDocument = JsonDocument.Parse(await File.ReadAllTextAsync(fixturePath));

        var startInfo = new ProcessStartInfo
        {
            FileName = file,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = false,
            UseShellExecute = false,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            WorkingDirectory = workDir,
        };
        foreach (string argument in args.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start legal skill provider.");
        try
        {
            using var client = new McpLegalSkillClient(process.StandardOutput, process.StandardInput);
            JsonElement result = await client.AnalyzeAsync(caseDocument.RootElement);

            Assert.Equal("WITHHELD", result.GetProperty("legal_conclusion").GetString());
            Assert.Equal(
                "THEFT_APPROPRIATION",
                result.GetProperty("offense_activation").GetProperty("pack_id").GetString());
            Assert.True(result.GetProperty("trace").GetProperty("edges").GetArrayLength() > 0);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
            }
        }
    }

    [Fact]
    public async Task Analyze_ViaStartFactory_LivePythonProvider_ReturnsWithheldTheftPack()
    {
        string? file = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_FILE");
        string? args = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_ARGS");
        string? workDir = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_WORKDIR");
        if (string.IsNullOrWhiteSpace(file) || string.IsNullOrWhiteSpace(args) || string.IsNullOrWhiteSpace(workDir))
        {
            return;
        }

        string fixturePath = Path.Combine(
            AppContext.BaseDirectory, "Fixtures", "mcp-synthetic-theft-umbrella.json");
        using JsonDocument caseDocument = JsonDocument.Parse(await File.ReadAllTextAsync(fixturePath));

        using McpLegalSkillClient client = McpLegalSkillClient.Start(
            file, workDir, args.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        JsonElement result = await client.AnalyzeAsync(caseDocument.RootElement);

        Assert.Equal("WITHHELD", result.GetProperty("legal_conclusion").GetString());
        Assert.Equal(
            "THEFT_APPROPRIATION",
            result.GetProperty("offense_activation").GetProperty("pack_id").GetString());
    }

    [Fact]
    public async Task PublicCatalog_ViaStartFactory_ReturnsMergedEnvelope()
    {
        string? file = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_FILE");
        string? args = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_ARGS");
        string? workDir = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_WORKDIR");
        if (string.IsNullOrWhiteSpace(file) || string.IsNullOrWhiteSpace(args) || string.IsNullOrWhiteSpace(workDir))
        {
            return;
        }

        using McpLegalSkillClient client = McpLegalSkillClient.Start(
            file, workDir, args.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        JsonElement result = await client.PublicCatalogAsync();

        Assert.Equal("lst-public-research-sources/v1", result.GetProperty("schema").GetString());
        Assert.True(result.GetProperty("sources").GetArrayLength() > 0);
    }

    [Fact]
    public async Task InterviewReplay_ViaStartFactory_LivePythonProvider_ReturnsAskTurn()
    {
        string? file = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_FILE");
        string? args = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_ARGS");
        string? workDir = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_WORKDIR");
        if (string.IsNullOrWhiteSpace(file) || string.IsNullOrWhiteSpace(args) || string.IsNullOrWhiteSpace(workDir))
        {
            return;
        }

        string fixturePath = Path.Combine(
            AppContext.BaseDirectory, "Fixtures", "mcp-synthetic-theft-umbrella.json");
        using JsonDocument caseDocument = JsonDocument.Parse(await File.ReadAllTextAsync(fixturePath));
        string inputJson = "{\"case\":" + caseDocument.RootElement.GetRawText()
            + ",\"turns\":[{\"action\":\"ASK\",\"person_id\":\"P-A\"}]}";
        using JsonDocument inputDocument = JsonDocument.Parse(inputJson);

        using McpLegalSkillClient client = McpLegalSkillClient.Start(
            file, workDir, args.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        JsonElement result = await client.InterviewReplayAsync(inputDocument.RootElement);

        Assert.Equal("WITHHELD", result.GetProperty("legal_conclusion").GetString());
        Assert.True(result.GetProperty("turns").GetArrayLength() >= 1);
    }

    [Fact]
    public async Task LawLookup_ViaStartFactory_LivePythonProvider_ReturnsSnapshotRecord()
    {
        string? file = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_FILE");
        string? args = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_ARGS");
        string? workDir = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_WORKDIR");
        string? snapshot = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_SNAPSHOT_FILE");
        if (string.IsNullOrWhiteSpace(file) || string.IsNullOrWhiteSpace(args) || string.IsNullOrWhiteSpace(workDir)
            || string.IsNullOrWhiteSpace(snapshot) || !File.Exists(snapshot))
        {
            return;
        }

        using McpLegalSkillClient client = McpLegalSkillClient.Start(
            file, workDir, args.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        JsonElement result = await client.LawLookupAsync(snapshot, "C0000001", "277");

        Assert.Equal("SNAPSHOT_RECORD", result.GetProperty("status").GetString());
    }

    [Fact]
    public async Task PoliceReview_ViaStartFactory_LivePythonProvider_ReturnsCheckpoints()
    {
        string? file = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_FILE");
        string? args = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_ARGS");
        string? workDir = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_WORKDIR");
        if (string.IsNullOrWhiteSpace(file) || string.IsNullOrWhiteSpace(args) || string.IsNullOrWhiteSpace(workDir))
        {
            return;
        }

        using JsonDocument inputDocument = JsonDocument.Parse(
            """{"intake":"REPORT","intake_form":"ORAL","role":"VICTIM","role_change_pending":"NO","rights_expression":"NO","voluntary_material_received":"YES"}""");
        using McpLegalSkillClient client = McpLegalSkillClient.Start(
            file, workDir, args.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        JsonElement result = await client.PoliceReviewAsync(inputDocument.RootElement);

        Assert.Equal("NOT_PERMITTED", result.GetProperty("field_use").GetString());
        Assert.True(result.GetProperty("checkpoints").GetArrayLength() > 0);
    }
}
