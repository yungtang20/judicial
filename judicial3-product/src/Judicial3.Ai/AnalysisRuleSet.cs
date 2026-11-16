using System.Text;

namespace Judicial3.Ai;

/// <summary>
/// 案情分析正式 prompt 的單一事實來源。規則文字存放於 <c>Rules/analysis-prompt.txt</c>，
/// 建置時內嵌為此組件的資源；評測管線以同一檔案渲染 prompt
/// （<c>evaluation/round0/pipeline/analysis-ruleset.mjs</c>），因此產品與評測不會各自持有第二份規則。
/// 模板以 {{INPUT_NOTE}} 標示輸入來源說明：產品輸入已假名化，評測管線輸入為案件來源原文。
/// </summary>
public static class AnalysisRuleSet
{
    private const string ResourceName = "Judicial3.Ai.Rules.analysis-prompt.txt";

    /// <summary>模板中輸入來源說明的佔位符（渲染後不得殘留）。</summary>
    public const string InputNotePlaceholder = "{{INPUT_NOTE}}";

    /// <summary>已假名化輸入（產品路徑）的輸入來源說明。</summary>
    public const string PseudonymizedInputNote = "輸入是已假名化的案件來源文字（人名已替換為 [P-XXX] 記號）。";

    /// <summary>未假名化輸入（評測管線的黃金案例原文）的輸入來源說明。</summary>
    public const string PlainInputNote = "輸入是案件來源文字。";

    private static readonly string Template = LoadTemplate();

    /// <summary>共用規則模板原文（換行統一為 \n；供測試與評測雜湊比對）。</summary>
    public static string SharedTemplate => Template;

    /// <summary>產品正式分析 prompt：假名化輸入說明加上共用規則。</summary>
    public static string AnalysisSystemPrompt => Render(PseudonymizedInputNote);

    /// <summary>規則版本（ai_operation 稽核用）；prompt 契約升級時必須改值，舊產物憑此辨別規則世代。</summary>
    public const string RuleVersion = "analysis-prompt-v3";

    /// <summary>以指定輸入來源說明渲染共用規則模板。</summary>
    public static string Render(string inputNote)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputNote);
        return Template.Replace(InputNotePlaceholder, inputNote, StringComparison.Ordinal);
    }

    private static string LoadTemplate()
    {
        using Stream? stream = typeof(AnalysisRuleSet).Assembly.GetManifestResourceStream(ResourceName);
        if (stream is null) throw new AiUnavailableException("Analysis rule resource is missing: " + ResourceName);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        // 換行正規化：checkout 的 CRLF/LF 差異不得改變送出的 prompt 內容。
        string template = reader.ReadToEnd().Replace("\r\n", "\n");
        if (!template.Contains(InputNotePlaceholder, StringComparison.Ordinal))
            throw new AiUnavailableException("Analysis rule template must contain " + InputNotePlaceholder + ".");
        return template;
    }
}
