using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

/// <summary>
/// ParseQuestionDraft 的行為透過 Desktop 層驗證；此處測 client 端 questions 路徑不跑 analysis 契約。
/// Desktop 的 GenerateQuestionsAsync 契約驗證（targetId 白名單、逐字引文、purpose 列舉、上限 12）
/// 在 E2E/整合層以 UiHarness 與 pipeline 覆蓋；此檔只驗證 client 不誤用 AnalysisContract。
/// </summary>
public sealed class QuestionsPathTests
{
    private sealed class StubHandler(Func<string> bodyProvider) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(bodyProvider(), System.Text.Encoding.UTF8, "application/json")
            });
    }

    private static SanitizedPayload Payload()
    {
        var p = new Pseudonymizer(Guid.NewGuid());
        return p.Sanitize("虛構案情：甲稱遭到毆打。", [new SensitiveSpan(5, 3, "victim-0")]);
    }

    private static string GeminiEnvelope(string text) =>
        "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":" + System.Text.Json.JsonSerializer.Serialize(text) + "}]}}]}";

    [Fact]
    public async Task QuestionsPathDoesNotEnforceAnalysisContract()
    {
        // questions 輸出沒有 candidates 欄位——若 client 誤跑 AnalysisContract 會拋例外
        var payload = Payload();
        string questionDraft = "{\"requiresHumanReview\":true,\"questions\":[{\"targetId\":\"00000000-0000-0000-0000-000000000001\",\"text\":\"請說明經過。\",\"purpose\":\"釐清事實\",\"basisQuotes\":[\"遭到毆打\"]}]}";
        var client = new GeminiClient(new HttpClient(new StubHandler(() => GeminiEnvelope(questionDraft))), () => "k");
        var result = await client.GenerateQuestionsAsync("gemini-2.5-flash", payload, "指令", CancellationToken.None);
        Assert.Equal(questionDraft, result.DraftJson);
    }

    [Fact]
    public async Task NvidiaQuestionsPathDoesNotEnforceAnalysisContract()
    {
        var payload = Payload();
        string questionDraft = "{\"requiresHumanReview\":true,\"questions\":[]}";
        string body = System.Text.Json.JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { content = questionDraft } } }
        });
        var client = new NvidiaClient(new HttpClient(new StubHandler(() => body)), () => "k");
        var result = await client.GenerateQuestionsAsync("meta/test-model", payload, "指令", CancellationToken.None);
        Assert.Equal(questionDraft, result.DraftJson);
    }
}
