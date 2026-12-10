using Judicial3.Ai;
using Xunit;

namespace Judicial3.Ai.Tests;

/// <summary>I-04/PRIV-005 部分：自動偵測格式（電話/Email/身分證字號）遮蔽與還原往返。</summary>
public sealed class PrivacyGatewayAutoMaskTests
{
    private static PrivacyGateway Gateway() => new(Guid.NewGuid());

    [Fact]
    public void PhoneEmailAndNationalIdFormatsAreMaskedAndRestorable()
    {
        var gateway = Gateway();
        string text = "聯絡電話 0912345678，信箱 abc@example.com，身分證 A123456789，再撥 0912345678。";
        var (payload, context) = gateway.BuildPayload(text, []);
        Assert.DoesNotContain("0912345678", payload.Text);
        Assert.DoesNotContain("abc@example.com", payload.Text);
        Assert.DoesNotContain("A123456789", payload.Text);
        Assert.Equal(text, gateway.Restore(payload.Text, context));
        // 同一號碼兩次出現得同一記號（記號順序：電話、信箱、身分證、電話再現）。
        string[] segments = payload.Text.Split("[P-");
        Assert.Equal(segments[1].Split(']')[0], segments[4].Split(']')[0]);
    }

    [Fact]
    public void ParticipantSpanWinsOverOverlappingAutoMatch()
    {
        var gateway = Gateway();
        string text = "abc@x.com 聯絡";
        var (payload, context) = gateway.BuildPayload(text, [new ParticipantHint("abc", "Victim", Guid.NewGuid())]);
        Assert.DoesNotContain("abc", payload.Text);
        Assert.Contains("@x.com", payload.Text); // 自動 Email span 與參與者重疊，參與者優先
        Assert.Equal(text, gateway.Restore(payload.Text, context));
    }

    [Fact]
    public void PlateCaseNumberAndLongDigitFormatsAreMaskedAndRestorable()
    {
        var gateway = Gateway();
        string text = "車牌 ABC-1234，案號 115年度偵字第1234號，帳號 123456789012 與他聯絡。";
        var (payload, context) = gateway.BuildPayload(text, []);
        Assert.DoesNotContain("ABC-1234", payload.Text);
        Assert.DoesNotContain("115年度偵字第1234號", payload.Text);
        Assert.DoesNotContain("123456789012", payload.Text);
        Assert.Equal(text, gateway.Restore(payload.Text, context));
    }

    [Fact]
    public void AddressAndContextAccountAreMaskedButPlainAmountsRemain()
    {
        var gateway = Gateway();
        string text = "被害人住台北市中正區忠孝東路一段100號，匯款帳號 12345678，金額 5000 元。";
        var (payload, context) = gateway.BuildPayload(text, []);
        Assert.DoesNotContain("忠孝東路", payload.Text);
        Assert.DoesNotContain("12345678", payload.Text);
        Assert.Contains("5000", payload.Text); // 無上下文的短數字（金額）不遮蔽，避免誤傷
        Assert.Equal(text, gateway.Restore(payload.Text, context));
    }

    [Fact]
    public void AdministrativeDistrictAddressWithoutRoadIsMasked()
    {
        var gateway = Gateway();
        string text = "嫌疑人住台中市西屯區附近，金額 5000 元。";
        var (payload, context) = gateway.BuildPayload(text, []);
        Assert.DoesNotContain("台中市西屯區", payload.Text);
        Assert.Contains("5000", payload.Text); // 金額不受行政區 pattern 影響
        Assert.Equal(text, gateway.Restore(payload.Text, context));
    }

    [Fact]
    public void LimitationsDiscloseAutoDetectionScope()
    {
        Assert.Contains("電話", EgressLimitations.RegisteredNamesOnly);
        Assert.Contains("自動偵測", EgressLimitations.RegisteredNamesOnly);
        Assert.Contains("不在自動遮蔽範圍", EgressLimitations.RegisteredNamesOnly);
        Assert.Contains("行政區", EgressLimitations.RegisteredNamesOnly);
    }

    [Fact]
    public void PrepareEgressPreviewCarriesResidualLimitationStatement()
    {
        var gateway = Gateway();
        var scope = new EgressScope(EgressDataClasses.Analysis, EgressProviders.Gemini,
            new HashSet<string>(StringComparer.Ordinal) { "案情" });
        var (preview, _, _) = gateway.PrepareEgress("虛構案情：金額 5000 元。", [], scope);
        Assert.Contains(preview.Limitations,
            statement => statement.Contains("不在自動遮蔽範圍", StringComparison.Ordinal));
    }
}
