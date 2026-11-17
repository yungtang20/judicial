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
        Expect(PrivacyEngine.CheckResidualPii(c, a.Redacted).Count == 0, "Clean anonymized preview has no recognized residual PII");
        Expect(PrivacyEngine.CheckResidualPii(c, a.Redacted + " 王虛構").Count > 0, "Human undoing known name mask must block approval");
        Expect(PrivacyEngine.CheckResidualPii(c, a.Redacted + " 0912345678").Count > 0, "Unmasked extra telephone in edited payload must block approval");
        Expect(PrivacyEngine.CheckResidualPii(c, a.Redacted + " test@example.com").Count > 0, "Unmasked email in edited payload must block approval");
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

        var caseFile = new CaseRecord { Name = "虛構詐欺測試" };
        var victim = new PersonRecord { Name = "陳測試", Relationship = "被害人" };
        var suspect = new PersonRecord { Name = "王範例", Relationship = "涉嫌人" };
        caseFile.People.Add(victim); caseFile.People.Add(suspect);
        var issue = CaseWorkflow.AddLegalIssue(caseFile, suspect.Id, "詐欺罪", "刑法第339條（僅示範，正式需核對法源）");
        try { CaseWorkflow.ConfirmLegalIssue(issue); throw new Exception("Missing elements were accepted"); }
        catch (InvalidOperationException) { Console.WriteLine("PASS: Missing legal elements block confirmation"); }
        issue.Elements.Add(new LegalElement { ElementName = "不法所有意圖", Assessment = "待釐清", Rationale = "現有陳述不足" });
        CaseWorkflow.ConfirmLegalIssue(issue);
        Expect(issue.Confirmed && issue.ConfirmedUtc.HasValue, "Human-completed element review records confirmation");

        var session = CaseWorkflow.AddInterview(caseFile, victim.Id, "被害人", "2026-11-17");
        session.Questions.Add(new InterviewQA { Question = "借款經過為何？", Answer = "於月底前返還。", ActuallyAsked = true });
        session.Questions.Add(new InterviewQA { Question = "案外與鄰居爭執？", Answer = "曾發生。", ActuallyAsked = true, CaseRelevance = "案外陳述" });
        CaseWorkflow.CompleteInterview(session);
        var colleague = CaseWorkflow.AddInterview(caseFile, suspect.Id, "涉嫌人", "2026-11-17");
        colleague.Status = "由其他同事製作";
        colleague.ExcerptProvenance = "2026-11-17 涉嫌人第1次筆錄（人工核對）";
        colleague.ColleagueExcerpt = "只登錄承辦人摘錄，不等同本機正式 Word。";
        string privacyPreview = PrivacyEngine.BuildOriginal(caseFile);
        Expect(privacyPreview.Contains("人工摘錄") && privacyPreview.Contains("借款經過為何？"), "Outbound text distinguishes source reliability and includes prior relevant interview");
        Expect(!privacyPreview.Contains("案外與鄰居爭執？"), "Incidental unrelated questions are not automatically included in AI context");
        string receipt = CaseWorkflow.ComposeBrief(caseFile, "受理");
        string solved = CaseWorkflow.ComposeBrief(caseFile, "破獲");
        Expect(receipt.Contains("借款經過為何？") && !receipt.Contains("案外與鄰居爭執？"), "Incidental questions excluded from case brief");
        Expect(!receipt.Contains("只登錄承辦人摘錄") && solved.Contains("只登錄承辦人摘錄"), "Reception excludes suspect excerpt, solved can include cited manual excerpt");
        Expect(solved.Contains("〔涉嫌人") && solved.Contains("人工核對"), "Other-colleague source remains labeled");
        var next = new CaseRecord { Summary = "僅有案情，未製作任何 Word 筆錄" };
        var draft = CaseWorkflow.GetOrCreateBrief(next, "受理");
        Expect(draft.Body.Contains("未製作任何 Word 筆錄"), "No local interview file does not block brief drafting");
        CaseWorkflow.ConfirmBrief(draft);
        int previous = draft.Version;
        CaseWorkflow.UpdateBrief(draft, "人工修訂");
        Expect(!draft.IsConfirmed && draft.Version == previous + 1 && draft.History.Count == 1,
            "Confirmed brief keeps history and creates next editable revision");
        next.IsArchived = true;
        try { CaseWorkflow.AddInterview(next, Guid.NewGuid(), "被害人", "2026-11-17"); throw new Exception("Archived case modified"); }
        catch (InvalidOperationException) { Console.WriteLine("PASS: Archived case blocks workflow writes"); }

        string dir = Path.Combine(Path.GetTempPath(), "judicial3-preview-fixtures-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            caseFile.CaseFolder = dir;
            File.WriteAllText(Path.Combine(dir, "1151117陳測試遭詐欺案（測試員警）.pdf"), "fixture-only");
            File.WriteAllText(Path.Combine(dir, "1151117王範例涉嫌詐欺案（測試員警）.pdf"), "fixture-only");
            var scan = CaseFileScanner.Scan(caseFile);
            Expect(scan.ReceptionPdf is not null && scan.SolvedPdf is not null, "Only matching PDF names are detected");
            Expect(scan.Message.Contains("未驗證 PDF 內文"), "File scan clearly disclaims document content verification");
        }
        finally { Directory.Delete(dir, recursive: true); }
        Console.WriteLine("ALL PRIVACY AND WORKFLOW CHECKS PASSED");
    }
}
