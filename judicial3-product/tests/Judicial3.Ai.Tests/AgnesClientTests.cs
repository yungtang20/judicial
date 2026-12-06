using System.Net;
using System.Text;
using System.Text.Json;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

public sealed class AgnesClientTests
{
    private sealed class StubHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
    }

    [Fact]
    public async Task AgnesUsesItsProviderIdentityAndOpenAiEnvelope()
    {
        const string draft = "{\"requiresHumanReview\":true,\"questions\":[]}";
        string body = JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = draft } } } });
        var client = new AgnesClient(new HttpClient(new StubHandler(body)), () => "test-key");
        var payload = new Pseudonymizer(Guid.NewGuid()).Sanitize("虛構案情", []);

        AiResult result = await client.GenerateQuestionsAsync("agnes-2.5-flash", payload, "指令", CancellationToken.None);

        Assert.Equal(EgressProviders.Agnes, client.ProviderName);
        Assert.Equal(draft, result.DraftJson);
    }

    [Fact]
    public async Task AgnesNormalizesEquivalentSingleQuoteStringBeforeValidation()
    {
        const string draft = """
            {"requiresHumanReview":true,"candidates":[{"offense":"test","status":"unknown","reasonsFor":"","reasonsAgainst":"","elements":[{"element":"test","status":"Unknown","inference":"AiInference","support":"","against":"","basisQuotes":"虛構案情"}]}],"evidenceGaps":[]}
            """;
        string body = JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = draft } } } });
        var client = new AgnesClient(new HttpClient(new StubHandler(body)), () => "test-key");
        var payload = new Pseudonymizer(Guid.NewGuid()).Sanitize("虛構案情", []);

        AiResult result = await client.GenerateAnalysisAsync("agnes-3.0-flash", payload, "指令", CancellationToken.None);

        using var document = JsonDocument.Parse(result.DraftJson);
        JsonElement quotes = document.RootElement.GetProperty("candidates")[0].GetProperty("elements")[0].GetProperty("basisQuotes");
        Assert.Equal(JsonValueKind.Array, quotes.ValueKind);
        Assert.Equal("虛構案情", quotes[0].GetString());
    }

    [Fact]
    public async Task AgnesNormalizesEmptyOptionalLegalArticleKeyAsOmitted()
    {
        const string draft = """
            {"requiresHumanReview":true,"candidates":[{"offense":"test","status":"unknown","reasonsFor":"","reasonsAgainst":"","elements":[{"element":"test","status":"Unknown","inference":"SourceMissing","support":"","against":"","basisQuotes":[],"legalArticleKey":""}]}],"evidenceGaps":[]}
            """;
        string body = JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = draft } } } });
        var client = new AgnesClient(new HttpClient(new StubHandler(body)), () => "test-key");
        var payload = new Pseudonymizer(Guid.NewGuid()).Sanitize("虛構案情", []);

        AiResult result = await client.GenerateAnalysisAsync("agnes-3.0-flash", payload, "指令", CancellationToken.None);

        using var document = JsonDocument.Parse(result.DraftJson);
        JsonElement element = document.RootElement.GetProperty("candidates")[0].GetProperty("elements")[0];
        Assert.False(element.TryGetProperty("legalArticleKey", out _));
    }

    [Fact]
    public void AgnesRejectsANonAllowlistedHost()
    {
        Assert.Throws<AiUnavailableException>(() => new AgnesClient(
            new HttpClient(), () => "test-key", "https://example.com/v1/chat/completions"));
    }
}
