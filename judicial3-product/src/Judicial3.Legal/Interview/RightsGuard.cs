using System.Text;

namespace Judicial3.Legal.Interview;

/// <summary>保守的語彙暫停訊號，不是權利或語意的法律判斷。</summary>
public static class RightsGuard
{
    private static readonly string[] Terms =
    [
        "緘默", "沉默", "不回答", "拒絕回答", "不願回答", "不想回答", "不作答", "不願作答", "不想作答",
        "拒絕陳述", "不願陳述", "不想陳述", "停止詢問", "不再回答", "別再問", "不要再問",
        "拒絕作證", "不願作證", "不想作證", "不作證",
        "律師", "辯護人", "法律扶助", "法扶",
        "改列被告", "轉為被告", "變成嫌疑人", "成為嫌疑人", "被列嫌疑人", "改列嫌疑人", "身分轉換", "身份轉換",
    ];

    public static bool PossibleRightsExercise(string? answer)
    {
        if (answer is null) return false;
        string normalized = Normalize(answer);
        foreach (string term in Terms)
        {
            if (normalized.Contains(term, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    private static string Normalize(string value)
    {
        string formKc = value.Normalize(NormalizationForm.FormKC);
        var builder = new StringBuilder(formKc.Length);
        foreach (char character in formKc)
        {
            if (char.IsWhiteSpace(character) || character is '\u200b' or '\u200c' or '\u200d' or '\ufeff')
                continue;
            builder.Append(character);
        }
        return builder.ToString();
    }
}