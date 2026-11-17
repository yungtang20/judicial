using CaseManagerPreview;

static class Checks
{
    static void Expect(bool correct, string message)
    {
        if (!correct) throw new Exception("FAILED: " + message);
        Console.WriteLine("PASS: " + message);
    }

    static void Main()
    {
        var c = new CaseRecord { Summary = "王虛構把0900000000交給陳範例，阿明在場。A100000000" };
        c.People.Add(new PersonRecord { Name = "王虛構", Alias = c.CreateAlias(), Relationship = "涉嫌人" });
        c.People.Add(new PersonRecord { Name = "陳範例", Alias = c.CreateAlias(), Relationship = "被害人" });
        PreviewResult a = PrivacyEngine.Create(c);
        Expect(a.Redacted.Contains("人物甲") && a.Redacted.Contains("人物乙"), "Known persons receive stable distinct aliases");
        Expect(!a.Redacted.Contains("王虛構") && !a.Redacted.Contains("陳範例"), "Known real names do not remain in outbound preview");
        Expect(!a.Redacted.Contains("0900000000") && !a.Redacted.Contains("A100000000"), "Phone and ID are fully masked");
        Expect(a.Marks.Count >= 4, "All redactions include highlight ranges");
        Expect(ApprovalGate.Approve(c.Id, a.Redacted, reviewed: false, blocked: false) is null, "No silent approval");
        ApprovalTicket? ticket = ApprovalGate.Approve(c.Id, a.Redacted, reviewed: true, blocked: false);
        Expect(ApprovalGate.IsValid(ticket, c.Id, a.Redacted), "Matching explicitly reviewed payload is approved");
        Expect(!ApprovalGate.IsValid(ticket, c.Id, a.Redacted + "其他資訊"), "Edited payload invalidates approval");
        Expect(!ApprovalGate.IsValid(ticket, Guid.NewGuid(), a.Redacted), "Cross-case ticket is blocked");
        Expect(ApprovalGate.Approve(c.Id, a.Redacted, true, blocked: true) is null, "Ambiguous identity blocks approval");
        string edited = a.Redacted.Replace("阿明", "第三人甲", StringComparison.Ordinal);
        Expect(PrivacyEngine.TryLearnSingleEdit(c, a.Redacted, edited, out _), "Single manual correction is learned");
        PreviewResult b = PrivacyEngine.Create(c);
        Expect(!b.Redacted.Contains("阿明") && b.Redacted.Contains("第三人甲"), "Next preview reuses correction");
        Expect(b.Marks.Any(m => m.Replacement == "第三人甲"), "Learned correction is highlighted");
        var other = new CaseRecord { Summary = "阿明在場" };
        Expect(PrivacyEngine.Create(other).Redacted.Contains("阿明"), "No leak of person mapping across cases");
        c.People.Add(new PersonRecord { Name = "王虛構", Alias = c.CreateAlias() });
        Expect(PrivacyEngine.Create(c).Warnings.Count != 0, "Duplicate same-name people trigger warning");
        Console.WriteLine("ALL PRIVACY CHECKS PASSED");
    }
}
