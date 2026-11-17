using System.Text;
using System.Text.RegularExpressions;

namespace CaseManagerPreview;

public sealed record RedactionMark(int Start, int Length, string Replacement);
public sealed record PreviewResult(string Original, string Redacted, IReadOnlyList<RedactionMark> Marks, IReadOnlyList<string> Warnings);
internal sealed record RedactionRule(string Original, string Replacement, int Priority);
internal sealed record RedactionHit(int Start, int Length, string Replacement, int Priority);

public static class PrivacyEngine
{
    private static readonly Regex NationalId = new(@"(?<![A-Za-z0-9])[A-Z][12][0-9]{8}(?![0-9])", RegexOptions.Compiled);
    private static readonly Regex Mobile = new(@"(?<![0-9])(?:09[0-9]{8}|\+886[- ]?9[0-9]{8})(?![0-9])", RegexOptions.Compiled);
    private static readonly Regex Email = new(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", RegexOptions.Compiled);
    private static readonly Regex Phone = new(@"(?<![0-9])0[2-8][- ]?[0-9]{7,8}(?![0-9])", RegexOptions.Compiled);

    // Known Taiwan address starts anchored by a city/county; deliberately narrow, not a zero-leak guarantee.
    private static readonly Regex StreetAddress = new(
        @"(?:臺北市|台北市|新北市|桃園市|臺中市|台中市|臺南市|台南市|高雄市|基隆市|新竹市|嘉義市|新竹縣|苗栗縣|彰化縣|南投縣|雲林縣|嘉義縣|屏東縣|宜蘭縣|花蓮縣|臺東縣|台東縣|澎湖縣|金門縣|連江縣)[^\s，。；：\r\n]{1,55}?[0-9０-９一二三四五六七八九十百]+號(?:[0-9０-９一二三四五六七八九十百]+樓)?",
        RegexOptions.Compiled);
    private static readonly Regex AccountContext = new(
        @"(?:銀行帳號|匯款帳號|帳戶號碼|收款帳號|金融帳戶|銀行帳戶)[：:\s]*[0-9][0-9 -]{6,22}[0-9]",
        RegexOptions.Compiled);
    private static readonly Regex LineIdentifier = new(
        @"(?i:LINE(?:\s*ID)?)[：:\s]*[A-Za-z][A-Za-z0-9._-]{3,24}",
        RegexOptions.Compiled);


    public static string BuildOriginal(CaseRecord c)
    {
        var b = new StringBuilder();
        b.AppendLine("【本案案情摘要｜人工輸入，尚未核驗】").AppendLine(c.Summary ?? "");
        foreach (PersonRecord p in c.People)
        {
            b.AppendLine().Append(p.Name).Append("（").Append(p.Relationship).AppendLine("）案情說明｜人工輸入：")
             .AppendLine(p.CaseStatement ?? "");
        }
        // Only prior relevant, completed locally entered QAs or explicitly labeled colleague excerpts.
        // Never silently equate a manual excerpt with a verified original Word record.
        foreach (InterviewSession interview in c.Interviews)
        {
            PersonRecord? p = c.People.FirstOrDefault(x => x.Id == interview.PersonId);
            if (p is null) continue;
            b.AppendLine().Append(p.Name).Append("（").Append(interview.Role).Append(' ')
                .Append(interview.InterviewDate).Append(" 第").Append(interview.SessionNumber)
                .Append("次，").Append(interview.Status).AppendLine("）");
            if (interview.Status == "由其他同事製作")
            {
                b.Append("【他人筆錄之人工摘錄，未在本系統核驗 Word 原件；來源：")
                    .Append(interview.ExcerptProvenance).AppendLine("】");
                b.AppendLine(interview.ColleagueExcerpt);
            }
            else if (interview.Status == "已完成筆錄")
            {
                b.AppendLine("【本機人工標記完成之問答草稿，正式 Word 未核驗】");
                foreach (InterviewQA qa in interview.Questions.Where(x => x.ActuallyAsked && x.CaseRelevance == "本案相關"))
                {
                    b.Append("問：").AppendLine(qa.Question);
                    b.Append("答：").AppendLine(qa.Answer);
                }
            }
        }
        return b.ToString();
    }

    /// <summary>
    /// Secondary fail-closed scan of the final human-edited payload.
    /// Not a complete PII detector: a human must still check unregistered identities.
    /// </summary>
    public static IReadOnlyList<string> CheckResidualPii(CaseRecord c, string payload)
    {
        var warnings = new List<string>();
        if (string.IsNullOrWhiteSpace(payload)) { warnings.Add("待送出文字為空"); return warnings; }
        foreach (PersonRecord p in c.People)
        {
            if (!string.IsNullOrWhiteSpace(p.Name) && payload.Contains(p.Name.Trim(), StringComparison.Ordinal))
                warnings.Add("仍包含人物總表姓名");
            if (!string.IsNullOrWhiteSpace(p.NationalId) && payload.Contains(p.NationalId.Trim(), StringComparison.Ordinal))
                warnings.Add("仍包含人物總表身分證");
            if (!string.IsNullOrWhiteSpace(p.Phone) && payload.Contains(p.Phone.Trim(), StringComparison.Ordinal))
                warnings.Add("仍包含人物總表電話");
            if (!string.IsNullOrWhiteSpace(p.RegisteredAddress) && payload.Contains(p.RegisteredAddress.Trim(), StringComparison.Ordinal))
                warnings.Add("仍包含人物總表戶籍地");
            if (!string.IsNullOrWhiteSpace(p.CurrentAddress) && payload.Contains(p.CurrentAddress.Trim(), StringComparison.Ordinal))
                warnings.Add("仍包含人物總表現住地");
        }
        if (NationalId.IsMatch(payload)) warnings.Add("疑似身分證字號");
        if (Mobile.IsMatch(payload)) warnings.Add("疑似行動電話");
        if (Phone.IsMatch(payload)) warnings.Add("疑似市話");
        if (Email.IsMatch(payload)) warnings.Add("疑似電子郵件");
        if (StreetAddress.IsMatch(payload)) warnings.Add("疑似完整地址");
        if (AccountContext.IsMatch(payload)) warnings.Add("疑似金融帳號");
        if (LineIdentifier.IsMatch(payload)) warnings.Add("疑似 LINE 帳號");
        foreach (ManualCorrection correction in c.Corrections)
            if (correction.Original.Length >= 2 && payload.Contains(correction.Original, StringComparison.Ordinal))
                warnings.Add("仍包含已登記人工補漏原文");
        return warnings.Distinct(StringComparer.Ordinal).ToArray();
    }

    public static PreviewResult Create(CaseRecord c)
    {
        string raw = BuildOriginal(c);
        var warnings = new List<string>();
        var rules = new List<RedactionRule>();
        foreach (PersonRecord p in c.People)
        {
            if (!string.IsNullOrWhiteSpace(p.Name))
                rules.Add(new(p.Name.Trim(), p.Alias, 300));
            Add(rules, p.NationalId, "[身分證已遮蔽]", 200);
            Add(rules, p.Phone, "[電話已遮蔽]", 200);
            Add(rules, p.RegisteredAddress, "[地址已遮蔽]", 200);
            Add(rules, p.CurrentAddress, "[地址已遮蔽]", 200);
            Add(rules, p.BirthDate, "[出生日期已遮蔽]", 160);
        }
        foreach (var group in c.People.Where(p => !string.IsNullOrWhiteSpace(p.Name))
                     .GroupBy(p => p.Name.Trim(), StringComparer.Ordinal))
            if (group.Count() > 1)
                warnings.Add("同案存在同名人物「" + group.Key + "」：不可自行推定姓名與人物代稱的對應，請修正資料或重新確認。");
        foreach (ManualCorrection patch in c.Corrections)
            Add(rules, patch.Original, patch.Replacement, 400);

        var hits = new List<RedactionHit>();
        foreach (RedactionRule rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Original) || string.IsNullOrWhiteSpace(rule.Replacement)) continue;
            int offset = 0;
            while (offset < raw.Length)
            {
                int index = raw.IndexOf(rule.Original, offset, StringComparison.Ordinal);
                if (index < 0) break;
                hits.Add(new(index, rule.Original.Length, rule.Replacement, rule.Priority));
                offset = index + rule.Original.Length;
            }
        }
        AddRegex(hits, NationalId, raw, "[身分證已遮蔽]");
        AddRegex(hits, Mobile, raw, "[電話已遮蔽]");
        AddRegex(hits, Phone, raw, "[電話已遮蔽]");
        AddRegex(hits, Email, raw, "[Email已遮蔽]");
        AddRegex(hits, StreetAddress, raw, "[地址已遮蔽]");
        AddRegex(hits, AccountContext, raw, "[帳號已遮蔽]");
        AddRegex(hits, LineIdentifier, raw, "[LINE識別碼已遮蔽]");

