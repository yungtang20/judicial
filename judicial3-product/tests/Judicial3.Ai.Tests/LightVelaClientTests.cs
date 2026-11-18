using System.Net;
using System.Text;
using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

internal sealed class LightVelaFakeHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> responder;
    public string? LastBody { get; private set; }
    public System.Net.Http.Headers.AuthenticationHeaderValue? LastAuthorization { get; private set; }
 
    public LightVelaFakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => this.responder = responder;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        LastAuthorization = request.Headers.Authorization;
        return responder(request);
    }
}

public sealed class LightVelaClientTests
{
    private static SanitizedPayload Payload()
    {
        var p = new Pseudonymizer(Guid.NewGuid());
        return p.Sanitize("虛構案情：轉帳100元。", [new SensitiveSpan(3, 5, "person-a")]);
    }

    private static LightVelaClient Client(LightVelaFakeHandler handler, string key = "test-key") =>
        new(new HttpClient(handler), () => key);

 

    private static HttpResponseMessage Ok(string text) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"choices\":[{\"message\":{\"content\":" + System.Text.Json.JsonSerializer.Serialize(text) + "}}]}", Encoding.UTF8, "application/json")
        };
[Fact]
    public async Task ValidResponsePassesContractAndNeverContainsOriginalText()
    {
        var payload = Payload();
        string sanitized = payload.Text;
        string draft = "{\"candidates\":[{\"offense\":\"詐欺（條號待查）\",\"status\":\"unknown\",\"reasonsFor\":\"待查\",\"reasonsAgainst\":\"待查\",\"elements\":[{\"element\":\"施用詐術\",\"status\":\"Unknown\",\"inference\":\"SourceMissing\",\"support\":\"（無）\",\"against\":\"（無）\",\"basisQuotes\":[]}]}],\"evidenceGaps\":[{\"category\":\"ProcedureCheck\",\"text\":\"核對受理筆錄是否記載\"}],\"requiresHumanReview\":true}";
        var handler = new LightVelaFakeHandler(_ => Ok(draft));
        var client = Client(handler);
        var result = await client.GenerateAnalysisAsync("deepseek-v4-pro-202606", payload, "測試系統指令", CancellationToken.None);
        Assert.Contains("[P-", sanitized);
        Assert.DoesNotContain("轉帳100元", result.DraftJson);
        using var sent = System.Text.Json.JsonDocument.Parse(handler.LastBody!);
        string system = sent.RootElement.GetProperty("messages")[0].GetProperty("content").GetString()!;
        string content = sent.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!;
        Assert.Equal("測試系統指令", system);
        Assert.Contains("[P-", content);
        Assert.DoesNotContain("轉帳100元", content);
        Assert.Equal("deepseek-v4-pro-202606", result.Model);
        Assert.Equal(EgressProviders.LightVela, client.ProviderName);
        Assert.NotEqual("", result.OutputSha256);
        Assert.Equal("Bearer", handler.LastAuthorization?.Scheme);
        AnalysisContract.Validate(draft, sanitized);
    }

    [Fact]
    public async Task HttpErrorDoesNotFallBackToSendingAnythingElse()
    {
        var payload = Payload();
        var handler = new LightVelaFakeHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        var client = Client(handler);
        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => client.GenerateAnalysisAsync("deepseek-v4-pro-202606", payload, "指令", CancellationToken.None));
        Assert.Equal(429, ex.HttpStatus);
    }

    [Fact]
    public async Task MissingKeyAndBadModelAreRefusedBeforeAnyCall()
    {
        var payload = Payload();
        var noKey = new LightVelaClient(new HttpClient(new LightVelaFakeHandler(_ => Ok("{}"))), () => "");
        await Assert.ThrowsAsync<AiUnavailableException>(() => noKey.GenerateAnalysisAsync("deepseek-v4-pro-202606", payload, "指令", CancellationToken.None));
        var handler = new LightVelaFakeHandler(_ => Ok("{}"));
        await Assert.ThrowsAsync<ArgumentException>(() => Client(handler).GenerateAnalysisAsync("bad model!", payload, "指令", CancellationToken.None));
        Assert.Null(handler.LastBody);
    }

    [Fact]
    public void NonAllowlistedEndpointIsRefused()
    {
        var ex = Assert.Throws<AiUnavailableException>(() => new LightVelaClient(new HttpClient(), () => "k", "https://evil.example/v1/chat/completions"));
        Assert.Contains("Refusing non-allowlisted endpoint", ex.Message);
    }
}
