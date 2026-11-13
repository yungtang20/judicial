using System.Net;
using System.Text;
using System.Text.Json;
using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

/// <summary>
/// 票 02：模型輸出非 JSON 或結構損壞時，產品 AI 路徑以相同 prompt 與輸入自動重試 1 次；
/// HTTP 失敗（429/5xx）走既有 AiUnavailableException 路徑，不進入此重試（兩者互不取代）；
/// 重試耗盡時拋出明確失敗狀態，且呼叫端取得不到任何草稿（AnalysisContract.Validate 不鬆綁）。
/// </summary>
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

    private static SanitizedPayload Payload() => new Pseudonymizer(Guid.NewGuid()).Sanitize(CaseText, []);

    private static string ValidDraft() => """
        {"requiresHumanReview":true,"candidates":[{"offense":"竊盜罪（刑法第320條第1項）","status":"unknown","basisQuotes":["在超商拿取貨品未結帳"],"reasonsFor":"意圖待證","reasonsAgainst":"待查"}],"evidenceGaps":["調取超商監視器比對結帳時段"]}
        """;

    private static string FabricatedQuoteDraft() => """
        {"requiresHumanReview":true,"candidates":[{"offense":"竊盜罪（刑法第320條第1項）","status":"true","basisQuotes":["店員主動交付財物"],"reasonsFor":"已交付","reasonsAgainst":""}],"evidenceGaps":[]}
        """;

    private static string GeminiEnvelope(string text) =>
        "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":" + JsonSerializer.Serialize(text) + "}]}}]}";

    private static string NvidiaEnvelope(string text) =>
        "{\"choices\":[{\"message\":{\"content\":" + JsonSerializer.Serialize(text) + "}}]}";

    private static GeminiClient Gemini(CountingHandler handler) => new(new HttpClient(handler), () => "test-key");

    private static NvidiaClient Nvidia(CountingHandler handler) => new(new HttpClient(handler), () => "test-key");

    [Fact]
    public async Task NonJsonOutputIsRetriedOnceAndSucceeds()
    {
        var payload = Payload();
        string draft = ValidDraft();
        var handler = new CountingHandler(call => call == 1 ? GeminiEnvelope("抱歉，我無法提供分析。") : GeminiEnvelope(draft));

        AiResult result = await Gemini(handler).GenerateAnalysisAsync("gemini-2.5-flash", payload, "指令", CancellationToken.None);

        Assert.Equal(2, handler.Calls);
        Assert.Equal(draft, result.DraftJson);
        Assert.Equal(handler.Bodies[0], handler.Bodies[1]); // 重試以相同 prompt 與輸入送出
        Assert.All(handler.Hosts, host => Assert.Equal("generativelanguage.googleapis.com", host)); // 出站白名單不受重試影響
    }

    [Fact]
    public async Task StructurallyBrokenOutputIsRetriedOnceAndSucceeds()
    {
        var payload = Payload();
        string draft = ValidDraft();
        var handler = new CountingHandler(call => call == 1
            ? GeminiEnvelope("""{"requiresHumanReview":true,"evidenceGaps":[]}""")
            : GeminiEnvelope(draft));

        AiResult result = await Gemini(handler).GenerateAnalysisAsync("gemini-2.5-flash", payload, "指令", CancellationToken.None);

        Assert.Equal(2, handler.Calls);
        Assert.Equal(draft, result.DraftJson);
    }

    [Fact]
    public async Task NvidiaNonJsonOutputIsRetriedOnceAndSucceeds()
    {
        var payload = Payload();
        string draft = ValidDraft();
        var handler = new CountingHandler(call => call == 1 ? NvidiaEnvelope("以下為分析：見下。") : NvidiaEnvelope(draft));

        AiResult result = await Nvidia(handler).GenerateAnalysisAsync("meta/test-model", payload, "指令", CancellationToken.None);

        Assert.Equal(2, handler.Calls);
        Assert.Equal(draft, result.DraftJson);
        Assert.All(handler.Hosts, host => Assert.Equal("integrate.api.nvidia.com", host)); // 出站白名單不受重試影響
    }

    [Fact]
    public async Task RetryExhaustedThrowsClearFailureAndYieldsNoDraft()
    {
        var payload = Payload();
        var handler = new CountingHandler(_ => GeminiEnvelope("這不是 JSON"));

        var ex = await Assert.ThrowsAsync<AiResponseInvalidException>(
            () => Gemini(handler).GenerateAnalysisAsync("gemini-2.5-flash", payload, "指令", CancellationToken.None));

        Assert.Equal(2, handler.Calls); // 只重試 1 次，不得無限重試
        Assert.Contains("重試", ex.Message); // 明確失敗狀態，不得只回通用錯誤
    }

    [Fact]
    public async Task RetryDoesNotRelaxContractForFabricatedQuotes()
    {
        var payload = Payload();
        var handler = new CountingHandler(_ => GeminiEnvelope(FabricatedQuoteDraft()));

        await Assert.ThrowsAsync<AiResponseInvalidException>(
            () => Gemini(handler).GenerateAnalysisAsync("gemini-2.5-flash", payload, "指令", CancellationToken.None));

        Assert.Equal(2, handler.Calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, 429)]
    [InlineData(HttpStatusCode.ServiceUnavailable, 503)]
    public async Task HttpFailureIsNotRetriedByJsonRetryPath(HttpStatusCode status, int expectedStatus)
    {
        var payload = Payload();
        var handler = new CountingHandler(_ => "{}", status);

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(
            () => Gemini(handler).GenerateAnalysisAsync("gemini-2.5-flash", payload, "指令", CancellationToken.None));

        Assert.Equal(expectedStatus, ex.HttpStatus);
        Assert.Equal(1, handler.Calls); // HTTP 失敗不進入非 JSON 重試：快取退避與結構重試互不取代
    }
}
