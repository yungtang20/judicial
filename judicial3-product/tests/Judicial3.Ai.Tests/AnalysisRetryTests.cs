using System.Net;
using System.Text;
using System.Text.Json;
using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

/// <summary>每次確認僅授權一次送出；無效模型回應不得觸發自動重送。</summary>
public sealed class AnalysisRetryTests
{
    private const string CaseText = "虛構案情：甲在超商拿取貨品未結帳，店員發現後報警。";

    private sealed class CountingHandler(Func<int, string> bodyForCall, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        private readonly List<string> bodies = [];
        private readonly List<string> hosts = [];
        public int Calls => bodies.Count;
        public IReadOnlyList<string> Bodies => bodies;
        public IReadOnlyList<string> Hosts => hosts;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
            hosts.Add(request.RequestUri?.Host ?? "");
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(bodyForCall(bodies.Count), Encoding.UTF8, "application/json"),
            };
        }
    }

    private sealed class FailingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            throw new HttpRequestException("虛構敏感字串");
        }
    }

    private static SanitizedPayload Payload() => new Pseudonymizer(Guid.NewGuid()).Sanitize(CaseText, []);

    private static string ValidDraft() => """
        {"requiresHumanReview":true,"candidates":[{"offense":"竊盜罪（刑法第320條第1項）","status":"unknown","reasonsFor":"意圖待證","reasonsAgainst":"待查","elements":[{"element":"不法所有意圖","status":"Unknown","inference":"SourceMissing","support":"（無）","against":"（無）","basisQuotes":[]},{"element":"竊取行為","status":"Satisfied","inference":"ConfirmedFact","support":"拿取貨品未結帳","against":"（無）","basisQuotes":["在超商拿取貨品未結帳"]}]}],"evidenceGaps":[{"category":"SubjectiveEvidence","text":"查證是否有不法所有意圖"},{"category":"ObjectiveTrace","text":"調取超商監視器比對結帳時段"}]}
        """;

    private static string FabricatedQuoteDraft() => """
        {"requiresHumanReview":true,"candidates":[{"offense":"竊盜罪（刑法第320條第1項）","status":"true","reasonsFor":"已交付","reasonsAgainst":"","elements":[{"element":"竊取行為","status":"Satisfied","inference":"ConfirmedFact","support":"店員交付","against":"（無）","basisQuotes":["店員主動交付財物"]}]}],"evidenceGaps":[]}
        """;

    private static string GeminiEnvelope(string text) =>
        "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":" + JsonSerializer.Serialize(text) + "}]}}]}";

    private static string NvidiaEnvelope(string text) =>
        "{\"choices\":[{\"message\":{\"content\":" + JsonSerializer.Serialize(text) + "}}]}";

    private static GeminiClient Gemini(CountingHandler handler) => new(new HttpClient(handler), () => "test-key");

    private static NvidiaClient Nvidia(CountingHandler handler) => new(new HttpClient(handler), () => "test-key");

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task InvalidAnalysisDoesNotCauseSecondRequest(bool nvidia, bool fabricatedQuote)
    {
        string invalid = fabricatedQuote ? FabricatedQuoteDraft() : "這不是 JSON";
        var handler = new CountingHandler(call => nvidia
            ? NvidiaEnvelope(call == 1 ? invalid : ValidDraft())
            : GeminiEnvelope(call == 1 ? invalid : ValidDraft()));

        await Assert.ThrowsAsync<AiResponseInvalidException>(() => nvidia
            ? Nvidia(handler).GenerateAnalysisAsync("meta/test-model", Payload(), "指令", CancellationToken.None)
            : Gemini(handler).GenerateAnalysisAsync("gemini-2.5-flash", Payload(), "指令", CancellationToken.None));

        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TransportFailureDoesNotExposeExceptionContentOrRetry(bool nvidia)
    {
        var handler = new FailingHandler();
        using var http = new HttpClient(handler);
        IAiClient client = nvidia ? new NvidiaClient(http, () => "test-key") : new GeminiClient(http, () => "test-key");
        var error = await Assert.ThrowsAsync<AiUnavailableException>(() =>
            client.GenerateAnalysisAsync(nvidia ? "meta/test-model" : "gemini-2.5-flash", Payload(), "指令", CancellationToken.None));
        Assert.DoesNotContain("虛構敏感字串", error.Message);
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, 429)]
    [InlineData(HttpStatusCode.ServiceUnavailable, 503)]
    public async Task HttpFailureIsNotRetried(HttpStatusCode status, int expectedStatus)
    {
        var payload = Payload();
        var handler = new CountingHandler(_ => "{}", status);

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(
            () => Gemini(handler).GenerateAnalysisAsync("gemini-2.5-flash", payload, "指令", CancellationToken.None));

        Assert.Equal(expectedStatus, ex.HttpStatus);
        Assert.Equal(1, handler.Calls);
    }
}
