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

    [Fact]
    public async Task ReviewTools_SendInputUnderUniformToolNames()
    {
        (string ToolName, Func<McpLegalSkillClient, CancellationToken, Task<JsonElement>> Call)[] cases =
        [
            ("lst_police_review", (client, ct) => client.PoliceReviewAsync(Parse("{}"), ct)),
            ("lst_police_powers_review", (client, ct) => client.PolicePowersReviewAsync(Parse("{}"), ct)),
            ("lst_fraud_amount_review", (client, ct) => client.FraudAmountReviewAsync(Parse("{}"), ct)),
            ("lst_fraud_confession_review", (client, ct) => client.FraudConfessionReviewAsync(Parse("{}"), ct)),
            ("lst_money_laundering_review", (client, ct) => client.MoneyLaunderingReviewAsync(Parse("{}"), ct)),
            ("lst_account_provision_review", (client, ct) => client.AccountProvisionReviewAsync(Parse("{}"), ct)),
            ("lst_follow_harassment_review", (client, ct) => client.FollowHarassmentReviewAsync(Parse("{}"), ct)),
            ("lst_domestic_violence_order_review", (client, ct) => client.DomesticViolenceOrderReviewAsync(Parse("{}"), ct)),
            ("lst_sexual_harassment_review", (client, ct) => client.SexualHarassmentReviewAsync(Parse("{}"), ct)),
            ("lst_drug_use_observation_review", (client, ct) => client.DrugUseObservationReviewAsync(Parse("{}"), ct)),
        ];
        foreach ((string toolName, Func<McpLegalSkillClient, CancellationToken, Task<JsonElement>> call) in cases)
        {
            (McpLegalSkillClient client, StringWriter writer) = CreateClient(
                InitializeResponse(1),
                ToolResponse(2, """{"legal_conclusion":"WITHHELD"}"""));
            using var _ = client;

            JsonElement result = await call(client, CancellationToken.None);

            Assert.Equal("WITHHELD", result.GetProperty("legal_conclusion").GetString());
            string sent = writer.ToString();
            Assert.Contains($"\"name\":\"{toolName}\"", sent);
            Assert.Contains("\"input\":{}", sent);
        }
    }

    [Fact]
    public async Task JudgmentVerify_SendsStructuredArgumentsWithLater()
    {
        (McpLegalSkillClient client, StringWriter writer) = CreateClient(
            InitializeResponse(1),
            ToolResponse(2, """{"status":"TEXT_MATCH"}"""));
        using var _ = client;

        JsonElement result = await client.JudgmentVerifyAsync(
            "TPDM,114,訴,1,20250201,1", "臺灣臺北地方法院", "合成理由",
            Parse("""{"ok":true}"""), Parse("""{"LATER":{"x":1}}"""));

        Assert.Equal("TEXT_MATCH", result.GetProperty("status").GetString());
        string sent = writer.ToString();
        Assert.Contains("\"name\":\"lst_judgment_verify\"", sent);
        string callLine = sent.Split('\n').Last(line => line.Contains("lst_judgment_verify"));
        using JsonDocument callDocument = JsonDocument.Parse(callLine);
        JsonElement sentArguments = callDocument.RootElement
            .GetProperty("params").GetProperty("arguments");
        Assert.Equal("TPDM,114,訴,1,20250201,1", sentArguments.GetProperty("jid").GetString());
        Assert.Equal("臺灣臺北地方法院", sentArguments.GetProperty("court").GetString());
        Assert.Equal(1, sentArguments.GetProperty("later").GetProperty("LATER").GetProperty("x").GetInt32());
    }

    [Fact]
    public async Task LawHistoryAndCoverage_SendPathAndSourceArguments()
    {
        (McpLegalSkillClient client, StringWriter writer) = CreateClient(
            InitializeResponse(1),
            ToolResponse(2, """{"status":"SOURCE_HISTORY_COMPLETENESS_UNVERIFIED"}"""),
            ToolResponse(3, """{"status":"SNAPSHOT_IMPORTED_NOT_LEGALLY_REVIEWED"}"""));
        using var _ = client;

        JsonElement history = await client.LawHistoryAsync("C0000001:277", Parse("""{"ok":true}"""));
        JsonElement coverage = await client.LawHistoryCoverageAsync("snap.sqlite3", "knowledge");

        Assert.Equal("SOURCE_HISTORY_COMPLETENESS_UNVERIFIED", history.GetProperty("status").GetString());
        Assert.Equal("SNAPSHOT_IMPORTED_NOT_LEGALLY_REVIEWED", coverage.GetProperty("status").GetString());
        string sent = writer.ToString();
        Assert.Contains("\"name\":\"lst_law_history\"", sent);
        Assert.Contains("\"source_id\":\"C0000001:277\"", sent);
        Assert.Contains("\"name\":\"lst_law_history_coverage\"", sent);
        Assert.Contains("\"snapshot\":\"snap.sqlite3\"", sent);
    }

    [Fact]
    public async Task PoliceCoverage_SendsEmptyArguments()
    {
        (McpLegalSkillClient client, StringWriter writer) = CreateClient(
            InitializeResponse(1),
            ToolResponse(2, """{"status":"INVENTORY_ONLY"}"""));
        using var _ = client;

        JsonElement result = await client.PoliceCoverageAsync();

        Assert.Equal("INVENTORY_ONLY", result.GetProperty("status").GetString());
        string sent = writer.ToString();
        Assert.Contains("\"name\":\"lst_police_coverage\"", sent);
        Assert.DoesNotContain("\"input\"", sent);
    }
}
