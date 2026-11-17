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
        var expandedPii = new CaseRecord { Summary = "聯絡地址為臺北市信義區松仁路100號，銀行帳號：123456789012，LINE ID:case_1234，法院在臺北市。" };
        var maskedExpanded = PrivacyEngine.Create(expandedPii);
        Expect(!maskedExpanded.Redacted.Contains("松仁路100號"), "Unregistered full Taiwan street address is redacted");
        Expect(!maskedExpanded.Redacted.Contains("123456789012"), "Bank account in labeled context is redacted");
        Expect(!maskedExpanded.Redacted.Contains("case_1234"), "Labeled LINE identifier is redacted");
        Expect(maskedExpanded.Redacted.Contains("法院在臺北市"), "City-level case location is not automatically removed");
        Expect(PrivacyEngine.CheckResidualPii(expandedPii, maskedExpanded.Redacted).Count == 0, "Expanded redacted payload passes known PII scanner");
        Expect(PrivacyEngine.CheckResidualPii(expandedPii, maskedExpanded.Redacted + " 臺北市信義區松仁路100號").Count != 0, "Reinserted street address invalidates approval");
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
        var duplicateIssue = CaseWorkflow.AddLegalIssue(caseFile, suspect.Id, "另一候選罪名", "法條草稿");
        duplicateIssue.Elements.Add(new LegalElement { ElementName = "不法所有意圖", Assessment = "待釐清", Rationale = "同元素測試" });
        CaseWorkflow.ConfirmLegalIssue(duplicateIssue);
        var candidateInterview = CaseWorkflow.AddInterview(caseFile, suspect.Id, "涉嫌人", "2026-11-18");
        int skeletonCount = QuestionScaffolder.AddFromConfirmedElements(caseFile, candidateInterview);
        Expect(skeletonCount == 1 && candidateInterview.Questions.Count == 1,
            "Confirmed elements produce one editing scaffold per unique element, even across offenses");
        Expect(!candidateInterview.Questions[0].ActuallyAsked && candidateInterview.Questions[0].Reason.Contains("非AI", StringComparison.Ordinal) == false,
            "Auto-created scaffold is not falsely recorded as an actual interview answer");
        Expect(QuestionScaffolder.AddFromConfirmedElements(caseFile, candidateInterview) == 0,
            "Re-run does not duplicate existing question scaffolds");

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
        // Fictitious filename/import and backup tests use a temporary isolated root.
        string storageRoot = Path.Combine(Path.GetTempPath(), "judicial3-casefolder-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(storageRoot);
        try
        {
            var first = new CaseRecord { Name = "暫存案件一" };
            first.People.Add(new PersonRecord { Name = "陳測試", Relationship = "被害人" });
            var second = new CaseRecord { Name = "暫存案件二" };
            second.People.Add(new PersonRecord { Name = "陳測試", Relationship = "被害人" });
            foreach (CaseRecord item in new[] { first, second })
            {
                string pending = Path.Combine(storageRoot, item.Id.ToString("D"));
                Directory.CreateDirectory(pending);
                File.WriteAllText(Path.Combine(pending, ".judicial3-case-id"), item.Id.ToString("D"));
                item.CaseFolder = pending;
            }
            string incoming = Path.Combine(storageRoot, "incoming");
            Directory.CreateDirectory(incoming);
            string fakePdf = Path.Combine(incoming, "1151117陳測試遭詐欺案（測試員警）.pdf");
            File.WriteAllText(fakePdf, "synthetic PDF placeholder; no OCR");
            string pdfA = CaseFolderService.ImportOfficialPdf(first, fakePdf, new[] { first, second });
            string pdfB = CaseFolderService.ImportOfficialPdf(second, fakePdf, new[] { first, second });
            Expect(File.Exists(pdfA) && File.Exists(pdfB) && first.Name != second.Name,
                "First imported PDF names both case folder and case entry, with collision-safe suffix");
            Expect(second.Name.Contains("案-1（"), "Collision suffix occurs between 案 and officer parentheses");
            Expect(Path.GetFileName(pdfB).Contains("案-1（"), "First PDF is renamed consistently with case folder");
            Expect(CaseFolderService.GetActiveRoot().Length != 0, "Active root policy has a default");
            try
            {
                CaseFolderService.RelinkFolder(first, second.CaseFolder);
                throw new Exception("Cross-case re-linking was allowed");
            }
            catch (InvalidOperationException) { Console.WriteLine("PASS: Folder CaseID mismatch is rejected"); }
            try
            {
                CaseFolderService.ImportOfficialPdf(first, fakePdf, new[] { first, second });
                throw new Exception("Duplicate PDF overwrite was allowed");
            }
            catch (IOException) { Console.WriteLine("PASS: Duplicate imported PDF cannot overwrite evidence"); }

            string archive = Path.Combine(storageRoot, "backup.zip");
            string result = LocalBackup.CreateVerifiedBackup(new[] { first, second }, archive);
            var manifest = LocalBackup.VerifyBackup(result);
            Expect(manifest.Entries.Count >= 5, "Verified backup includes local case records and registered folder files");
            string restore = Path.Combine(storageRoot, "restored");
            LocalBackup.RestoreToNewDirectory(archive, restore);
            var restored = System.Text.Json.JsonSerializer.Deserialize<List<CaseRecord>>(
                File.ReadAllText(Path.Combine(restore, "cases.json"))) ?? throw new Exception("Missing cases");
            Expect(restored.Count == 2 &&
                restored.All(x => x.CaseFolder.StartsWith(restore, StringComparison.OrdinalIgnoreCase)),
                "Restored cases are isolated and never refer to original case folder paths");
            Expect(restored.All(x => File.Exists(Path.Combine(x.CaseFolder, ".judicial3-case-id"))),
                "Restored folder CaseID markers survive backup/restore");
            // Injecting an undeclared ZIP member must invalidate verification and restore.
            string tampered = Path.Combine(storageRoot, "tampered.zip");
            File.Copy(archive, tampered);
            using (var z = System.IO.Compression.ZipFile.Open(tampered, System.IO.Compression.ZipArchiveMode.Update))
            {
                using var writer = new StreamWriter(z.CreateEntry("unlisted.txt").Open());
                writer.Write("injected");
            }
            try
            {
                LocalBackup.VerifyBackup(tampered);
                throw new Exception("Undeclared ZIP entry passed verification");
            }
            catch (InvalidDataException) { Console.WriteLine("PASS: Backup rejects undeclared archive members"); }

            try
            {
                LocalBackup.RestoreToNewDirectory(archive, restore);
                throw new Exception("Overwrite of restored directory was allowed");
            }
            catch (IOException) { Console.WriteLine("PASS: Restore refuses to overwrite an existing directory"); }
            try
            {
                LocalBackup.CreateVerifiedBackup(new[] { first, second }, archive);
                throw new Exception("Existing backup was overwritten");
            }
            catch (IOException) { Console.WriteLine("PASS: Backup does not overwrite an existing archive"); }
        }
        finally { Directory.Delete(storageRoot, recursive: true); }

        string draftRoot = Path.Combine(Path.GetTempPath(), "judicial3-docx-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(draftRoot);
        try
        {
            string draftPath = Path.Combine(draftRoot, "qa-draft.docx");
            session.Questions.Add(new InterviewQA { Question = "證據 <A&B> 如何？", Answer = "沒有 <重要> 原文" });
            DraftWordExporter.Export(caseFile, session, draftPath);
            using var word = System.IO.Compression.ZipFile.OpenRead(draftPath);
            var doc = word.GetEntry("word/document.xml") ?? throw new Exception("Word document XML missing");
            using var stream = doc.Open();
            var parsed = System.Xml.Linq.XDocument.Load(stream);
            string visible = string.Join("", parsed.Descendants().Where(x => x.Name.LocalName == "t").Select(x => x.Value));
            Expect(visible.Contains("非正式警詢筆錄") && visible.Contains("證據 <A&B> 如何？"), "Word draft is parseable OOXML, XML special characters safely escaped");
            Expect(visible.Contains("草稿結束") && visible.Contains("正式警詢"), "Draft explicitly prohibits impersonation of official transcript");
            try { DraftWordExporter.Export(caseFile, session, draftPath); throw new Exception("Word overwritten"); }
            catch (IOException) { Console.WriteLine("PASS: Word draft export refuses overwriting"); }
        }
        finally { Directory.Delete(draftRoot, recursive: true); }
        Console.WriteLine("ALL PRIVACY, WORKFLOW, FOLDER, BACKUP AND WORD DRAFT CHECKS PASSED");
    }
}
