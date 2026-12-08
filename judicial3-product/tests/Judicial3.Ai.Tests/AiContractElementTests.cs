using Judicial3.Ai;
using Xunit;

namespace Judicial3.Ai.Tests;

/// <summary>
/// 票 02：元素級構成要件契約（AnalysisContract v2）的負向驗證。
/// 捏造引文、越界 enum、ConfirmedFact 缺引文、SourceMissing 帶引文、elements 空等，皆須整份拒收。
/// </summary>
public sealed class AiContractElementTests
{
    private const string Sanitized = "虛構案情：甲在超商拿取貨品未結帳。";

    private static string Element(string status = "Unknown", string inference = "SourceMissing",
        object? quotes = null, string offense = "竊盜罪（刑法第320條第1項）", string candStatus = "unknown",
        string gapCategory = "SubjectiveEvidence", string gapText = "查證意圖")
    {
        string quotesJson = quotes is string q ? "[\"" + q + "\"]" : "[]";
        return """
            {"requiresHumanReview":true,"candidates":[{"offense":"OFFENSE","status":"CSTATUS","reasonsFor":"","reasonsAgainst":"","elements":[{"element":"要件","status":"ESTATUS","inference":"EINF","support":"","against":"","basisQuotes":EQS}]}],"evidenceGaps":[{"category":"GCAT","text":"GTEXT"}]}
            """.Replace("OFFENSE", offense.ToString()!).Replace("CSTATUS", candStatus.ToString()!)
              .Replace("ESTATUS", status.ToString()!).Replace("EINF", inference.ToString()!)
              .Replace("EQS", quotesJson).Replace("GCAT", gapCategory.ToString()!).Replace("GTEXT", gapText.ToString()!);
    }

    [Fact]
    public void NonObjectCandidateIsRejectedAsInvalidResponse()
    {
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(
            """{"requiresHumanReview":true,"candidates":[null],"evidenceGaps":[]}""", Sanitized));
    }

    [Fact]
    public void MissingElementsArrayIsRejected()
    {
        string json = """{"requiresHumanReview":true,"candidates":[{"offense":"竊盜罪（刑法第320條第1項）","status":"unknown","reasonsFor":"","reasonsAgainst":"","elements":[]}],"evidenceGaps":[]}""";
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(json, Sanitized));
    }

    [Fact]
    public void EmptyElementsIsRejected()
    {
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(
            """{"requiresHumanReview":true,"candidates":[{"offense":"x","status":"unknown","elements":[]}],"evidenceGaps":[]}""",
            Sanitized));
    }

    [Fact]
    public void OutOfRangeElementStatusIsRejected()
    {
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(Element(status: "Maybe"), Sanitized));
    }

    [Fact]
    public void OutOfRangeInferenceIsRejected()
    {
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(Element(inference: "Guess"), Sanitized));
    }

    [Fact]
    public void ConfirmedFactNonUnknownWithoutQuoteIsRejected()
    {
        // 直接引自輸入（ConfirmedFact）且非 Unknown 要件，必須附至少一筆引文。
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(Element(status: "Satisfied", inference: "ConfirmedFact", quotes: null), Sanitized));
    }

    [Fact]
    public void ConfirmedFactWithValidQuotePasses()
    {
        // 「拿取貨品未結帳」是 Sanitized 的逐字子串。
        string json = Element(status: "Satisfied", inference: "ConfirmedFact", quotes: "拿取貨品未結帳");
        var parsed = AnalysisContract.Parse(json, Sanitized);
        Assert.Equal("Satisfied", parsed.Candidates[0].Elements[0].Status);
        Assert.Contains("拿取貨品未結帳", parsed.Candidates[0].Elements[0].BasisQuotes);
    }

    [Fact]
    public void FabricatedElementQuoteIsRejected()
    {
        string json = Element(status: "Satisfied", inference: "ConfirmedFact", quotes: "根本不存在的文字");
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(json, Sanitized));
    }

    [Fact]
    public void SourceMissingWithQuotesIsRejected()
    {
        // 輸入欠缺（SourceMissing）要件不得附引文。
        string json = Element(status: "Unknown", inference: "SourceMissing", quotes: "拿取貨品未結帳");
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(json, Sanitized));
    }

    [Fact]
    public void InvalidCandidateStatusIsRejected()
    {
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(Element(candStatus: "maybe"), Sanitized));
    }

    [Fact]
    public void InvalidGapCategoryIsRejected()
    {
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(Element(gapCategory: "WrongCat"), Sanitized));
    }

    [Fact]
    public void MoreThanEightGapsIsRejected()
    {
        string json = """
            {"requiresHumanReview":true,"candidates":[{"offense":"x","status":"unknown","elements":[{"element":"e","status":"Unknown","inference":"SourceMissing","basisQuotes":[]}]}],"evidenceGaps":[
            {"category":"SubjectiveEvidence","text":"a"},{"category":"SubjectiveEvidence","text":"b"},{"category":"SubjectiveEvidence","text":"c"},
            {"category":"SubjectiveEvidence","text":"d"},{"category":"SubjectiveEvidence","text":"e"},{"category":"SubjectiveEvidence","text":"f"},
            {"category":"SubjectiveEvidence","text":"g"},{"category":"SubjectiveEvidence","text":"h"},{"category":"SubjectiveEvidence","text":"i"}]}
            """;
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(json, Sanitized));
    }

    [Fact]
    public void MoreThanEightElementsIsRejected()
    {
        string eight = string.Join(",", Enumerable.Range(0, 9).Select(_ =>
            """{"element":"e","status":"Unknown","inference":"SourceMissing","basisQuotes":[]}"""));
        string json = """{"requiresHumanReview":true,"candidates":[{"offense":"x","status":"unknown","elements":[ELEMENTS]}],"evidenceGaps":[]}"""
            .Replace("ELEMENTS", eight);
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(json, Sanitized));
    }
}
