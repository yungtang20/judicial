
namespace CaseManagerPreview;

public sealed class LegalIssue
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PersonId { get; set; }
    public string Offense { get; set; } = "";
    public string LawArticles { get; set; } = "";
    public string Opinion { get; set; } = "";
    public bool Confirmed { get; set; }
    public DateTime? ConfirmedUtc { get; set; }
    public List<LegalElement> Elements { get; set; } = new();
}

public sealed class LegalElement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ElementName { get; set; } = "";
    // 支持／不支持／欠缺證據／待釐清；不得以機率推論有罪。
    public string Assessment { get; set; } = "待釐清";
    public string SupportingFacts { get; set; } = "";
    public string OpposingFacts { get; set; } = "";
    public string MissingEvidence { get; set; } = "";
    public string ExactSourceQuote { get; set; } = "";
    public string Citation { get; set; } = "";
    public string Rationale { get; set; } = "";
}

public sealed class InterviewSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PersonId { get; set; }
    public string Role { get; set; } = "被害人";
    public string InterviewDate { get; set; } = "";
    public int SessionNumber { get; set; } = 1;
    // 草稿／已完成筆錄／由其他同事製作
    public string Status { get; set; } = "草稿";
    public string ColleagueExcerpt { get; set; } = "";
    public string ExcerptProvenance { get; set; } = "";
    public List<InterviewQA> Questions { get; set; } = new();
    public DateTime? CompletedUtc { get; set; }
}

public sealed class InterviewQA
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Offense { get; set; } = "";
    public string LegalElement { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
    // 案外陳述不可自動寫入本案條陳。
    public string CaseRelevance { get; set; } = "本案相關";
    public bool ActuallyAsked { get; set; }
    public bool IsMandatory { get; set; }
}

public sealed class BriefDraft
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Kind { get; set; } = "受理";
    public string Body { get; set; } = "";
    public bool IsConfirmed { get; set; }
    public int Version { get; set; } = 1;
    public DateTime? ConfirmedUtc { get; set; }
    public List<BriefHistory> History { get; set; } = new();
}
public sealed class BriefHistory
{
    public int Version { get; set; }
    public string Body { get; set; } = "";
    public DateTime ConfirmedUtc { get; set; }
}
