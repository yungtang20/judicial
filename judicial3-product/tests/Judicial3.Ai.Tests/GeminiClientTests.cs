using System.Net;
using System.Text;
using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

internal sealed class FakeHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> responder;
    public string? LastBody { get; private set; }
    public string? LastAuthorization { get; private set; }
    public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => this.responder = responder;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        LastAuthorization = request.Headers.TryGetValues("x-goog-api-key", out var values) ? values.FirstOrDefault() : null;
        return responder(request);
    }
}

public sealed class GeminiClientTests
{
    private static SanitizedPayload Payload()
    {
        var p = new Pseudonymizer(Guid.NewGuid());
        return p.Sanitize("虛構案情：轉帳100元。", [new SensitiveSpan(3, 5, "person-a")]);
    }

    private static GeminiClient Client(FakeHandler handler, string key = "test-key") =>
        new(new HttpClient(handler), () => key);

    private static HttpResponseMessage Ok(string text) =>
        new(HttpStatusCode.OK) { Content = new StringContent("{\"candidates\":[{\"content\":{\"parts\":[{\"text\":" + System.Text.Json.JsonSerializer.Serialize(text) + "}]}}]}", Encoding.UTF8, "application/json") };

    [Fact]
    public async Task ValidResponsePassesContractAndNeverContainsOriginalText()
    {
        var payload = Payload();
        string sanitized = payload.Text;
        string draft = "{\"candidates\":[{\"offense\":\"詐欺（條號待查）\",\"status\":\"unknown\",\"reasonsFor\":\"待查\",\"reasonsAgainst\":\"待查\",\"elements\":[{\"element\":\"施用詐術\",\"status\":\"Unknown\",\"inference\":\"SourceMissing\",\"support\":\"（無）\",\"against\":\"（無）\",\"basisQuotes\":[]}]}],\"evidenceGaps\":[{\"category\":\"ProcedureCheck\",\"text\":\"核對受理筆錄是否記載\"}],\"requiresHumanReview\":true}";
        var handler = new FakeHandler(_ => Ok(draft));
        var client = Client(handler);
        var result = await client.GenerateAnalysisAsync("gemini-2.5-flash", payload, "測試系統指令", CancellationToken.None);
        Assert.Contains("[P-", sanitized);
        Assert.DoesNotContain("轉帳100元", result.DraftJson);
        Assert.DoesNotContain("轉帳100元", handler.LastBody!);
        using var sent = System.Text.Json.JsonDocument.Parse(handler.LastBody!);
        string system = sent.RootElement.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!;
        string content = sent.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
        Assert.Equal("測試系統指令", system);
        Assert.Contains("[P-", content);
        Assert.DoesNotContain("轉帳100元", content);
        Assert.Equal("gemini-2.5-flash", result.Model);
        Assert.NotEqual("", result.OutputSha256);
        AnalysisContract.Validate(draft, sanitized);
    }

    [Fact]
    public async Task FabricatedQuoteOutsideSanitizedInputIsRejected()
    {
        var payload = Payload();
        string draft = "{\"candidates\":[{\"offense\":\"詐欺（條號待查）\",\"status\":\"unknown\",\"reasonsFor\":\"\",\"reasonsAgainst\":\"\",\"elements\":[{\"element\":\"施用詐術\",\"status\":\"Unknown\",\"inference\":\"ConfirmedFact\",\"support\":\"\",\"against\":\"\",\"basisQuotes\":[\"不存在的引文\"]}]}],\"evidenceGaps\":[],\"requiresHumanReview\":true}";
        var client = Client(new FakeHandler(_ => Ok(draft)));
        await Assert.ThrowsAsync<AiResponseInvalidException>(() => client.GenerateAnalysisAsync("gemini-2.5-flash", payload, "指令", CancellationToken.None));
    }

    [Fact]
    public async Task HttpErrorDoesNotFallBackToSendingAnythingElse()
    {
        var payload = Payload();
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        var client = Client(handler);
        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => client.GenerateAnalysisAsync("gemini-2.5-flash", payload, "指令", CancellationToken.None));
        Assert.Equal(429, ex.HttpStatus);
    }

    [Fact]
    public async Task MissingKeyAndBadModelAreRefusedBeforeAnyCall()
    {
        var payload = Payload();
        var noKey = new GeminiClient(new HttpClient(new FakeHandler(_ => Ok("{}"))), () => "");
        await Assert.ThrowsAsync<AiUnavailableException>(() => noKey.GenerateAnalysisAsync("gemini-2.5-flash", payload, "指令", CancellationToken.None));
        var handler = new FakeHandler(_ => Ok("{}"));
        await Assert.ThrowsAsync<ArgumentException>(() => Client(handler).GenerateAnalysisAsync("bad model!", payload, "指令", CancellationToken.None));
        Assert.Null(handler.LastBody);
    }
}
