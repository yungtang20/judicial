using System.Text.Json;
using System.Text.Json.Nodes;
using Judicial3.Legal;
using Xunit;

namespace Judicial3.Legal.Tests;

/// <summary>
/// ADR-0013 Phase 1 contract tests for the MCP adapter. Scripted streams
/// stand in for the Python provider; these tests pin the wire contract
/// (initialize handshake, tools/call framing, fail-closed error handling),
/// not any legal conclusion. Inputs are synthetic (TEST- ids).
/// </summary>
public sealed class McpLegalSkillClientTests
{
    private static string InitializeResponse(int id) => InitializeResponse(id, "0.1.0-rc.1");

    private static string InitializeResponse(int id, string? version)
    {
        var serverInfo = new JsonObject
        {
            ["name"] = "legal-skills-taiwan",
        };
        if (version is not null)
        {
            serverInfo["version"] = version;
        }

        return new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["result"] = new JsonObject
            {
                ["protocolVersion"] = "2024-11-05",
                ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                ["serverInfo"] = serverInfo,
            },
        }.ToJsonString();
    }

    private static string ToolResponse(int id, string payloadJson, bool isError = false) => new JsonObject
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id,
        ["result"] = new JsonObject
        {
            ["content"] = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "text",
                    ["text"] = payloadJson,
                },
            },
            ["isError"] = isError,
        },
    }.ToJsonString();

    private static (McpLegalSkillClient Client, StringWriter Writer) CreateClient(params string[] responseLines)
    {
        var reader = new StringReader(string.Join("\n", responseLines));
        var writer = new StringWriter();
        return (new McpLegalSkillClient(reader, writer), writer);
    }

    private static JsonElement Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    [Fact]
    public async Task Analyze_PerformsHandshakeAndReturnsProviderPayload()
    {
        (McpLegalSkillClient client, StringWriter writer) = CreateClient(
            InitializeResponse(1),
            ToolResponse(2, """{"legal_conclusion":"WITHHELD","candidate_charges":[]}"""));
        using var _ = client;

        JsonElement result = await client.AnalyzeAsync(Parse("""{"case_id":"TEST-MCP-001"}"""));

        Assert.Equal("WITHHELD", result.GetProperty("legal_conclusion").GetString());
        string sent = writer.ToString();
        Assert.Contains("\"method\":\"initialize\"", sent);
        Assert.Contains("notifications/initialized", sent);
        Assert.Contains("\"method\":\"tools/call\"", sent);
        Assert.Contains("\"name\":\"lst_analyze\"", sent);
        Assert.Contains("\"case_id\":\"TEST-MCP-001\"", sent);
    }

    [Fact]
    public async Task LawLookup_SendsSnapshotPcodeAndArticle()
    {
        (McpLegalSkillClient client, StringWriter writer) = CreateClient(
            InitializeResponse(1),
            ToolResponse(2, """{"status":"SNAPSHOT_RECORD"}"""));
        using var _ = client;

        JsonElement result = await client.LawLookupAsync("snapshots/main", "B0000001", "230");

        Assert.Equal("SNAPSHOT_RECORD", result.GetProperty("status").GetString());
        string sent = writer.ToString();
        Assert.Contains("\"name\":\"lst_law_lookup\"", sent);
        Assert.Contains("\"snapshot\":\"snapshots/main\"", sent);
        Assert.Contains("\"pcode\":\"B0000001\"", sent);
        Assert.Contains("\"article\":\"230\"", sent);
    }

    [Fact]
    public async Task ToolError_ThrowsInsteadOfSubstitutingResult()
    {
        (McpLegalSkillClient client, _) = CreateClient(
            InitializeResponse(1),
            ToolResponse(2, """{"error":"TypeError","completed":false}""", isError: true));
        using IDisposable cleanup = client;

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.AnalyzeAsync(Parse("""{"case_id":"TEST-MCP-002"}""")));

        Assert.Contains("TypeError", ex.Message);
    }

    [Fact]
    public async Task InitializeProtocolError_Throws()
    {
        string errorResponse = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = 1,
            ["error"] = new JsonObject
            {
                ["code"] = -32603,
                ["message"] = "provider unavailable",
            },
        }.ToJsonString();
        (McpLegalSkillClient client, _) = CreateClient(errorResponse);
        using IDisposable cleanup = client;

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.VerifySourceAsync("B0000001:230", Parse("{}")));

        Assert.Contains("provider unavailable", ex.Message);
    }

    [Fact]
    public async Task PublicCatalog_PerformsCallAndReturnsEnvelope()
    {
        (McpLegalSkillClient client, StringWriter writer) = CreateClient(
            InitializeResponse(1),
            ToolResponse(2, """{"schema":"lst-public-research-sources/v1","sources":[]}"""));
        using var _ = client;

        JsonElement result = await client.PublicCatalogAsync();

        Assert.Equal("lst-public-research-sources/v1", result.GetProperty("schema").GetString());
        Assert.Contains("\"name\":\"lst_public_catalog\"", writer.ToString());
    }

    [Theory]
    [InlineData("0.2.0")]
    [InlineData("1.0.0")]
    [InlineData("0.0.9")]
    [InlineData("0.10.0")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task IncompatibleProviderVersion_ThrowsDedicatedErrorAndSkipsInitialized(string version)
    {
        (McpLegalSkillClient client, StringWriter writer) = CreateClient(
            InitializeResponse(1, version),
            ToolResponse(2, """{"legal_conclusion":"WITHHELD"}"""));
        using var _ = client;

        LegalSkillProviderVersionException ex = await Assert.ThrowsAsync<LegalSkillProviderVersionException>(
            () => client.AnalyzeAsync(Parse("""{"case_id":"TEST-MCP-V1"}""")));

        Assert.Equal(version, ex.ProviderVersion);
        Assert.Equal("LEGAL_SKILL_PROVIDER_VERSION_INCOMPATIBLE", LegalSkillProviderVersionException.ErrorCode);
        string sent = writer.ToString();
        Assert.Contains("\"method\":\"initialize\"", sent);
        Assert.DoesNotContain("notifications/initialized", sent);
        Assert.DoesNotContain("tools/call", sent);
    }

    [Fact]
    public async Task MissingProviderVersion_ThrowsDedicatedError()
    {
        (McpLegalSkillClient client, StringWriter writer) = CreateClient(
            InitializeResponse(1, null),
            ToolResponse(2, """{"legal_conclusion":"WITHHELD"}"""));
        using var _ = client;

        LegalSkillProviderVersionException ex = await Assert.ThrowsAsync<LegalSkillProviderVersionException>(
            () => client.PublicCatalogAsync());

        Assert.Null(ex.ProviderVersion);
        Assert.DoesNotContain("notifications/initialized", writer.ToString());
    }

    [Theory]
    [InlineData("0.1.0rc1")]
    [InlineData("0.1.0")]
    [InlineData("0.1.9")]
    [InlineData("v0.1.2")]
    public async Task CompatibleProviderVersion_ProceedsToToolCall(string version)
    {
        (McpLegalSkillClient client, StringWriter writer) = CreateClient(
            InitializeResponse(1, version),
            ToolResponse(2, """{"legal_conclusion":"WITHHELD","candidate_charges":[]}"""));
        using var _ = client;

        JsonElement result = await client.AnalyzeAsync(Parse("""{"case_id":"TEST-MCP-V2"}"""));

        Assert.Equal("WITHHELD", result.GetProperty("legal_conclusion").GetString());
        Assert.Contains("notifications/initialized", writer.ToString());
        Assert.Contains("\"method\":\"tools/call\"", writer.ToString());
    }
}
