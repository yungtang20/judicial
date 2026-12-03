namespace CaseManagerPreview;

/// <summary>
/// Offline, non-AI editing scaffolds from confirmed human legal elements.
/// Not a substitute for verified source-based intelligent questions or statutory notices.
/// </summary>
public static class QuestionScaffolder
{
    public static int AddFromConfirmedElements(CaseRecord c, InterviewSession session)
    {
        if (c.IsArchived) throw new InvalidOperationException("封存案件不可修改。");
        if (session.Status != "草稿") throw new InvalidOperationException("不可新增問句到已完成或同事製作的筆錄。");
        var person = c.People.FirstOrDefault(p => p.Id == session.PersonId);
        if (person is null) throw new InvalidOperationException("筆錄人物不存在。");
        var issues = c.LegalIssues.Where(i => i.Confirmed &&
            ((session.Role == "涉嫌人" || session.Role == "犯罪嫌疑人") ? i.PersonId == session.PersonId : true))
            .ToList();
        int added = 0;
        var keys = new HashSet<string>(session.Questions.Select(x => x.LegalElement.Trim()), StringComparer.Ordinal);
        foreach (var issue in issues)
        foreach (LegalElement element in issue.Elements)
        {
            string elementName = element.ElementName.Trim();
            if (elementName.Length == 0 || !keys.Add(elementName)) continue;
            session.Questions.Add(new InterviewQA
            {
                Offense = issue.Offense,
                LegalElement = elementName,
                Reason = "依已確認之人工構成要件草稿提示；理由：" + element.Rationale +
                    "。本問句未經 AI 生成或法源驗證，請人工依個別陳述與權利告知修訂。",
                Question = "關於「" + elementName + "」，請依你所知說明相關經過、時間、地點及可供查證的資料？",
                Answer = "",
                ActuallyAsked = false,
                CaseRelevance = "本案相關"
            });
            added++;
        }
        return added;
    }
}
