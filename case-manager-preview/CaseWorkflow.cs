
using System.Text;
namespace CaseManagerPreview;

/// <summary>All actions here work on local records only. No AI network or OCR dependencies.</summary>
public static class CaseWorkflow
{
    public static LegalIssue AddLegalIssue(CaseRecord c, Guid personId, string offense, string lawArticles)
    {
        if (c.IsArchived) throw new InvalidOperationException("封存案件不可修改。");
        if (!c.People.Any(p => p.Id == personId)) throw new ArgumentException("人物不存在。");
        if (string.IsNullOrWhiteSpace(offense)) throw new ArgumentException("請輸入候選罪名。");
        var item = new LegalIssue { PersonId = personId, Offense = offense.Trim(), LawArticles = lawArticles.Trim() };
        c.LegalIssues.Add(item);
        return item;
    }

    public static void ConfirmLegalIssue(LegalIssue issue)
    {
        if (string.IsNullOrWhiteSpace(issue.LawArticles)) throw new InvalidOperationException("法條未填寫。");
        if (issue.Elements.Count == 0) throw new InvalidOperationException("必須先列出構成要件。");
        if (issue.Elements.Any(e => string.IsNullOrWhiteSpace(e.ElementName)
            || string.IsNullOrWhiteSpace(e.Assessment)
            || string.IsNullOrWhiteSpace(e.Rationale)
            || ((!string.IsNullOrWhiteSpace(e.SupportingFacts) || !string.IsNullOrWhiteSpace(e.OpposingFacts))
                && (string.IsNullOrWhiteSpace(e.ExactSourceQuote) || string.IsNullOrWhiteSpace(e.Citation)))))
            throw new InvalidOperationException("各構成要件的評估與理由必須填寫。");
        issue.Confirmed = true;
        issue.ConfirmedUtc = DateTime.UtcNow;
    }

    public static InterviewSession AddInterview(CaseRecord c, Guid personId, string role, string date)
    {
        if (c.IsArchived) throw new InvalidOperationException("封存案件不可修改。");
        if (!c.People.Any(p => p.Id == personId)) throw new ArgumentException("人物不存在。");
        if (string.IsNullOrWhiteSpace(role)) throw new ArgumentException("請選擇筆錄角色。");
        int count = c.Interviews.Count(i => i.PersonId == personId && i.Role == role);
        var record = new InterviewSession { PersonId = personId, Role = role, InterviewDate = date, SessionNumber = count + 1 };
        c.Interviews.Add(record);
        return record;
    }

    public static void CompleteInterview(InterviewSession interview)
    {
        if (interview.Status == "由其他同事製作")
            throw new InvalidOperationException("其他同事製作的筆錄不可冒充本機完成筆錄。");
        if (interview.Questions.Count == 0 || interview.Questions.Any(q =>
            q.ActuallyAsked && string.IsNullOrWhiteSpace(q.Answer)))
            throw new InvalidOperationException("筆錄沒有問答，或已有實際提問但答案尚未登錄。");
        if (string.IsNullOrWhiteSpace(interview.InterviewDate))
            throw new InvalidOperationException("實際筆錄日期不可空白。");
        interview.Status = "已完成筆錄";
        interview.CompletedUtc = DateTime.UtcNow;
    }

    public static string ComposeBrief(CaseRecord c, string kind)
    {
        if (kind is not ("受理" or "破獲")) throw new ArgumentException("條陳種類不正確。");
        var b = new StringBuilder();
        b.Append(kind).AppendLine("案件條陳（可編輯草稿）");
        b.Append("案件名稱：").AppendLine(c.Name);
        if (!string.IsNullOrWhiteSpace(c.TransferNumber))
            b.Append("移送書號：").AppendLine(c.TransferNumber);
        b.AppendLine().AppendLine("一、案情摘要").AppendLine(c.Summary);
        b.AppendLine().AppendLine("二、相關人員及陳述");
        foreach (PersonRecord p in c.People)
        {
            var interviews = c.Interviews.Where(x => x.PersonId == p.Id &&
               (kind == "破獲" || (x.Role != "涉嫌人" && x.Role != "犯罪嫌疑人"))).ToList();
            if (kind == "受理" && p.Relationship.Contains("涉嫌人", StringComparison.Ordinal) && interviews.Count == 0) continue;
            b.Append(p.Name).Append("（").Append(p.Relationship).AppendLine("）");
            if (!string.IsNullOrWhiteSpace(p.CaseStatement)) b.AppendLine(p.CaseStatement);
            foreach (var interview in interviews)
            {
                b.Append("〔").Append(interview.Role).Append(' ')
                 .Append(interview.InterviewDate).Append(" 第").Append(interview.SessionNumber).Append("次")
                 .Append(interview.Status).AppendLine("〕");
                if (interview.Status == "由其他同事製作")
                {
                    if (!string.IsNullOrWhiteSpace(interview.ExcerptProvenance))
                        b.Append("摘錄來源：").AppendLine(interview.ExcerptProvenance);
                    if (!string.IsNullOrWhiteSpace(interview.ColleagueExcerpt))
                        b.AppendLine(interview.ColleagueExcerpt);
                    continue;
                }
                if (interview.Status != "已完成筆錄") continue;
                foreach (var qa in interview.Questions.Where(q => q.CaseRelevance == "本案相關" && q.ActuallyAsked))
                {
                    b.Append("問：").AppendLine(qa.Question);
                    b.Append("答：").AppendLine(qa.Answer);
                }
            }
        }
        b.AppendLine().AppendLine("三、待查明事項（承辦人自行補充）");
        return b.ToString();
    }

    public static BriefDraft GetOrCreateBrief(CaseRecord c, string kind)
    {
        if (c.IsArchived) throw new InvalidOperationException("封存案件不可修改。");
        var brief = c.Briefs.FirstOrDefault(x => x.Kind == kind);
        if (brief is null)
        {
            brief = new BriefDraft { Kind = kind, Body = ComposeBrief(c, kind) };
            c.Briefs.Add(brief);
        }
        return brief;
    }

    public static void UpdateBrief(BriefDraft brief, string text)
    {
        if (brief.IsConfirmed)
        {
            brief.IsConfirmed = false;
            brief.Version++;
            brief.ConfirmedUtc = null;
        }
        brief.Body = text;
    }

    public static void ConfirmBrief(BriefDraft brief)
    {
        if (string.IsNullOrWhiteSpace(brief.Body)) throw new InvalidOperationException("條陳內容不能為空。");
        brief.IsConfirmed = true;
        brief.ConfirmedUtc = DateTime.UtcNow;
        brief.History.Add(new BriefHistory { Version = brief.Version, Body = brief.Body, ConfirmedUtc = brief.ConfirmedUtc.Value });
    }
}