        // Longest and highest-priority candidates win; no partial overlapping replacements.
        var occupied = new bool[raw.Length];
        var accepted = new List<RedactionHit>();
        foreach (RedactionHit h in hits.OrderByDescending(h => h.Priority)
                     .ThenByDescending(h => h.Length).ThenBy(h => h.Start))
        {
            bool overlap = false;
            for (int i = h.Start; i < h.Start + h.Length; i++)
                if (occupied[i]) { overlap = true; break; }
            if (overlap) continue;
            for (int i = h.Start; i < h.Start + h.Length; i++) occupied[i] = true;
            accepted.Add(h);
        }
        var output = new StringBuilder();
        var marks = new List<RedactionMark>();
        int cursor = 0;
        foreach (RedactionHit h in accepted.OrderBy(h => h.Start))
        {
            output.Append(raw, cursor, h.Start - cursor);
            int begin = output.Length;
            output.Append(h.Replacement);
            marks.Add(new(begin, h.Replacement.Length, h.Replacement));
            cursor = h.Start + h.Length;
        }
        output.Append(raw, cursor, raw.Length - cursor);
        return new(raw, output.ToString(), marks, warnings);
    }

    private static void Add(List<RedactionRule> rules, string? value, string replacement, int priority)
    {
        if (!string.IsNullOrWhiteSpace(value))
            rules.Add(new(value.Trim(), replacement, priority));
    }

    private static void AddRegex(List<RedactionHit> hits, Regex regex, string raw, string replacement)
    {
        foreach (Match m in regex.Matches(raw))
            hits.Add(new(m.Index, m.Length, replacement, 100));
    }

    // A single, unambiguous text substitution can be learned without exporting a raw excerpt.
    // Multi-site edits deliberately require explicit selection; never infer a global regex.
    public static bool TryLearnSingleEdit(CaseRecord c, string before, string after, out string message)
    {
        message = "";
        if (before == after) { message = "沒有可記憶的修改。"; return false; }
        int prefix = 0;
        while (prefix < Math.Min(before.Length, after.Length) && before[prefix] == after[prefix]) prefix++;
        int suffix = 0;
        while (suffix < before.Length - prefix && suffix < after.Length - prefix
               && before[before.Length - 1 - suffix] == after[after.Length - 1 - suffix]) suffix++;
        string original = before.Substring(prefix, before.Length - prefix - suffix);
        string replacement = after.Substring(prefix, after.Length - prefix - suffix);
        bool allowed = replacement.StartsWith("人物", StringComparison.Ordinal)
                       || replacement.StartsWith("第三人", StringComparison.Ordinal)
                       || (replacement.StartsWith("[", StringComparison.Ordinal) && replacement.EndsWith("]", StringComparison.Ordinal));
        if (original.Length < 2 || original.Length > 64 || replacement.Length == 0 || replacement.Length > 64
            || original.Contains('\n') || replacement.Contains('\n') || !allowed)
        {
            message = "無法安全判定這次修改是否為單一去識別化替換；請選取漏抓文字並使用「補抓所選」。";
            return false;
        }
        Remember(c, original, replacement);
        message = "本案已記住「" + original + "」的替換規則；重新預覽時會自動標黃。";
        return true;
    }

    public static void Remember(CaseRecord c, string original, string replacement)
    {
        if (string.IsNullOrWhiteSpace(original) || string.IsNullOrWhiteSpace(replacement))
            throw new ArgumentException("修正的原文與代稱不可空白。");
        c.Corrections.RemoveAll(x => string.Equals(x.Original, original, StringComparison.Ordinal));
        c.Corrections.Add(new ManualCorrection { Original = original, Replacement = replacement });
        c.UpdatedUtc = DateTime.UtcNow;
    }
}
