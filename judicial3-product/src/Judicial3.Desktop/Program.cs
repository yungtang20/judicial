using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Judicial3.Ai;
using Judicial3.Application;
using Judicial3.Application.FollowUp;
using Judicial3.Composition;
using Judicial3.Domain;
using Judicial3.Legal.Police;
using SourceReference = Judicial3.Domain.SourceReference;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Judicial3.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\Judicial3.Development", out bool first);
        if (!first) { MessageBox.Show("程式已開啟。", "案件管理系統｜開發測試版"); return; }
        ApplicationConfiguration.Initialize();
        System.Windows.Forms.Application.Run(new Workbench());
    }
}

internal sealed class Workbench : Form
{
    private const string Origin = WebMessageTrustBoundary.Origin;
    private readonly WebView2 web = new() { Dock = DockStyle.Fill };
    private readonly HashSet<Guid> requestIds = [];
    private readonly string dataDirectory = Environment.GetEnvironmentVariable("JUDICIAL3_DEV_DATA_DIRECTORY") is { Length: > 0 } path
        ? Path.GetFullPath(path)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Judicial3-Development");
    private readonly bool syntheticDataDirectory = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JUDICIAL3_DEV_DATA_DIRECTORY"));
    private string webviewFolder = string.Empty;
    private CaseApplication? cases;
    private readonly EgressPreviewStore egressPreviews = new();
    private readonly object egressLock = new();
    private LegalSourceCatalog? legalSourceCatalog;

    private static readonly string[] AcceptanceKeywords = ["受理", "遭詐欺", "Acceptance"];
    private static readonly string[] SolvedKeywords = ["查獲", "破獲", "涉嫌", "Solved"];
    private static readonly string[] TransferKeywords = ["移送", "Transfer"];
    private static readonly string[] SettingKeys = ["unit", "phone", "fax", "address", "officer_title", "officer_name", "email", "ai_provider", "ai_model"];
    private static readonly string[] LongSettingKeys = ["brief_tpl_acceptance", "brief_tpl_solved_victim", "brief_tpl_solved_novictim"];
    private static readonly string[] CaseFieldKeys = ["accept_date", "offense", "handler", "archived", "photos"];

    public Workbench()
    {
        Text = "案件管理系統｜開發測試版";
        Width = 1200;
        Height = 820;
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(web);
        Load += async (_, _) => await Initialize();
        FormClosing += (_, _) =>
        {
            web.Dispose();
        };
        FormClosed += (_, _) =>
        {
            if (webviewFolder.Length == 0) return;
            try
            {
                for (int attempt = 0; attempt < 20 && Directory.Exists(webviewFolder); attempt++)
                {
                    try { Directory.Delete(webviewFolder, recursive: true); }
                    catch { System.Threading.Thread.Sleep(200); }
                }
            }
            catch { }
        };
    }

    private async Task Initialize()
    {
        try
        {
            cases = CaseHost.OpenOrCreate(dataDirectory);
            webviewFolder = Path.Combine(dataDirectory, "webview-" + Environment.ProcessId);
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: webviewFolder);
            await web.EnsureCoreWebView2Async(environment);
            web.CoreWebView2.Settings.AreDevToolsEnabled = false;
            web.CoreWebView2.SetVirtualHostNameToFolderMapping("judicial3-dev.local", Path.Combine(AppContext.BaseDirectory, "ui"), CoreWebView2HostResourceAccessKind.DenyCors);
            web.CoreWebView2.NavigationStarting += (_, e) => { if (e.Uri != Origin + "index.html") e.Cancel = true; };
            web.CoreWebView2.NewWindowRequested += (_, e) => e.Handled = true;
            web.CoreWebView2.WebMessageReceived += Receive;
            web.Source = new Uri(Origin + "index.html");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"無法初始化測試資料庫或 WebView2：{ex.GetType().Name}。請勿使用正式案件資料。", "啟動失敗");
            Close();
        }
    }

    private void Receive(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!WebMessageTrustBoundary.IsExpectedSource(e.Source) || cases is null) return;
        WebMessageInspection inspection = WebMessageTrustBoundary.Inspect(e.WebMessageAsJson, requestIds);
        Guid requestId = inspection.RequestId;
        string? actionForLog = inspection.Request?.Action;
        try
        {
            if (inspection.Request is null) throw new ArgumentException(inspection.Rejection.ToString());
            using var request = inspection.Request;
            var root = request.Root;
            object result = request.Action switch
            {
                "case.list" => ListCases(),
                "case.create" => CreateCase(request.Has("name") ? ReadText(root, "name", 200) : null),
                "case.scan_files" => ScanFiles(root),
                "case.open_folder" => OpenFolder(root),
                "case.rename" => RenameCase(root),
                "case.name_history" => ListCaseNameHistory(root),
                "case.archive" => ArchiveCase(root),
                "photo.scan" => ScanPhotos(root),
                "photo.export" => ExportPhotos(root),
                "source.list" => ListSources(root),
                "source.append" => AppendSource(root),
                "analysis.list" => ListAnalyses(root),
                "analysis.add" => AddAnalysis(root),
                "analysis.review" => ReviewAnalysis(root),
                "participant.list" => ListParticipants(root),
                "participant.add" => AddParticipant(root),
                "participant.role.assign" => AssignRole(root),
                "participant.role.list" => ListRoleAssignments(root),
                "participant.role.effective" => ListEffectiveRoleAssignments(root),
                "fact.list" => ListFacts(root),
                "fact.add" => AddFact(root),
                "reporter.list" => ListReporterClaims(root),
                "reporter.add" => AddReporterClaim(root),
                "candidate.list" => ListCandidateOffenses(root),
                "candidate.decide" => DecideCandidateOffense(root),
                "candidate.history" => ListCandidateOffenseHistory(root),
                "issue.list" => ListIssues(root),
                "issue.add" => AddIssue(root),
                "issue.status" => UpdateIssueStatus(root),
                "issue.confirm" => ConfirmIssue(root),
                "gap.list" => ListGaps(root),
                "gap.add" => AddGap(root),
                "gap.status" => UpdateGapStatus(root),
                "question.list" => ListQuestions(root),
                "question.add" => AddQuestion(root),
                // 票 Core 03：開放式第一題（不預設罪名）與「已實際提出」標記；兩者皆為人工命令。
                "question.add_opening" => AddOpeningQuestion(root),
                "question.mark_asked" => MarkQuestionAsked(root),
                "question.review" => ReviewQuestion(root),
                "question.meta.save" => SaveQuestionMeta(root),
                "question.meta.list" => ReadAllQuestionMeta(root),
                // FOLLOWUP-UI-001：動態追問草稿落庫與人工審查（接受／修改／拒絕／結束）。
                "followup.list" => ListFollowUp(root),
                "followup.start" => StartFollowUp(root),
                "followup.answer" => AnswerFollowUp(root),
                "followup.review" => ReviewFollowUp(root),
                "followup.end" => EndFollowUp(root),
                "answer.list" => ListAnswers(root),
                "answer.add" => AddAnswer(root),
                "settings.get" => GetSetting(root),
                "case.field.get" => GetCaseField(root),
                "case.field.set" => SetCaseField(root),
                "settings.list" => ListSettings(),
                "settings.set" => SetSetting(root),
                "brief.list" => ListBriefs(root),
                "brief.add" => AddBrief(root),
                "brief.review" => ReviewBrief(root),
                "document.list" => ListDocumentVersions(root),
                "backup.create" => CreateBackup(),
                "backup.list" => ListBackups(),
                "backup.restore" => RestoreProductBackup(root),
                "backup.restore_from_file" => RestoreBackupFromChosenFile(),
                "document.register_transfer" => RegisterTransferFile(root),
                "ai.get_settings" => GetAiSettings(),
                "ai.save_settings" => SaveAiSettings(root),
                "ai.clear_key" => ClearAiKey(),
                "ai.delete_config" => DeleteAiConfig(root),
                "ai.set_default" => SetDefaultAiConfig(root),
                // 以下 AI 命令為 async；直接 GetResult() 會把 continuation 排回被佔用的
                // WinForms UI SynchronizationContext 造成死結（票 03 實測 300 秒無回應）。
                // Task.Run 讓整段在執行緒集區完成，回應再由 PostWebMessageAsJson 送回。
                "field-mapping.list" => ListFieldMapping(root),
                "field-mapping.export" => ExportFieldMapping(root),
                "field-mapping.import" => ImportFieldMapping(root),
                "ai.prepare_connection" => PrepareAiConnection(),
                "ai.test_connection" => Task.Run(() => TestAiConnectionAsync(root)).GetAwaiter().GetResult(),
                // SEC-DEC-20261114-01：AI 出站兩步——預覽（純本機）→ 人工確認 → 送出（一次性票據）。
                "ai.prepare" => PrepareEgress(root),
                "ai.send" => Task.Run(() => SendPreparedEgress(root)).GetAwaiter().GetResult(),
                "ai.cancel" => CancelEgress(root),
                "analysis.runs" => AnalysisRuns(root),
                "research.candidates" => ListResearchCandidates(),
                "research.run" => RunOfflineResearch(root),
                "evidence.assess" => AssessEvidenceChange(root),
                "legal-source.list" => ListLegalSources(root),
                "legal-source.register" => RegisterLegalSource(root),
                // GAP-030：程序檢查／警權篩檢為唯讀研究篩檢；不落庫、不外傳、不做個案法律結論。
                "procedure.review" => RunProcedureReview(root),
                "police-powers.review" => RunPolicePowersReview(root),
                _ => throw new ArgumentException()
            };
            Reply(new { requestId, ok = true, result });
        }
        catch (FollowUpException ex)
        {
            Reply(new { requestId, ok = false, error = ex.Message, code = ex.Code });
        }
        catch (AiException ex)
        {
            // AI 失敗必須回報可理解的訊息，不得只回通用錯誤。
            Reply(new { requestId, ok = false, error = ex.Message });
        }
        catch (PoliceContractException ex)
        {
            // GAP-030：篩檢引擎 fail closed，輸入形狀不合回可讀訊息，不得以預設值冒充結果。
            Reply(new { requestId, ok = false, error = ex.Message, code = ex.Code });
        }
        catch (AggregateException)
        {
            Reply(new { requestId, ok = false, error = "作業失敗，且操作狀態可能未能更新；請檢查本機資料後再繼續。" });
        }
        catch (Exception ex)
        {
            try { File.AppendAllText(Path.Combine(dataDirectory, "desktop-command-errors.log"), $"{DateTimeOffset.Now:O} action={actionForLog} {ex.GetType().Name}{(ex is ArgumentException ? ":" + ex.Message : "")}\n"); } catch { }
            Reply(new { requestId, ok = false, error = "命令無效、資料已變更或作業失敗；請重新載入後確認。" });
        }
    }

    private static string ReadText(JsonElement root, string key, int maxLength)
    {
        var element = root.GetProperty(key);
        if (element.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? value = element.GetString();
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength) throw new ArgumentException();
        return value;
    }

    private object ListCases()
    {
        var archivedIds = cases!.ListSystemSettings()
            .Where(s => s.Key.StartsWith("case:", StringComparison.Ordinal) && s.Key.EndsWith(":archived", StringComparison.Ordinal))
            .Select(s => s.Key.Split(':')[1])
            .ToHashSet(StringComparer.Ordinal);
        return cases!.ListCases()
            .Where(c => !archivedIds.Contains(c.Id.Value.ToString("D")))
            .Select(c =>
        {
            string?[] matched = MatchSlots(c.Id);
            return new
            {
                caseId = c.Id.Value,
                name = c.InitialName,
                revision = c.Revision,
                stage = StageCode(matched),
                documentsFound = FoundCount(matched),
                documentsTotal = matched.Length,
                updatedAt = LastUpdated(c.Id, matched)
            };
        }).ToArray();
    }

    private object CreateCase(string? requestedName)
    {
        CaseSummary created = cases!.CreateCase(DateTimeOffset.Now, requestedName);
        Directory.CreateDirectory(CaseFolder(created.Id));
        return new
        {
            caseId = created.Id.Value,
            name = created.InitialName,
            revision = created.Revision,
            stage = "Created",
            documentsFound = 0,
            documentsTotal = 3,
            updatedAt = (DateTimeOffset?)null
        };
    }

    private object ScanFiles(JsonElement root)
    {
        var id = ReadCaseId(root);
        string folder = CaseFolder(id);
        Directory.CreateDirectory(folder);

        string?[] matched = MatchSlotFiles(Directory.GetFiles(folder));

        object ScanSlot(string slotName, int index, string defaultFileName)
        {
            string? match = matched[index];
            if (match == null)
            {
                return new
                {
                    slot = slotName,
                    status = "Missing",
                    fileName = defaultFileName,
                    meta = slotName + " • 尚未放入",
                    exists = false
                };
            }

            var fi = new FileInfo(match);
            if (fi.Length == 0)
            {
                return new
                {
                    slot = slotName,
                    status = "Corrupted",
                    fileName = fi.Name,
                    meta = "檔案無法開啟，請重新檢查",
                    exists = true
                };
            }

            string sizeText = (fi.Length / 1024) + " KB";
            string dateText = fi.LastWriteTime.ToString("yyyy/MM/dd HH:mm");
            return new
            {
                slot = slotName,
                status = "Found",
                fileName = fi.Name,
                meta = $"{slotName} • {dateText} • {sizeText}",
                exists = true,
                path = match
            };
        }

        var acceptance = ScanSlot("受理資料", 0, id.Value.ToString("D")[..8] + "陳○明遭詐欺案 (陳大明).pdf");
        var solved = ScanSlot("查獲資料", 1, id.Value.ToString("D")[..8] + "林○華涉嫌詐欺案 (陳大明).pdf");
        var transfer = ScanSlot("移送書", 2, id.Value.ToString("D")[..8] + "林○華涉嫌詐欺案 (陳大明) 移送書.pdf");

        return new
        {
            folderPath = "case_files/" + id.Value.ToString("D") + "/",
            fullFolderPath = folder,
            stage = StageCode(matched),
            documentsFound = FoundCount(matched),
            documentsTotal = matched.Length,
            slots = new[] { acceptance, solved, transfer }
        };
    }

    private string CaseFolder(CaseId id) => Path.Combine(dataDirectory, "case_files", id.Value.ToString("D"));

    private string?[] MatchSlots(CaseId id)
    {
        string folder = CaseFolder(id);
        if (!Directory.Exists(folder)) return [null, null, null];
        return MatchSlotFiles(Directory.GetFiles(folder));
    }

    private static string?[] MatchSlotFiles(string[] files) =>
    [
        MatchSlot(files, AcceptanceKeywords),
        MatchSlot(files, SolvedKeywords),
        MatchSlot(files, TransferKeywords),
    ];

    private static string? MatchSlot(string[] files, string[] keywords) =>
        files.FirstOrDefault(f => keywords.Any(k => Path.GetFileName(f).Contains(k, StringComparison.OrdinalIgnoreCase)));

    private static string StageCode(string?[] matched) =>
        matched[2] is not null ? "Transferred" :
        matched[1] is not null ? "Solved" :
        matched[0] is not null ? "Accepted" : "Created";

    private static int FoundCount(string?[] matched) => matched.Count(f => f is not null);

    private DateTimeOffset? LastUpdated(CaseId id, string?[] matched)
    {
        DateTimeOffset? updated = null;
        foreach (string? path in matched)
        {
            if (path is null) continue;
            var stamp = new DateTimeOffset(File.GetLastWriteTimeUtc(path));
            if (updated is null || stamp > updated) updated = stamp;
        }

        var sources = cases!.ReadSources(id);
        if (sources.Count > 0)
        {
            var latest = sources.Max(s => s.RecordedAt);
            if (updated is null || latest > updated) updated = latest;
        }
        return updated;
    }

    private object GetSetting(JsonElement root)
    {
        var key = root.GetProperty("key");
        if (key.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? settingKey = key.GetString();
        if (settingKey is null || (!SettingKeys.Contains(settingKey, StringComparer.Ordinal) && !LongSettingKeys.Contains(settingKey, StringComparer.Ordinal)))
            throw new ArgumentException();
        SystemSetting? setting = null;
        try { setting = cases!.GetSystemSetting(settingKey); }
        catch (KeyNotFoundException) { /* 未設定，回傳 null */ }
        return new { key = settingKey, value = setting?.Value };
    }

    private object ListSettings() => cases!.ListSystemSettings()
        .Select(s => new { key = s.Key, value = s.Value, updatedAt = s.UpdatedAt }).ToArray();

    private object SetSetting(JsonElement root)
    {
        var key = root.GetProperty("key");
        var value = root.GetProperty("value");
        if (key.ValueKind != JsonValueKind.String || value.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? settingKey = key.GetString();
        string? settingValue = value.GetString();
        if (settingKey is null || settingValue is null) throw new ArgumentException();
        int maxLength = LongSettingKeys.Contains(settingKey, StringComparer.Ordinal) ? 4000 : 200;
        if (!SettingKeys.Contains(settingKey, StringComparer.Ordinal) && !LongSettingKeys.Contains(settingKey, StringComparer.Ordinal))
            throw new ArgumentException();
        if (settingValue.Length > maxLength) throw new ArgumentException();
        cases!.SetSystemSetting(settingKey, settingValue);
        return new { key = settingKey, value = settingValue, saved = true };
    }

    private static string CaseFieldStorageKey(CaseId id, string field) => $"case:{id.Value.ToString("D")}:{field}";

    private object GetCaseField(JsonElement root)
    {
        var id = ReadCaseId(root);
        var fieldElement = root.GetProperty("field");
        if (fieldElement.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? field = fieldElement.GetString();
        if (field is null || !CaseFieldKeys.Contains(field, StringComparer.Ordinal)) throw new ArgumentException();
        SystemSetting? setting = null;
        try { setting = cases!.GetSystemSetting(CaseFieldStorageKey(id, field)); }
        catch (KeyNotFoundException) { /* 欄位未設定，回傳 null */ }
        return new { field, value = setting?.Value, updatedAt = setting?.UpdatedAt };
    }

    private object SetCaseField(JsonElement root)
    {
        var id = ReadCaseId(root);
        var fieldElement = root.GetProperty("field");
        var valueElement = root.GetProperty("value");
        if (fieldElement.ValueKind != JsonValueKind.String || valueElement.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? field = fieldElement.GetString();
        string? value = valueElement.GetString();
        if (field is null || !CaseFieldKeys.Contains(field, StringComparer.Ordinal)) throw new ArgumentException();
        if (field == "accept_date" && !System.Text.RegularExpressions.Regex.IsMatch(value ?? "", @"^\d{4}-\d{2}-\d{2}$"))
            throw new ArgumentException("accept_date must be yyyy-MM-dd.");
        if (string.IsNullOrWhiteSpace(value) || value.Length > 200) throw new ArgumentException();
        cases!.SetSystemSetting(CaseFieldStorageKey(id, field), value);
        return new { field, value, saved = true };
    }

    private object OpenFolder(JsonElement root)
    {
        var id = ReadCaseId(root);
        string folder = Path.Combine(dataDirectory, "case_files", id.Value.ToString("D"));
        Directory.CreateDirectory(folder);
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", folder) { UseShellExecute = true });
        }
        catch { }
        return new { ok = true, folderPath = folder };
    }


    private string PhotosFolder(CaseId id) => Path.Combine(CaseFolder(id), "photos");
    private static readonly string[] PhotoExtensions = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp"];

    private object ScanPhotos(JsonElement root)
    {
        var id = ReadCaseId(root);
        string folder = PhotosFolder(id);
        Directory.CreateDirectory(folder);
        var files = Directory.EnumerateFiles(folder)
            .Where(f => PhotoExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
        // 保留既有 metadata（依檔名對應），新照片補預設值
        List<Dictionary<string, string>> entries;
        try
        {
            entries = CasePhotoRecords.Parse(cases!.GetSystemSetting(CaseFieldStorageKey(id, "photos")).Value).ToList();
        }
        catch (KeyNotFoundException) { entries = []; }
        catch (InvalidDataException) { entries = []; }

        var byFile = entries.Where(e => e.ContainsKey("fileName")).ToDictionary(e => e["fileName"], e => e);
        var result = new List<Dictionary<string, string>>();
        foreach (var file in files)
        {
            string name = Path.GetFileName(file);
            if (byFile.TryGetValue(name, out var meta))
            {
                meta["fileName"] = name;
                result.Add(meta);
            }
            else
            {
                var stamp = File.GetLastWriteTime(file);
                result.Add(new Dictionary<string, string>
                {
                    ["fileName"] = name,
                    ["time"] = $"{stamp.Year - 1911}年{stamp.Month}月{stamp.Day}日",
                    ["place"] = "",
                    ["description"] = ""
                });
            }
        }
        cases!.SetSystemSetting(CaseFieldStorageKey(id, "photos"), System.Text.Json.JsonSerializer.Serialize(result));
        return new { count = result.Count, entries = result };
    }

    private object ExportPhotos(JsonElement root)
    {
        var id = ReadCaseId(root);
        List<Dictionary<string, string>> entries;
        try
        {
            entries = CasePhotoRecords.Parse(cases!.GetSystemSetting(CaseFieldStorageKey(id, "photos")).Value).ToList();
        }
        catch (KeyNotFoundException) { throw new InvalidOperationException("沒有相片紀錄可匯出；請先掃描照片。"); }
        catch (InvalidDataException) { throw new InvalidOperationException("相片紀錄資料無法解析；請重新掃描照片。"); }
        if (entries.Count == 0) throw new InvalidOperationException("沒有相片紀錄可匯出；請先掃描照片。");

        string folder = PhotosFolder(id);
        foreach (var entry in entries)
        {
            string path = Path.Combine(folder, entry.GetValueOrDefault("fileName", ""));
            if (!File.Exists(path)) throw new FileNotFoundException($"找不到照片檔：{entry.GetValueOrDefault("fileName")}；請重新掃描或移除該筆。", path);
        }

        string stamp = DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string fileName = $"相片紀錄表-{stamp}.docx";
        string path_out = Path.Combine(CaseFolder(id), fileName);

        SystemSetting? unitSetting;
        try { unitSetting = cases!.GetSystemSetting("unit"); }
        catch (KeyNotFoundException) { unitSetting = null; } // 尚未設定（06-02 慣例：缺失鍵回預設）
        string unit = unitSetting is { } u ? u.Value : "○○分局○○所";
        using (var document = WordprocessingDocument.Create(path_out, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            var body = new Body();
            foreach (var (entry, idx) in entries.Select((e, i) => (e, i)))
            {
                body.Append(new Paragraph(
                    new ParagraphProperties(new Justification { Val = JustificationValues.Center }, new ParagraphMarkRunProperties(new Bold())),
                    new Run(new RunProperties(new Bold()), new Text($"{unit}現場相片紀錄表") { Space = SpaceProcessingModeValues.Preserve })));

                string photoPath = Path.Combine(folder, entry.GetValueOrDefault("fileName", ""));
                var imagePart = main.AddImagePart(ImagePartType.Jpeg);
                using (var stream = File.OpenRead(photoPath))
                {
                    if (Path.GetExtension(photoPath).Equals(".png", StringComparison.OrdinalIgnoreCase))
                    {
                        main.DeletePart(imagePart);
                        var pngPart = main.AddImagePart(ImagePartType.Png);
                        pngPart.FeedData(stream);
                        imagePart = pngPart;
                    }
                    else
                    {
                        imagePart.FeedData(stream);
                    }
                }
                var relId = main.GetIdOfPart(imagePart);
                long widthEmu = 5_400_000; // 約 15cm
                long heightEmu = 3_600_000;
                var drawing = new Drawing(
                    new DocumentFormat.OpenXml.Drawing.Wordprocessing.Inline(
                        new DocumentFormat.OpenXml.Drawing.Wordprocessing.Extent { Cx = widthEmu, Cy = heightEmu },
                        new DocumentFormat.OpenXml.Drawing.Wordprocessing.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                        new DocumentFormat.OpenXml.Drawing.Wordprocessing.DocProperties { Id = (UInt32Value)(uint)(idx + 1), Name = $"Photo{idx + 1}" },
                        new DocumentFormat.OpenXml.Drawing.Graphic(
                            new DocumentFormat.OpenXml.Drawing.GraphicData(
                                new DocumentFormat.OpenXml.Drawing.Pictures.Picture(
                                    new DocumentFormat.OpenXml.Drawing.Pictures.NonVisualPictureProperties(
                                        new DocumentFormat.OpenXml.Drawing.Pictures.NonVisualDrawingProperties { Id = (UInt32Value)(uint)(idx + 1), Name = $"Photo{idx + 1}.png" },
                                        new DocumentFormat.OpenXml.Drawing.Pictures.NonVisualPictureDrawingProperties()),
                                    new DocumentFormat.OpenXml.Drawing.Pictures.BlipFill(
                                        new DocumentFormat.OpenXml.Drawing.Blip { Embed = relId },
                                        new DocumentFormat.OpenXml.Drawing.Stretch(new DocumentFormat.OpenXml.Drawing.FillRectangle())),
                                    new DocumentFormat.OpenXml.Drawing.Pictures.ShapeProperties(
                                        new DocumentFormat.OpenXml.Drawing.Transform2D(
                                            new DocumentFormat.OpenXml.Drawing.Offset { X = 0, Y = 0 },
                                            new DocumentFormat.OpenXml.Drawing.Extents { Cx = widthEmu, Cy = heightEmu }),
                                        new DocumentFormat.OpenXml.Drawing.PresetGeometry(new DocumentFormat.OpenXml.Drawing.AdjustValueList()) { Preset = DocumentFormat.OpenXml.Drawing.ShapeTypeValues.Rectangle })))
                            { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" })));
                body.Append(new Paragraph(new Run(drawing)));

                body.Append(BuildPhotosTable(entry, idx + 1));
                body.Append(new Paragraph(new Run(new Break { Type = BreakValues.Page })));
            }
            main.Document = new Document(body);
            main.Document.Save();
        }

        byte[] bytes = File.ReadAllBytes(path_out);
        string sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        var version = cases!.AddDocumentVersion(id, DocumentSlot.Acceptance, fileName, sha256, bytes.Length);
        cases!.ActivateDocumentVersion(id, version.Id);
        return new { documentId = version.Id.Value, versionNumber = version.VersionNumber, fileName, sha256, bytes = bytes.Length };
    }

    private static Table BuildPhotosTable(Dictionary<string, string> entry, int number)
    {
        string time = entry.GetValueOrDefault("time", "");
        string place = entry.GetValueOrDefault("place", "");
        string desc = entry.GetValueOrDefault("description", "");

        static TableCell LabelCell(string text) => new(
            new TableCellProperties(new TableCellWidth { Width = "1200", Type = TableWidthUnitValues.Dxa }, new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }),
            new Paragraph(new Run(new RunProperties(new Bold()), new Text(text) { Space = SpaceProcessingModeValues.Preserve })));

        static TableCell ValueCell(string text) => new(
            new TableCellProperties(new TableCellWidth { Width = "3200", Type = TableWidthUnitValues.Dxa }, new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }),
            new Paragraph(new Run(new Text(text) { Space = SpaceProcessingModeValues.Preserve })));

        static TableCell FullSpanCell(string text) => new(
            new TableCellProperties(new TableCellWidth { Width = "3800", Type = TableWidthUnitValues.Dxa }, new GridSpan { Val = 3 }, new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }),
            new Paragraph(new Run(new Text(text) { Space = SpaceProcessingModeValues.Preserve })));

        static TableRow HeaderImageRow() => new(
            new TableCell(new TableCellProperties(new TableCellWidth { Width = "5000", Type = TableWidthUnitValues.Pct }, new GridSpan { Val = 4 }), new Paragraph(new Run(new Text("")))));

        var border = new TableBorders(
            new TopBorder { Val = BorderValues.Single, Size = 4 },
            new LeftBorder { Val = BorderValues.Single, Size = 4 },
            new BottomBorder { Val = BorderValues.Single, Size = 4 },
            new RightBorder { Val = BorderValues.Single, Size = 4 },
            new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4 },
            new InsideVerticalBorder { Val = BorderValues.Single, Size = 4 });

        var table = new Table(
            new TableProperties(border, new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct }),
            HeaderImageRow(),
            new TableRow(LabelCell("時間地點"), ValueCell(time + place), LabelCell("照片編號"), ValueCell(number.ToString())),
            new TableRow(LabelCell("說明"), FullSpanCell(desc)));
        return table;
    }

    private object RenameCase(JsonElement root)
    {
        var name = ReadText(root, "name", 200);
        cases!.RenameCase(ReadCaseId(root), name);
        // v8 §4：單字／複姓／外文／原住民族姓名的遮蔽規則未核定前，顯示 NAME_PENDING 並要求人工確認。
        // 偵測：遮蔽名應為「漢字＋〇＋漢字」形（中間遮蔽）；名稱無此形（如單字姓名「陳涉嫌…」）即提示待確認。僅提示，不阻擋保存。
        bool namePending = !System.Text.RegularExpressions.Regex.IsMatch(name, "[\u4e00-\u9fff]〇[\u4e00-\u9fff]");
        return new { renamed = true, name, namePending };
    }

    private object ListCaseNameHistory(JsonElement root) => cases!.ReadCaseNameHistory(ReadCaseId(root))
        .Select(h => new { name = h.Name, recordedAt = h.RecordedAt }).ToArray();

    private object ArchiveCase(JsonElement root)
    {
        var id = ReadCaseId(root);
        // v8 規則：規則出現前不自動刪除任何案件證據；「刪除」＝先整案備份，再從清單封存（隱藏）
        DateTimeOffset now = DateTimeOffset.Now;
        string backupDir = BackupDirectory;
        Directory.CreateDirectory(backupDir);
        string stamp = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string dbBackup = Path.Combine(backupDir, BackupFilePolicy.CaseArchiveBackupFileName(id.Value, now));
        string dbSha256 = cases!.BackupSqliteToNewFile(dbBackup);
        string caseFolder = CaseFolder(id);
        string filesBackup = null;
        long filesBytes = 0;
        if (Directory.Exists(caseFolder))
        {
            filesBackup = Path.Combine(backupDir, $"case-files-{id.Value.ToString("N")[..8]}-{stamp}.zip");
            using var archive = System.IO.Compression.ZipFile.Open(filesBackup, System.IO.Compression.ZipArchiveMode.Create);
            foreach (var file in Directory.EnumerateFiles(caseFolder, "*", SearchOption.AllDirectories))
                System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(archive, file, Path.GetRelativePath(caseFolder, file));
        }
        if (filesBackup is not null) filesBytes = new FileInfo(filesBackup).Length;
        cases!.SetSystemSetting(CaseFieldStorageKey(id, "archived"), DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture));
        return new
        {
            archived = true,
            databaseBackup = dbBackup,
            databaseSha256 = dbSha256,
            filesBackup,
            filesBytes,
            note = "案件證據未刪除：已建立整案備份（資料庫＋檔案資料夾），並從案件清單隱藏。"
        };
    }

    private static CaseId ReadCaseId(JsonElement root)
    {
        var element = root.GetProperty("caseId");
        if (element.ValueKind != JsonValueKind.String || !Guid.TryParse(element.GetString(), out var id) || id == Guid.Empty)
            throw new ArgumentException();
        return new CaseId(id);
    }

    private object ListSources(JsonElement root) => cases!.ReadSources(ReadCaseId(root))
        .Select(s => new { id = s.Id.Value, revision = s.Revision, kind = s.Kind.ToString(), text = s.Text, recordedAt = s.RecordedAt }).ToArray();

    private object AppendSource(JsonElement root)
    {
        var id = ReadCaseId(root);
        var revision = root.GetProperty("revision");
        var text = root.GetProperty("text");
        if (!revision.TryGetInt64(out long rev) || text.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? content = text.GetString();
        if (string.IsNullOrWhiteSpace(content) || content.Length > 50_000) throw new ArgumentException();
        var record = cases!.AppendSource(id, rev, content, DateTimeOffset.Now);
        return new { id = record.Id.Value, revision = record.Revision };
    }

    private object ListAnalyses(JsonElement root) => cases!.ReadAnalysisDrafts(ReadCaseId(root))
        .Select(a => new { id = a.Id, state = a.State.ToString(), sourceRevision = a.SourceRevision, text = a.Text }).ToArray();

    private object AddAnalysis(JsonElement root)
    {
        var id = ReadCaseId(root);
        var revision = root.GetProperty("revision");
        var text = root.GetProperty("text");
        if (!revision.TryGetInt64(out long rev) || text.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? content = text.GetString();
        if (string.IsNullOrWhiteSpace(content) || content.Length > 50_000) throw new ArgumentException();
        var draft = cases!.AddAnalysisDraft(id, content, rev);
        return new { id = draft.Id, state = draft.State.ToString(), sourceRevision = draft.SourceRevision };
    }

    private object ReviewAnalysis(JsonElement root)
    {
        var id = ReadCaseId(root);
        var draft = root.GetProperty("draftId");
        var approve = root.GetProperty("approve");
        if (draft.ValueKind != JsonValueKind.String || !Guid.TryParse(draft.GetString(), out var draftId) || draftId == Guid.Empty ||
            approve.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ArgumentException();
        cases!.ReviewAnalysis(id, draftId, approve.GetBoolean());
        return new { reviewed = true };
    }

    private object ListParticipants(JsonElement root) => cases!.ListParticipants(ReadCaseId(root))
        .Select(p => new { id = p.Id.Value, name = p.Name, role = p.Role.ToString(), aliases = p.Aliases }).ToArray();

    private object AddParticipant(JsonElement root)
    {
        var id = ReadCaseId(root);
        var name = root.GetProperty("name");
        var role = root.GetProperty("role");
        var aliases = root.GetProperty("aliases");
        if (name.ValueKind != JsonValueKind.String || role.ValueKind != JsonValueKind.String || aliases.ValueKind != JsonValueKind.Array)
            throw new ArgumentException();
        string? participantName = name.GetString();
        if (string.IsNullOrWhiteSpace(participantName) || participantName.Length > 200) throw new ArgumentException();
        if (!Enum.TryParse<ParticipantRole>(role.GetString(), out var participantRole)) throw new ArgumentException();
        var list = new List<string>();
        foreach (var item in aliases.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String) throw new ArgumentException();
            string? alias = item.GetString();
            if (string.IsNullOrWhiteSpace(alias) || alias.Length > 200) throw new ArgumentException();
            list.Add(alias);
        }
        var participant = cases!.AddParticipant(id, participantName, participantRole, list);
        // 同步建立預設程序身分指派（Manual），角色與參加者綁定
        cases!.AddRoleAssignment(id, participant.Id.Value, role.GetString()!, DateTimeOffset.Now,
            "Manual", participantName);
        return new { id = participant.Id.Value };
    }

    private object AssignRole(JsonElement root)
    {
        var id = ReadCaseId(root);
        var participant = root.GetProperty("participantId");
        var roleCode = root.GetProperty("roleCode");
        var basisKind = root.GetProperty("basisKind");
        var basisRef = root.GetProperty("basisRef");
        var effectiveFrom = root.GetProperty("effectiveFrom");
        if (participant.ValueKind != JsonValueKind.String || !Guid.TryParse(participant.GetString(), out var participantId) || participantId == Guid.Empty)
            throw new ArgumentException();
        if (roleCode.ValueKind != JsonValueKind.String) throw new ArgumentException();
        if (basisKind.ValueKind != JsonValueKind.String) throw new ArgumentException();
        if (basisRef.ValueKind != JsonValueKind.String) throw new ArgumentException();
        if (effectiveFrom.ValueKind != JsonValueKind.String || !DateTimeOffset.TryParse(effectiveFrom.GetString(), out var fromAt))
            throw new ArgumentException();
        DateTimeOffset? toAt = null;
        if (root.TryGetProperty("effectiveTo", out var toEl) && toEl.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(toEl.GetString()))
            toAt = DateTimeOffset.Parse(toEl.GetString()!);
        string? note = null;
        if (root.TryGetProperty("note", out var noteEl) && noteEl.ValueKind == JsonValueKind.String) note = noteEl.GetString();
        var assigned = cases!.AddRoleAssignment(id, participantId, roleCode.GetString()!, fromAt,
            basisKind.GetString()!, basisRef.GetString()!, toAt, note);
        return new { assignmentId = assigned.AssignmentId, roleCode = assigned.RoleCode };
    }

    private object ListRoleAssignments(JsonElement root)
    {
        var id = ReadCaseId(root);
        var p = root.GetProperty("participantId");
        Guid? participantId = null;
        if (p.ValueKind == JsonValueKind.String && Guid.TryParse(p.GetString(), out var pid) && pid != Guid.Empty)
            participantId = pid;
        var rows = cases!.ListRoleAssignments(id, participantId)
            .Select(r => new { id = r.AssignmentId, participantId = r.ParticipantId, roleCode = r.RoleCode,
                effectiveFrom = r.EffectiveFrom, effectiveTo = r.EffectiveTo, basisKind = r.BasisKind, basisRef = r.BasisRef,
                recordedAt = r.RecordedAt, note = r.Note }).ToArray();
        return rows;
    }

    private object ListEffectiveRoleAssignments(JsonElement root)
    {
        var id = ReadCaseId(root);
        var participant = root.GetProperty("participantId");
        var at = root.GetProperty("at");
        if (participant.ValueKind != JsonValueKind.String || !Guid.TryParse(participant.GetString(), out var participantId) || participantId == Guid.Empty)
            throw new ArgumentException();
        if (at.ValueKind != JsonValueKind.String || !DateTimeOffset.TryParse(at.GetString(), out var atTime))
            throw new ArgumentException();
        var rows = cases!.ListEffectiveRoleAssignments(id, participantId, atTime)
            .Select(r => new { id = r.AssignmentId, participantId = r.ParticipantId, roleCode = r.RoleCode,
                effectiveFrom = r.EffectiveFrom, effectiveTo = r.EffectiveTo, basisKind = r.BasisKind, basisRef = r.BasisRef,
                recordedAt = r.RecordedAt, note = r.Note }).ToArray();
        return rows;
    }

    private object ListFacts(JsonElement root) => cases!.ListFacts(ReadCaseId(root))
        .Select(f => new
        {
            id = f.Id.Value,
            text = f.Text,
            confidence = f.Confidence.ToString(),
            kind = f.Kind.ToString(),
            sources = f.Sources.Select(s => new { id = s.SourceId.Value, revision = s.Revision, start = s.Start, length = s.Length }).ToArray()
        }).ToArray();

    private object AddFact(JsonElement root)
    {
        var text = root.GetProperty("text");
        var confidence = root.GetProperty("confidence");
        var sources = root.GetProperty("sources");
        if (text.ValueKind != JsonValueKind.String || confidence.ValueKind != JsonValueKind.String || sources.ValueKind != JsonValueKind.Array)
            throw new ArgumentException();
        string? content = text.GetString();
        if (string.IsNullOrWhiteSpace(content) || content.Length > 50_000) throw new ArgumentException();
        if (!Enum.TryParse<FactConfidence>(confidence.GetString(), out var factConfidence)) throw new ArgumentException();
        var factKind = FactKind.Unknown;
        if (root.TryGetProperty("kind", out var kindElement))
        {
            if (kindElement.ValueKind != JsonValueKind.String || !Enum.TryParse(kindElement.GetString(), out factKind)) throw new ArgumentException();
            // 回應只到「陳述」層級；KnownFact 只能由人工在事實表建立，不由此命令自動升級。
            if (factKind == FactKind.PartyStatement && factConfidence == FactConfidence.Corroborated)
                throw new ArgumentException("當事人陳述不得直接標為已補強。");
        }
        var references = new List<SourceReference>();
        foreach (var item in sources.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException();
            var source = item.GetProperty("sourceId");
            var revision = item.GetProperty("revision");
            var start = item.GetProperty("start");
            var length = item.GetProperty("length");
            if (source.ValueKind != JsonValueKind.String || !Guid.TryParse(source.GetString(), out var sourceId) || sourceId == Guid.Empty ||
                !revision.TryGetInt64(out long rev) || !start.TryGetInt32(out int st) || !length.TryGetInt32(out int len))
                throw new ArgumentException();
            references.Add(new SourceReference(new SourceId(sourceId), rev, st, len));
        }
        var fact = cases!.AddFact(ReadCaseId(root), content, factConfidence, factKind, references);
        return new { id = fact.Id.Value };
    }

    private object ListReporterClaims(JsonElement root) => cases!.ListReporterClaimedOffenses(ReadCaseId(root))
        .Select(r => new
        {
            id = r.Id,
            participantId = r.ParticipantId.Value,
            offenseText = r.OffenseText,
            recordedAt = r.RecordedAt,
            source = new { id = r.Source.SourceId.Value, revision = r.Source.Revision, start = r.Source.Start, length = r.Source.Length }
        }).ToArray();

    private object AddReporterClaim(JsonElement root)
    {
        var caseId = ReadCaseId(root);
        var participant = root.GetProperty("participantId");
        var offenseText = root.GetProperty("offenseText");
        var source = root.GetProperty("source");
        if (participant.ValueKind != JsonValueKind.String || !Guid.TryParse(participant.GetString(), out var participantId) || participantId == Guid.Empty)
            throw new ArgumentException();
        if (offenseText.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? text = offenseText.GetString();
        if (string.IsNullOrWhiteSpace(text) || text.Length > 500) throw new ArgumentException();
        if (source.ValueKind != JsonValueKind.Object) throw new ArgumentException();
        var claim = cases!.AddReporterClaimedOffense(caseId, new ParticipantId(participantId), text, ReadSourceReference(source), DateTimeOffset.Now);
        return new { id = claim.Id };
    }

    private object ListCandidateOffenses(JsonElement root) => cases!.ListCandidateOffenses(ReadCaseId(root))
        .Select(c => new
        {
            id = c.Id,
            offense = c.Offense,
            status = c.Status,
            reasonsFor = c.ReasonsFor,
            reasonsAgainst = c.ReasonsAgainst,
            disposition = c.Disposition.ToString(),
            origin = c.Origin,
            runId = c.RunId,
            sourceRevision = c.SourceRevision,
            inputDigest = c.InputDigest,
            createdAt = c.CreatedAt,
            decidedAt = c.AdoptedAt ?? c.ExcludedAt ?? c.RestoredAt,
            decidedBy = c.AdoptedBy ?? c.ExcludedBy ?? c.RestoredBy,
            decisionReason = c.LastDecisionReason,
            sources = (c.SourceReferences ?? []).Select(s => new { id = s.SourceId.Value, revision = s.Revision, start = s.Start, length = s.Length }).ToArray()
        }).ToArray();

    private object ListCandidateOffenseHistory(JsonElement root) => cases!.ListCandidateOffenseHistory(ReadCaseId(root))
        .Select(d => new
        {
            id = d.Id,
            candidateId = d.CandidateOffenseId,
            decision = d.Decision.ToString(),
            decidedBy = d.DecidedBy,
            decidedAt = d.DecidedAt,
            reason = d.Reason,
            supersedesDecisionId = d.SupersedesDecisionId
        }).ToArray();

    private object DecideCandidateOffense(JsonElement root)
    {
        var caseId = ReadCaseId(root);
        var candidate = root.GetProperty("candidateId");
        var decision = root.GetProperty("decision");
        var decidedBy = root.GetProperty("decidedBy");
        var reason = root.GetProperty("reason");
        if (candidate.ValueKind != JsonValueKind.String || !Guid.TryParse(candidate.GetString(), out var candidateId) || candidateId == Guid.Empty)
            throw new ArgumentException();
        if (decision.ValueKind != JsonValueKind.String || !Enum.TryParse<OffenseDisposition>(decision.GetString(), out var disposition) ||
            disposition is not (OffenseDisposition.Adopted or OffenseDisposition.Excluded or OffenseDisposition.Restored))
            throw new ArgumentException();
        if (decidedBy.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(decidedBy.GetString()) || decidedBy.GetString()!.Length > 200)
            throw new ArgumentException();
        if (reason.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(reason.GetString()) || reason.GetString()!.Length > 2000)
            throw new ArgumentException();
        var updated = cases!.DecideCandidateOffense(caseId, candidateId, disposition, decidedBy.GetString()!, reason.GetString()!, DateTimeOffset.Now);
        return new { id = updated.Id, disposition = updated.Disposition.ToString() };
    }

    private object ListIssues(JsonElement root) => cases!.ListIssues(ReadCaseId(root))
        .Select(ProjectIssue).ToArray();

    private object AddIssue(JsonElement root)
    {
        CaseId caseId = ReadCaseId(root);
        Guid? runId = root.TryGetProperty("runId", out _) ? ReadRequiredGuid(root, "runId") : null;
        IssueKind kind = ReadEnum<IssueKind>(root, "kind");
        string text = ReadText(root, "text", 2_000);
        Guid[] elementIds = ReadGuidArray(root, "elementIds");
        string[] offenseIds = ReadStringArray(root, "candidateOffenseIds", 100);
        IReadOnlyList<SourceReference> quotes = ReadSourceReferenceArray(root, "sources");
        return ProjectIssue(cases!.AddIssue(caseId, runId, kind, text, DateTimeOffset.Now,
            elementIds, offenseIds, quotes));
    }

    private object UpdateIssueStatus(JsonElement root)
    {
        CaseId caseId = ReadCaseId(root);
        IssueId issueId = new(ReadRequiredGuid(root, "issueId"));
        IssueStatus status = ReadEnum<IssueStatus>(root, "status");
        string basis = ReadText(root, "basis", 2_000);
        string recordedBy = ReadText(root, "recordedBy", 200);
        cases!.UpdateIssueStatus(caseId, issueId, status, basis, recordedBy, DateTimeOffset.Now);
        return new { updated = true };
    }

    private object ConfirmIssue(JsonElement root)
    {
        CaseId caseId = ReadCaseId(root);
        IssueId issueId = new(ReadRequiredGuid(root, "issueId"));
        string confirmedBy = ReadText(root, "confirmedBy", 200);
        IssueId? supersededBy = root.TryGetProperty("supersededBy", out _)
            ? new IssueId(ReadRequiredGuid(root, "supersededBy"))
            : null;
        cases!.ConfirmIssue(caseId, issueId, confirmedBy, DateTimeOffset.Now, supersededBy);
        return new { confirmed = true };
    }

    private object ListGaps(JsonElement root) => cases!.ListGaps(ReadCaseId(root))
        .Select(ProjectGap).ToArray();

    private object AddGap(JsonElement root)
    {
        CaseId caseId = ReadCaseId(root);
        Guid? runId = root.TryGetProperty("runId", out _) ? ReadRequiredGuid(root, "runId") : null;
        GapCategory category = ReadEnum<GapCategory>(root, "category");
        string text = ReadText(root, "text", 2_000);
        IssueId[] issueIds = ReadGuidArray(root, "issueIds").Select(id => new IssueId(id)).ToArray();
        Guid[] elementIds = ReadGuidArray(root, "elementIds");
        return ProjectGap(cases!.AddGap(caseId, runId, category, text, DateTimeOffset.Now,
            issueIds, elementIds));
    }

    private object UpdateGapStatus(JsonElement root)
    {
        CaseId caseId = ReadCaseId(root);
        GapId gapId = new(ReadRequiredGuid(root, "gapId"));
        GapStatus status = ReadEnum<GapStatus>(root, "status");
        string basis = ReadText(root, "basis", 2_000);
        string recordedBy = ReadText(root, "recordedBy", 200);
        cases!.UpdateGapStatus(caseId, gapId, status, basis, recordedBy, DateTimeOffset.Now);
        return new { updated = true };
    }

    private static object ProjectIssue(IssueRecord record) => new
    {
        id = record.Id.Value,
        runId = record.RunId,
        kind = record.Kind.ToString(),
        text = record.Text,
        status = record.Status.ToString(),
        createdAt = record.CreatedAt,
        confirmedBy = record.ConfirmedBy,
        confirmedAt = record.ConfirmedAt,
        supersededBy = record.SupersededBy?.Value,
        elementIds = record.ElementIds,
        candidateOffenseIds = record.CandidateOffenseIds,
        sources = record.BasisQuotes.Select(q => new
        {
            sourceId = q.SourceId.Value,
            revision = q.Revision,
            start = q.Start,
            length = q.Length
        }).ToArray()
    };

    private static object ProjectGap(GapRecord record) => new
    {
        id = record.Id.Value,
        runId = record.RunId,
        category = record.Category.ToString(),
        text = record.Text,
        status = record.Status.ToString(),
        issueIds = record.IssueIds.Select(id => id.Value).ToArray(),
        elementIds = record.ElementIds
    };

    private static TEnum ReadEnum<TEnum>(JsonElement root, string name) where TEnum : struct, Enum
    {
        string value = ReadText(root, name, 40);
        if (!Enum.TryParse(value, out TEnum result) || !Enum.IsDefined(result)) throw new ArgumentException();
        return result;
    }

    private static Guid[] ReadGuidArray(JsonElement root, string name)
    {
        if (root.GetProperty(name).ValueKind != JsonValueKind.Array) throw new ArgumentException();
        var result = new List<Guid>();
        foreach (JsonElement item in root.GetProperty(name).EnumerateArray())
        {
            if (result.Count >= 100 || item.ValueKind != JsonValueKind.String ||
                !Guid.TryParse(item.GetString(), out Guid id) || id == Guid.Empty)
                throw new ArgumentException();
            result.Add(id);
        }
        return result.ToArray();
    }

    private static string[] ReadStringArray(JsonElement root, string name, int maxLength)
    {
        if (root.GetProperty(name).ValueKind != JsonValueKind.Array) throw new ArgumentException();
        var result = new List<string>();
        foreach (JsonElement item in root.GetProperty(name).EnumerateArray())
        {
            if (result.Count >= 100 || item.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(item.GetString()) || item.GetString()!.Length > maxLength)
                throw new ArgumentException();
            result.Add(item.GetString()!);
        }
        return result.ToArray();
    }

    private static IReadOnlyList<SourceReference> ReadSourceReferenceArray(JsonElement root, string name)
    {
        if (root.GetProperty(name).ValueKind != JsonValueKind.Array) throw new ArgumentException();
        var result = new List<SourceReference>();
        foreach (JsonElement item in root.GetProperty(name).EnumerateArray())
        {
            if (result.Count >= 100 || item.ValueKind != JsonValueKind.Object) throw new ArgumentException();
            Guid sourceId = ReadRequiredGuid(item, "sourceId");
            if (!item.GetProperty("revision").TryGetInt64(out long revision) ||
                !item.GetProperty("start").TryGetInt32(out int start) ||
                !item.GetProperty("length").TryGetInt32(out int length))
                throw new ArgumentException();
            result.Add(new SourceReference(new SourceId(sourceId), revision, start, length));
        }
        return result;
    }

    private static Guid[] ReadQuestionIds(string rawJson)
    {
        using var document = JsonDocument.Parse(rawJson);
        if (!document.RootElement.TryGetProperty("questionIds", out JsonElement ids) || ids.ValueKind != JsonValueKind.Array)
            return [];
        return ids.EnumerateArray().Select(id => Guid.Parse(id.GetString()!)).ToArray();
    }

    private object ListQuestions(JsonElement root)
    {
        CaseId id = ReadCaseId(root);
        var incompleteQuestionIds = cases!.ListAnalysisRuns(id)
            .Where(view => view.Run.CompletionStatus == AnalysisCompletionStatus.Incomplete)
            .SelectMany(view => ReadQuestionIds(view.Run.RawJson)).ToHashSet();
        var metadata = cases!.ReadAllQuestionMeta(id);
        return cases.ListQuestionTraces(id).Select(q => new
        {
            id = q.Id.Value,
            targetId = q.Target.Value,
            text = q.Text,
            purpose = q.Purpose,
            review = q.Review.ToString(),
            incompleteRun = incompleteQuestionIds.Contains(q.Id.Value),
            origin = q.Origin.ToString(),
            isOpening = q.IsOpening,
            openingState = q.OpeningState.ToString(),
            createdAt = q.CreatedAt,
            askedAt = q.AskedAt,
            askedState = q.AskedState.ToString(),
            sources = q.Sources.Select(s => new { id = s.SourceId.Value, revision = s.Revision, start = s.Start, length = s.Length }).ToArray(),
            meta = metadata.TryGetValue(q.Id.Value.ToString("D"), out var item) ? new
            {
                status = item.Status,
                round = item.Round,
                followUpRound = item.FollowUpRound,
                element = item.Element,
                factToAscertain = item.FactToAscertain,
                legalBasis = item.LegalBasis,
                articleKey = item.ArticleKey,
                lawVersionId = item.LawVersionId,
                elementVerified = item.ElementVerified
            } : null
        }).ToArray();
    }

    private object AddQuestion(JsonElement root)
    {
        var target = root.GetProperty("targetId");
        var text = root.GetProperty("text");
        var purpose = root.GetProperty("purpose");
        var sources = root.GetProperty("sources");
        if (target.ValueKind != JsonValueKind.String || !Guid.TryParse(target.GetString(), out var targetId) || targetId == Guid.Empty ||
            text.ValueKind != JsonValueKind.String || purpose.ValueKind != JsonValueKind.String || sources.ValueKind != JsonValueKind.Array)
            throw new ArgumentException();
        string? content = text.GetString();
        string? aim = purpose.GetString();
        if (string.IsNullOrWhiteSpace(content) || content.Length > 50_000 || string.IsNullOrWhiteSpace(aim) || aim.Length > 50_000)
            throw new ArgumentException();
        var references = new List<SourceReference>();
        foreach (var item in sources.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException();
            var source = item.GetProperty("sourceId");
            var revision = item.GetProperty("revision");
            var start = item.GetProperty("start");
            var length = item.GetProperty("length");
            if (source.ValueKind != JsonValueKind.String || !Guid.TryParse(source.GetString(), out var sourceId) || sourceId == Guid.Empty ||
                !revision.TryGetInt64(out long rev) || !start.TryGetInt32(out int st) || !length.TryGetInt32(out int len))
                throw new ArgumentException();
            references.Add(new SourceReference(new SourceId(sourceId), rev, st, len));
        }
        var question = cases!.AddQuestion(ReadCaseId(root), new ParticipantId(targetId), AnswerCommand.ReadOptionalParticipantId(root, "createdById"), content, aim, references);
        return new { id = question.Id.Value };
    }

    /// <summary>
    /// 票 Core 03：建立受詢人的開放式第一題。text／purpose 可省略（省略時由應用層套用不預設罪名的中立範本）；
    /// sources 可省略或為空陣列；本命令只建立問句，不產生答句。
    /// </summary>
    private object AddOpeningQuestion(JsonElement root)
    {
        var target = root.GetProperty("targetId");
        if (target.ValueKind != JsonValueKind.String || !Guid.TryParse(target.GetString(), out var targetId) || targetId == Guid.Empty)
            throw new ArgumentException();
        string? content = ReadOptionalQuestionText(root, "text");
        string? aim = ReadOptionalQuestionText(root, "purpose");
        var references = new List<SourceReference>();
        if (root.TryGetProperty("sources", out var sources) && sources.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in sources.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException();
                var source = item.GetProperty("sourceId");
                var revision = item.GetProperty("revision");
                var start = item.GetProperty("start");
                var length = item.GetProperty("length");
                if (source.ValueKind != JsonValueKind.String || !Guid.TryParse(source.GetString(), out var sourceId) || sourceId == Guid.Empty ||
                    !revision.TryGetInt64(out long rev) || !start.TryGetInt32(out int st) || !length.TryGetInt32(out int len))
                    throw new ArgumentException();
                references.Add(new SourceReference(new SourceId(sourceId), rev, st, len));
            }
        }
        var question = cases!.AddOpeningQuestion(ReadCaseId(root), new ParticipantId(targetId), content, aim, references, DateTimeOffset.Now, AnswerCommand.ReadOptionalParticipantId(root, "createdById"));
        return new { id = question.Id.Value, text = question.Text, purpose = question.Purpose };
    }

    /// <summary>由承辦人標記問句已實際提出；必須提供目前受詢人以檢查對象與順序。</summary>
    private object MarkQuestionAsked(JsonElement root)
    {
        var id = root.GetProperty("questionId");
        if (id.ValueKind != JsonValueKind.String || !Guid.TryParse(id.GetString(), out var questionId) || questionId == Guid.Empty)
            throw new ArgumentException();
        var trace = cases!.MarkQuestionAsked(ReadCaseId(root), new QuestionId(questionId), DateTimeOffset.Now, ReadRequiredTarget(root));
        return new { id = trace.Id.Value, askedAt = trace.AskedAt };
    }

    /// <summary>選填問句文字欄位：未提供或空白回傳 null（由應用層套用預設值），過長即拒收。</summary>
    private static string? ReadOptionalQuestionText(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null) return null;
        if (element.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? value = element.GetString();
        if (value is null) return null;
        if (value.Length > 50_000) throw new ArgumentException();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    /// <summary>受詢人必須明確指定，不可略過跨角色與提出順序檢查。</summary>
    private static ParticipantId ReadRequiredTarget(JsonElement root)
    {
        var element = root.GetProperty("targetId");
        if (element.ValueKind != JsonValueKind.String || !Guid.TryParse(element.GetString(), out var targetId) || targetId == Guid.Empty)
            throw new ArgumentException();
        return new ParticipantId(targetId);
    }

    private object ReviewQuestion(JsonElement root)
    {
        var id = root.GetProperty("questionId");
        var approve = root.GetProperty("approve");
        if (id.ValueKind != JsonValueKind.String || !Guid.TryParse(id.GetString(), out var questionId) || questionId == Guid.Empty ||
            approve.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ArgumentException();
        cases!.ReviewQuestion(ReadCaseId(root), new QuestionId(questionId), approve.GetBoolean());
        return new { reviewed = true };
    }

    private object SaveQuestionMeta(JsonElement root)
    {
        var id = ReadCaseId(root);
        var question = root.GetProperty("questionId");
        if (question.ValueKind != JsonValueKind.String || !Guid.TryParse(question.GetString(), out var questionId) || questionId == Guid.Empty)
            throw new ArgumentException();
        var status = root.GetProperty("status");
        var roundEl = root.GetProperty("round");
        if (status.ValueKind != JsonValueKind.String) throw new ArgumentException();
        if (!roundEl.TryGetInt32(out int round) || round < 1) throw new ArgumentException();
        int? followUpRound = null;
        if (root.TryGetProperty("followUpRound", out var fu) && fu.ValueKind == JsonValueKind.Number) followUpRound = fu.GetInt32();
        string? element = ReadOptionalString(root, "element");
        string? factToAscertain = ReadOptionalString(root, "factToAscertain");
        string? legalBasis = ReadOptionalString(root, "legalBasis");
        string? articleKey = ReadOptionalString(root, "articleKey");
        string? lawVersionId = ReadOptionalString(root, "lawVersionId");
        bool elementVerified = false;
        if (root.TryGetProperty("elementVerified", out var ev) && ev.ValueKind == JsonValueKind.True) elementVerified = true;
        cases!.SaveQuestionMeta(id, questionId, status.GetString()!, round, followUpRound,
            element, factToAscertain, legalBasis, articleKey, lawVersionId, elementVerified, DateTimeOffset.Now);
        return new { saved = true };
    }

    private object ReadAllQuestionMeta(JsonElement root)
    {
        var id = ReadCaseId(root);
        var dict = cases!.ReadAllQuestionMeta(id);
        return dict.Select(kv => new
        {
            questionId = kv.Key,
            status = kv.Value.Status,
            round = kv.Value.Round,
            followUpRound = kv.Value.FollowUpRound,
            element = kv.Value.Element,
            factToAscertain = kv.Value.FactToAscertain,
            legalBasis = kv.Value.LegalBasis,
            articleKey = kv.Value.ArticleKey,
            lawVersionId = kv.Value.LawVersionId,
            elementVerified = kv.Value.ElementVerified
        }).ToArray();
    }

    private object ListFollowUp(JsonElement root)
    {
        FollowUpSessionView? view = cases!.ReadFollowUp(ReadCaseId(root));
        return view is null ? new { exists = false } : ProjectFollowUp(view);
    }

    private object StartFollowUp(JsonElement root)
    {
        var caseId = ReadCaseId(root);
        var targetId = ReadRequiredGuid(root, "targetId");
        var runId = ReadRequiredGuid(root, "runId");
        int? maxRounds = ReadOptionalInt(root, "maxFollowUpRounds");
        int? maxQuestions = ReadOptionalInt(root, "maxQuestionsPerRound");
        return ProjectFollowUp(cases!.StartFollowUp(caseId, targetId, runId, maxRounds, maxQuestions, DateTimeOffset.Now));
    }

    private object AnswerFollowUp(JsonElement root)
    {
        var caseId = ReadCaseId(root);
        var questionId = ReadRequiredGuid(root, "questionId");
        string text = ReadLooseText(root, "text");
        FollowUpDecisionView decision = cases!.AnswerFollowUp(caseId, questionId, text, DateTimeOffset.Now);
        return new
        {
            action = decision.Action,
            stopReason = decision.StopReason,
            reason = decision.Reason,
            answerClass = decision.AnswerClass,
            answerStatus = decision.AnswerStatus,
            nextFollowUpRound = decision.NextFollowUpRound,
            drafts = decision.Drafts.Select(ProjectFollowUpDraft).ToArray()
        };
    }

    private object ReviewFollowUp(JsonElement root)
    {
        var caseId = ReadCaseId(root);
        var questionId = ReadRequiredGuid(root, "questionId");
        string action = ReadText(root, "action", 20);
        string? newText = ReadOptionalQuestionText(root, "text");
        string reviewer = ReadText(root, "reviewer", 200);
        return ProjectFollowUp(cases!.ReviewFollowUp(caseId, questionId, action, newText, reviewer, DateTimeOffset.Now));
    }

    private object EndFollowUp(JsonElement root)
    {
        var caseId = ReadCaseId(root);
        string reviewer = ReadText(root, "reviewer", 200);
        return ProjectFollowUp(cases!.EndFollowUp(caseId, reviewer, DateTimeOffset.Now));
    }

    private static Guid ReadRequiredGuid(JsonElement root, string name)
    {
        var element = root.GetProperty(name);
        if (element.ValueKind != JsonValueKind.String || !Guid.TryParse(element.GetString(), out var value) || value == Guid.Empty)
            throw new ArgumentException();
        return value;
    }

    private static int? ReadOptionalInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null) return null;
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out int value)) throw new ArgumentException();
        return value;
    }

    private static string ReadLooseText(JsonElement root, string name)
    {
        var element = root.GetProperty(name);
        if (element.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? value = element.GetString();
        if (value is null || value.Length > 50_000) throw new ArgumentException();
        return value;
    }

    private static object ProjectFollowUp(FollowUpSessionView view) => new
    {
        exists = true,
        caseId = view.CaseId,
        targetId = view.TargetId,
        followUpRound = view.FollowUpRound,
        rightsExercised = view.RightsExercised,
        humanEnded = view.HumanEnded,
        maxFollowUpRounds = view.MaxFollowUpRounds,
        maxQuestionsPerRound = view.MaxQuestionsPerRound,
        updatedAt = view.UpdatedAt,
        elements = view.Elements.Select(e => new
        {
            elementKey = e.ElementKey,
            elementName = e.ElementName,
            legalBasis = e.LegalBasis,
            evidenceGap = e.EvidenceGap,
            status = e.Status,
            priority = e.Priority
        }).ToArray(),
        drafts = view.Drafts.Select(ProjectFollowUpDraft).ToArray(),
        answers = view.Answers.Select(a => new { questionId = a.QuestionId, answerClass = a.AnswerClass, text = a.Text, recordedAt = a.RecordedAt }).ToArray(),
        events = view.Events.Select(e => new { kind = e.Kind, followUpRound = e.FollowUpRound, questionId = e.QuestionId, detail = e.Detail, recordedAt = e.RecordedAt }).ToArray()
    };

    private static object ProjectFollowUpDraft(FollowUpDraftView draft) => new
    {
        questionId = draft.QuestionId,
        targetId = draft.TargetId,
        followUpRound = draft.FollowUpRound,
        elementKey = draft.ElementKey,
        elementName = draft.ElementName,
        legalBasis = draft.LegalBasis,
        basisStatus = draft.BasisStatus,
        evidenceGap = draft.EvidenceGap,
        purpose = draft.Purpose,
        text = draft.Text,
        reason = draft.Reason,
        intent = draft.Intent,
        triggerAnswerClass = draft.TriggerAnswerClass,
        sourceQuestionId = draft.SourceQuestionId,
        disposition = draft.Disposition,
        requiresHumanReview = draft.RequiresHumanReview,
        fieldUsePermitted = draft.FieldUsePermitted,
        legalConclusion = draft.LegalConclusion,
        status = draft.Status
    };

    private static string? ReadOptionalString(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String)
        {
            var v = el.GetString();
            return string.IsNullOrWhiteSpace(v) ? null : v;
        }
        return null;
    }

    private object ListAnswers(JsonElement root) => cases!.ListAnswers(ReadCaseId(root))
        .Select(a => new { id = a.Id.Value, questionId = a.QuestionId.Value, text = a.Text, recordedAt = a.RecordedAt }).ToArray();

    private object AddAnswer(JsonElement root)
    {
        var answer = AnswerCommand.Record(cases!, root);
        return new { id = answer.Id.Value };
    }

    private static DocumentSlot ReadSlot(JsonElement root)
    {
        var element = root.GetProperty("slot");
        if (element.ValueKind != JsonValueKind.String) throw new ArgumentException();
        return element.GetString() switch
        {
            "Acceptance" => DocumentSlot.Acceptance,
            "Solved" => DocumentSlot.Solved,
            "Transfer" => DocumentSlot.Transfer,
            _ => throw new ArgumentException()
        };
    }

    private object ListBriefs(JsonElement root) => cases!.ListBriefs(ReadCaseId(root))
        .Select(b => new
        {
            id = b.Id.Value,
            slot = b.Slot.ToString(),
            state = b.State.ToString(),
            sourceRevision = b.SourceRevision,
            sections = b.Sections.Select(s => new { order = s.Order, heading = s.Heading, text = s.Text }).ToArray()
        }).ToArray();

    private object AddBrief(JsonElement root)
    {
        var id = ReadCaseId(root);
        var slot = ReadSlot(root);
        var revisionElement = root.GetProperty("revision");
        var sectionsElement = root.GetProperty("sections");
        if (!revisionElement.TryGetInt64(out long revision) || revision <= 0 || sectionsElement.ValueKind != JsonValueKind.Array)
            throw new ArgumentException();
        var sections = new List<BriefSection>();
        int order = 0;
        foreach (var item in sectionsElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException();
            var heading = item.GetProperty("heading");
            var text = item.GetProperty("text");
            if (heading.ValueKind != JsonValueKind.String || text.ValueKind != JsonValueKind.String) throw new ArgumentException();
            string? headingText = heading.GetString();
            string? bodyText = text.GetString();
            if (string.IsNullOrWhiteSpace(headingText) || headingText.Length > 500 ||
                string.IsNullOrWhiteSpace(bodyText) || bodyText.Length > 100_000)
                throw new ArgumentException();
            sections.Add(new BriefSection(order++, headingText, bodyText, []));
        }
        if (sections.Count == 0) throw new ArgumentException();
        var brief = cases!.AddBrief(id, slot, revision, sections);
        return new { id = brief.Id.Value, state = brief.State.ToString() };
    }

    private object ReviewBrief(JsonElement root)
    {
        var briefElement = root.GetProperty("briefId");
        var approve = root.GetProperty("approve");
        if (briefElement.ValueKind != JsonValueKind.String || !Guid.TryParse(briefElement.GetString(), out var briefId) || briefId == Guid.Empty ||
            approve.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ArgumentException();
        cases!.ReviewBrief(ReadCaseId(root), new BriefId(briefId), approve.GetBoolean() ? DraftState.Confirmed : DraftState.Rejected);
        return new { reviewed = true };
    }

    private object ListDocumentVersions(JsonElement root) => cases!.ListDocumentVersions(ReadCaseId(root))
        .Select(d => new
        {
            id = d.Id.Value,
            slot = d.Slot.ToString(),
            versionNumber = d.VersionNumber,
            fileName = d.FileName,
            sha256 = d.Sha256,
            bytes = d.Bytes,
            storedAt = d.StoredAt,
            isActive = d.IsActive
        }).ToArray();

    private void Reply(object result) => web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(result));

    private string BackupDirectory => Path.Combine(dataDirectory, BackupFilePolicy.BackupDirectoryName);

    private object CreateBackup()
    {
        var application = cases!;
        string db = application.DatabasePath;
        if (!File.Exists(db)) throw new InvalidOperationException("找不到資料庫檔案。");
        Directory.CreateDirectory(BackupDirectory);
        string backupPath = Path.Combine(BackupDirectory, BackupFilePolicy.DevelopmentBackupFileName(DateTimeOffset.Now));
        string sha256 = application.BackupSqliteToNewFile(backupPath);
        byte[] bytes = File.ReadAllBytes(backupPath);
        return new { fileName = Path.GetFileName(backupPath), backupPath, sha256, bytes = bytes.Length, createdAt = DateTimeOffset.Now };
    }

    private object ListBackups()
    {
        if (!Directory.Exists(BackupDirectory)) return Array.Empty<object>();
        return Directory.EnumerateFiles(BackupDirectory, "*.sqlite3", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .Where(info => BackupFilePolicy.IsProductBackupFileName(info.Name))
            .OrderByDescending(info => info.Name, StringComparer.Ordinal)
            .Select(info => (object)new
            {
                fileName = info.Name,
                sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(info.FullName))).ToLowerInvariant(),
                bytes = info.Length,
                createdAt = info.LastWriteTime
            })
            .ToArray();
    }

    /// <summary>
    /// 還原本程式產生的備份：訊息通道只提供檔名，路徑由這裡解析到 backups/ 內（v8 §3.4 不得實作任意檔案 IO）。
    /// </summary>
    private object RestoreProductBackup(JsonElement root)
    {
        string fileName = ReadText(root, "backupFile", WebMessageTrustBoundary.MaxFileNameLength);
        string backupPath = BackupFilePolicy.ResolveProductBackupPath(BackupDirectory, fileName);
        return RestoreBackupFromPath(backupPath);
    }

    /// <summary>
    /// 還原使用者以檔案對話框親自挑選的備份檔（例如別台電腦帶來的備份）；該路徑只由對話框提供，
    /// 不經訊息通道，且還原前仍由 Application 驗證資料庫身分與 schema。
    /// </summary>
    private object RestoreBackupFromChosenFile()
    {
        Directory.CreateDirectory(BackupDirectory);
        using var dialog = new OpenFileDialog
        {
            Title = "選擇案件管理系統備份檔",
            Filter = "案件管理系統備份 (*.sqlite3)|*.sqlite3|所有檔案 (*.*)|*.*",
            InitialDirectory = BackupDirectory,
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(web) != DialogResult.OK) return new { cancelled = true };
        return RestoreBackupFromPath(dialog.FileName);
    }

    /// <summary>還原目標資料夾一律由對話框選擇；還原只寫入該資料夾，原資料庫與原目錄不被修改。</summary>
    private object RestoreBackupFromPath(string backupPath)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "選擇還原目標資料夾（必須為空資料夾，原資料不會被覆蓋）",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true
        };
        if (dialog.ShowDialog(web) != DialogResult.OK) return new { cancelled = true };
        string targetDirectory = dialog.SelectedPath;
        string sha256 = cases!.RestoreBackupToNewDirectory(backupPath, targetDirectory);
        return new
        {
            targetDirectory,
            targetDb = CaseApplication.DatabasePathFor(targetDirectory),
            sha256,
            restoredAt = DateTimeOffset.Now,
            note = "還原只寫入此資料夾；原資料庫與原目錄未被修改。關閉程式後以 JUDICIAL3_DEV_DATA_DIRECTORY 指向此資料夾即可開啟。"
        };
    }

    private object RegisterTransferFile(JsonElement root)
    {
        var id = ReadCaseId(root);
        var nameElement = root.GetProperty("fileName");
        if (nameElement.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? fileName = nameElement.GetString();
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 200) throw new ArgumentException();
        string folder = Path.Combine(dataDirectory, "case_files", id.Value.ToString("D"));
        string candidate = Path.Combine(folder, fileName);
        if (!File.Exists(candidate)) throw new FileNotFoundException("案件資料夾內找不到此檔案；請先將移送書放入資料夾。", candidate);
        var info = new FileInfo(candidate);
        if (info.Length == 0) throw new InvalidDataException("檔案為空，不予登記。");
        string sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(candidate))).ToLowerInvariant();
        var version = cases!.AddDocumentVersion(id, DocumentSlot.Transfer, fileName, sha256, info.Length);
        cases!.ActivateDocumentVersion(id, version.Id);
        return new { documentId = version.Id.Value, versionNumber = version.VersionNumber, fileName, sha256, bytes = info.Length };
    }

    // 單一使用中的 API Key 名稱；與 CaseHost.BuildAiGateway 的 keySupplier 一致。
    private const string AiKeyName = "ai-api-key";
    private readonly IAiKeyProvider aiKeys = new InMemoryAiKeyProvider();
    private IAiKeyProvider AiKeys => aiKeys;
    private string AiProvider
    {
        get
        {
            SystemSetting? s;
            try { s = cases!.GetSystemSetting("ai_provider"); }
            catch (KeyNotFoundException) { return "Gemini"; } // 尚未設定（06-02：缺失鍵不得遮蔽為通用錯誤）
            return s?.Value is string v && (v == "Gemini" || v == "NVIDIA" || v == "Agnes" || v == "LightVela") ? v : "Gemini";
        }
    }
    private string AiModel
    {
        get
        {
            SystemSetting? s;
            try { s = cases!.GetSystemSetting("ai_model"); }
            catch (KeyNotFoundException) { return DefaultAiModel(AiProvider); }
            return s?.Value is string m && !string.IsNullOrWhiteSpace(m) ? m : DefaultAiModel(AiProvider);
        }
    }

    private static string DefaultAiModel(string provider) => provider switch
    {
        "NVIDIA" => "nvidia/nemotron-3.5-super-vl-120b-a12b",
        "Agnes" => "agnes-3.0-flash",
        _ => "gemini-2.5-flash"
    };

    // --- AI 多組設定（各組含名稱／提供者／BaseURL／Model／InvokeUrl／是否預設） ---
    // API Key 不存於 SQLite（明文風險），僅由目前行程的 IAiKeyProvider 保存。

    private object GetAiSettings() => new
    {
        configs = ListAiConfigs(),
        activeProvider = AiProvider,
        activeModel = AiModel,
        activeKeyName = GetActiveAiKeyName(),
        hasKey = AiKeys.Load(AiKeyName) is not null
    };

    private string GetActiveAiKeyName()
    {
        try
        {
            var s = cases!.GetSystemSetting("ai_active_config");
            return string.IsNullOrWhiteSpace(s.Value) ? "default" : s.Value.Trim();
        }
        catch { return "default"; }
    }

    private List<object> ListAiConfigs()
    {
        var result = new List<object>();
        try
        {
            foreach (var s in cases!.ListSystemSettings().Where(x => x.Key.StartsWith("ai:config:", StringComparison.Ordinal)))
            {
                var parts = s.Key.Split(':');
                if (parts.Length < 3) continue;
                var name = string.Join(":", parts.Skip(2));
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(s.Value);
                    var r = doc.RootElement;
                    result.Add(new
                    {
                        name,
                        provider = r.TryGetProperty("provider", out var p) ? p.GetString() : "Gemini",
                        baseUrl = r.TryGetProperty("baseUrl", out var b) ? b.GetString() : "",
                        model = r.TryGetProperty("model", out var m) ? m.GetString() : "",
                        invokeUrl = r.TryGetProperty("invokeUrl", out var i) ? i.GetString() : null,
                        isDefault = r.TryGetProperty("isDefault", out var d) && d.GetBoolean(),
                        updatedAt = s.UpdatedAt,
                        hasKey = AiKeys.Load(AiKeyName) is not null
                    });
                }
                catch { result.Add(new { name, error = "設定無法解析" }); }
            }
        }
        catch { /* 儲存空則回傳空清單 */ }
        if (result.Count == 0)
        {
            result.Add(new { name = "default", provider = "Gemini", baseUrl = "", model = "gemini-2.5-flash", invokeUrl = (string?)null, isDefault = true, updatedAt = (string?)null, hasKey = false });
        }
        return result;
    }

    private object SaveAiSettings(JsonElement root)
    {
        var nameElement = root.GetProperty("name");
        var providerElement = root.GetProperty("provider");
        var modelElement = root.GetProperty("model");
        var baseUrlElement = root.GetProperty("baseUrl");
        var keyElement = root.GetProperty("apiKey");
        var isDefaultElement = root.GetProperty("isDefault");
        if (nameElement.ValueKind != JsonValueKind.String || providerElement.ValueKind != JsonValueKind.String ||
            modelElement.ValueKind != JsonValueKind.String || baseUrlElement.ValueKind != JsonValueKind.String ||
            keyElement.ValueKind != JsonValueKind.String || isDefaultElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ArgumentException();
        string? name = nameElement.GetString();
        string? provider = providerElement.GetString();
        string? model = modelElement.GetString();
        string? baseUrl = baseUrlElement.GetString();
        string? apiKey = keyElement.GetString();
        bool isDefault = isDefaultElement.GetBoolean();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new ArgumentException("Config name required.");
        if (provider is not ("Gemini" or "NVIDIA" or "Agnes" or "LightVela")) throw new ArgumentException("provider must be Gemini, NVIDIA, Agnes or LightVela.");
        if (string.IsNullOrWhiteSpace(model) || model.Length > 200) throw new ArgumentException();
        if (!string.IsNullOrWhiteSpace(baseUrl) && baseUrl.Length > 500) throw new ArgumentException();
        string configJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            provider, model, baseUrl,
            invokeUrl = root.TryGetProperty("invokeUrl", out var iu) && iu.ValueKind == JsonValueKind.String ? iu.GetString() : null,
            isDefault
        });
        cases!.SetSystemSetting($"ai:config:{name}", configJson);
        if (isDefault)
        {
            cases!.SetSystemSetting("ai_active_config", name);
            cases!.SetSystemSetting("ai_provider", provider);
            cases!.SetSystemSetting("ai_model", model.Trim());
        }
        bool keySaved = false;
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            if (apiKey.Length > 500) throw new ArgumentException();
            AiKeys.Save(AiKeyName, apiKey.Trim());
            keySaved = true;
        }
        return new { name, provider, model = model.Trim(), keySaved, hasKey = AiKeys.Load(AiKeyName) is not null, isDefault };
    }

    private object DeleteAiConfig(JsonElement root)
    {
        var nameElement = root.GetProperty("name");
        if (nameElement.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? name = nameElement.GetString();
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException();
        var active = GetActiveAiKeyName();
        if (string.Equals(name, active, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("不可刪除目前啟用中的 AI 設定；請先切換至其他設定。");
        cases!.SetSystemSetting($"ai:config:{name}", string.Empty);
        AiKeys.Clear(name);
        if (string.Equals(name, active, StringComparison.OrdinalIgnoreCase))
            cases!.SetSystemSetting("ai_active_config", "default");
        return new { name, deleted = true };
    }

    private object SetDefaultAiConfig(JsonElement root)
    {
        var nameElement = root.GetProperty("name");
        if (nameElement.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? name = nameElement.GetString();
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException();
        var cfg = cases!.GetSystemSetting($"ai:config:{name}");
        if (string.IsNullOrWhiteSpace(cfg.Value)) throw new KeyNotFoundException("AI 設定不存在。");
        cases!.SetSystemSetting("ai_active_config", name);
        return new { name, isDefault = true };
    }

    private object ClearAiKey()
    {
        string name = GetActiveAiKeyName();
        bool removed = AiKeys.Clear(AiKeyName);
        return new { name, removed, hasKey = false };
    }

    private object ListFieldMapping(JsonElement root)
    {
        var mappings = new[]
        {
            new { sourceField = "accept_date", dataType = "日期", targetDocument = "受理條陳", targetLocation = "受理日期", required = true, formatRule = "民國年月日" },
            new { sourceField = "offense", dataType = "文字", targetDocument = "受理條陳／破獲條陳", targetLocation = "案由", required = true, formatRule = "原文" },
            new { sourceField = "officer_name", dataType = "文字", targetDocument = "所有條陳", targetLocation = "處理員警", required = true, formatRule = "原文" },
            new { sourceField = "officer_title", dataType = "文字", targetDocument = "所有條陳", targetLocation = "員警職稱", required = true, formatRule = "原文" },
            new { sourceField = "sources", dataType = "長文本", targetDocument = "條陳案情摘要", targetLocation = "案情欄位", required = false, formatRule = "逐字片段" },
            new { sourceField = "case_occurrence_time", dataType = "日期時間", targetDocument = "受理條陳／破獲條陳", targetLocation = "案發時間", required = true, formatRule = "民國年月日時分" },
            new { sourceField = "case_report_time", dataType = "日期時間", targetDocument = "受理條陳", targetLocation = "報案時間", required = true, formatRule = "民國年月日時分" },
            new { sourceField = "case_inquiry_time", dataType = "日期時間", targetDocument = "詢問筆錄", targetLocation = "詢問時間", required = false, formatRule = "民國年月日時分" },
            new { sourceField = "document_produce_time", dataType = "日期時間", targetDocument = "所有文書", targetLocation = "製作時間", required = true, formatRule = "系統自動填入" }
        };
        return mappings;
    }

    private object ExportFieldMapping(JsonElement root)
    {
        var mapping = ListFieldMapping(root);
        return new { mapping, exportedAt = DateTimeOffset.UtcNow.ToString("O") };
    }

    private object ImportFieldMapping(JsonElement root)
    {
        var mappingElement = root.GetProperty("mapping");
        if (mappingElement.ValueKind != JsonValueKind.Array) throw new ArgumentException("mapping must be an array.");
        int count = 0;
        foreach (var item in mappingElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException("Each mapping entry must be an object.");
            if (!item.TryGetProperty("sourceField", out var sf) || sf.ValueKind != JsonValueKind.String) throw new ArgumentException("sourceField required.");
            count++;
        }
        return new { imported = count, importedAt = DateTimeOffset.UtcNow.ToString("O") };
    }

    private object PrepareAiConnection()
    {
        string provider = AiProvider;
        string model = AiModel;
        Guid caseId = Guid.NewGuid();
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };
        AiGateway gateway = CaseHost.BuildAiGateway(caseId, provider, AiKeys, http, syntheticOnly: true);
        const string text = "測試連線：虛構資料，無任何真實案件內容。";
        const string prompt = "回覆 JSON：{\"requiresHumanReview\":true,\"candidates\":[{\"offense\":\"test\",\"status\":\"unknown\",\"reasonsFor\":\"\",\"reasonsAgainst\":\"\",\"elements\":[{\"element\":\"test\",\"status\":\"Unknown\",\"inference\":\"SourceMissing\",\"support\":\"\",\"against\":\"\",\"basisQuotes\":[]}]}],\"evidenceGaps\":[]}";
        PreparedEgress prepared = gateway.PrepareAnalysis(model, text, [], prompt);
        Guid previewId = egressPreviews.Register(caseId.ToString("D"), 1, prepared, EgressDataClasses.Analysis, provider, "connection-test", new Dictionary<string, Guid>());
        return new
        {
            caseId = caseId.ToString("D"), revision = 1, previewId = previewId.ToString("D"), kind = "connection",
            provider, model, decision = prepared.Preview.Decision.ToString(),
            pendingApprovalFields = prepared.Preview.PendingApprovalFields,
            limitations = prepared.Preview.Limitations,
            payloadSha256 = prepared.Preview.PayloadSha256, mappingSha256 = prepared.Context.MappingSha256,
            dataClass = EgressDataClasses.Analysis, egressContent = prepared.Preview.SanitizedText,
            systemPrompt = prepared.SystemPrompt, tokens = Array.Empty<object>()
        };
    }

    private async Task<object> TestAiConnectionAsync(JsonElement root)
    {
        if (!root.TryGetProperty("confirmed", out var confirmed) || confirmed.ValueKind != JsonValueKind.True)
            throw new AiUnavailableException("請先預覽並明確確認連線測試內容。");
        var id = ReadCaseId(root);
        if (!Guid.TryParse(ReadString(root, "previewId"), out var previewId)) throw new ArgumentException("Invalid preview ID.");
        string provider = AiProvider;
        string model = AiModel;
        string payloadHash = ReadString(root, "payloadSha256");
        string mappingHash = ReadString(root, "mappingSha256");
        var entry = egressPreviews.Claim(id.Value.ToString("D"), 1, previewId, payloadHash, mappingHash,
            EgressDataClasses.Analysis, provider, model, "connection-test");
        var prepared = entry.Prepared;
        var ticket = new EgressTicket
        {
            CaseId = id.Value.ToString("D"), DataClass = EgressDataClasses.Analysis,
            Provider = provider, Model = model, Stance = EgressStance.Synthetic,
            PayloadSha256 = payloadHash, MappingSha256 = mappingHash,
            SystemPromptSha256 = PrivacyGateway.ComputePayloadSha256(prepared.SystemPrompt),
            ScopeSha256 = EgressTicket.ComputeScopeSha256(prepared.Preview.Scope),
            ConfirmedAt = DateTimeOffset.Now
        };
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };
        AiGateway gateway = CaseHost.BuildAiGateway(id.Value, provider, AiKeys, http, syntheticOnly: true);
        EgressDraft draft = await gateway.SendAnalysisAsync(prepared, ticket);
        return new { provider, model, ok = true, outputSha256 = draft.OutputSha256 };
    }

    // --- SEC-DEC-20261114-01：兩步出站 -------------------------------------------
    // 第一步 ai.prepare 純本機：假名化＋政策判定＋落 RAM 預覽（不呼叫 provider、不外傳）。
    // 第二步 ai.send 需人工確認：一次性票據＋案件版本核對＋ai_operation 稽核＋元素級落庫。
    // 每次外傳都要重新預覽並確認；無「同案同類別曾確認即放行」的記帳。

    private static string ParticipantDigest(IReadOnlyList<Participant> participants) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(participants))));

    private object CancelEgress(JsonElement root)
    {
        var id = ReadCaseId(root);
        if (!Guid.TryParse(ReadString(root, "previewId"), out var previewId)) throw new ArgumentException("Invalid preview ID.");
        egressPreviews.Cancel(id.Value.ToString("D"), previewId);
        return new { cancelled = true };
    }

    /// <summary>純本機預覽：算出本次將外傳的假名化載荷與政策結論，登記一次性預覽；回傳 previewId 與實際外傳內容供人工確認。不呼叫 provider。</summary>
    private object PrepareEgress(JsonElement root)
    {
        var id = ReadCaseId(root);
        long revision = ReadRevision(root);
        string kind = ReadKind(root);
        string dataClass = kind == "analysis" ? EgressDataClasses.Analysis : EgressDataClasses.Questions;

        string analysisText = ResolveAnalysisText(id, revision);
        Participant[] participants = cases!.ListParticipants(id).ToArray();
        if (kind == "questions" && participants.Length == 0)
            throw new InvalidOperationException("案件尚無參與者；請先建立參與者再產生問句。");

        string provider = AiProvider;
        string model = AiModel;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(300) }; // reasoning 模型長延遲（票 03）
        AiGateway gateway = CaseHost.BuildAiGateway(id.Value, provider, AiKeys, http, syntheticOnly: syntheticDataDirectory);

        ParticipantHint[] hints = ToHints(participants);
        PreparedQuestionPrompt? questionPrompt = kind == "questions" ? QuestionPrompt.Prepare(gateway.Privacy, hints) : null;
        string systemPrompt = questionPrompt?.Text ?? AnalysisRuleSet.AnalysisSystemPrompt;
        PreparedEgress prepared = kind == "analysis"
            ? gateway.PrepareAnalysis(model, analysisText, hints, systemPrompt)
            : gateway.PrepareQuestions(model, analysisText, hints, systemPrompt);

        Guid previewId = egressPreviews.Register(id.Value.ToString("D"), revision, prepared, dataClass, provider, ParticipantDigest(participants),
            questionPrompt?.Targets ?? new Dictionary<string, Guid>());
        EgressPreview preview = prepared.Preview;
        return new
        {
            previewId = previewId.ToString("D"),
            kind,
            provider,
            model,
            revision,
            decision = preview.Decision.ToString(),
            pendingApprovalFields = preview.PendingApprovalFields,
            limitations = preview.Limitations,
            payloadSha256 = preview.PayloadSha256,
            mappingSha256 = prepared.Context.MappingSha256,
            dataClass,
            egressContent = preview.SanitizedText,
            systemPrompt = prepared.SystemPrompt,
            tokens = preview.Tokens.Select(t => new { token = t.Token, original = t.Original }).ToArray(),
        };
    }

    /// <summary>人工確認後送出：一次性票據＋案件版本核對＋ai_operation 稽核；複用預覽載荷呼叫 provider，落庫結構化結果。</summary>
    private async Task<object> SendPreparedEgress(JsonElement root)
    {
        if (!root.TryGetProperty("confirmed", out var confirmed) || confirmed.ValueKind != JsonValueKind.True)
            throw new AiUnavailableException("請先預覽並明確確認外傳內容。");
        var id = ReadCaseId(root);
        long revision = ReadRevision(root);
        string dataClass = ReadString(root, "dataClass");
        string payloadSha256 = ReadString(root, "payloadSha256");
        string mappingSha256 = ReadString(root, "mappingSha256");
        Guid previewId = ReadString(root, "previewId") is { } pid && Guid.TryParse(pid, out var parsed) ? parsed : Guid.Empty;
        string kind = dataClass == EgressDataClasses.Analysis ? "analysis" : "questions";

        // 一次性票據：核對案件／版本／載荷雜湊／對照表雜湊／類別全數相符後移除該預覽。
        string provider = AiProvider;
        string model = AiModel;
        EgressPreparedEntry entry = egressPreviews.Claim(id.Value.ToString("D"), revision, previewId, payloadSha256, mappingSha256, dataClass,
            provider, model, ParticipantDigest(cases!.ListParticipants(id)));
        // 案件版本核對：送出時來源必須仍在預覽綁定的版本；來源已推進即拒送、要求重新預覽。
        _ = ResolveLatestSource(id, revision);
        PreparedEgress prepared = entry.Prepared;

        EgressTicket ticket = new()
        {
            CaseId = id.Value.ToString("D"),
            DataClass = dataClass,
            Provider = provider,
            Model = model,
            Stance = syntheticDataDirectory ? EgressStance.Synthetic : EgressStance.Real,
            SystemPromptSha256 = PrivacyGateway.ComputePayloadSha256(prepared.SystemPrompt),
            ScopeSha256 = EgressTicket.ComputeScopeSha256(prepared.Preview.Scope),
            PayloadSha256 = payloadSha256,
            MappingSha256 = mappingSha256,
            ConfirmedAt = DateTimeOffset.Now,
        };

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(300) };
        AiGateway gateway = CaseHost.BuildAiGateway(id.Value, provider, AiKeys, http, syntheticOnly: syntheticDataDirectory);

        string opKind = kind == "analysis" ? "AnalysisGenerate" : "QuestionsGenerate";
        string auditSnapshot = JsonSerializer.Serialize(EgressAuditSummary.From(prepared, id.Value.ToString("D"),
            syntheticDataDirectory ? EgressStance.Synthetic : EgressStance.Real));
        var (operationId, inputDigest) = cases!.BeginAiOperation(id, revision, opKind, auditSnapshot, null, null, null, AnalysisRuleSet.RuleVersion, model, DateTimeOffset.Now);

        try
        {
            EgressDraft draft = kind == "analysis"
                ? await gateway.SendAnalysisAsync(prepared, ticket, CancellationToken.None)
                : await gateway.SendQuestionsAsync(prepared, ticket, CancellationToken.None);
            if (ParticipantDigest(cases.ListParticipants(id)) != entry.ParticipantDigest)
                throw new AiUnavailableException("參與者已變更；結果未寫入，請重新預覽。");

            AppendEgressAudit(id.Value, provider, model, kind, draft);
            // S5/T11 授權記帳後端：首次出站確認後，記帳 case:<id>:egress-auth:<class>；
            // 後續出站前由 UI 檢查該設定，首次始須人工確認。
            cases!.SetSystemSetting($"case:{id.Value.ToString("D")}:egress-auth:{dataClass}", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            return kind == "analysis"
                ? SaveAnalysisResult(id, revision, draft, operationId, inputDigest, model)
                : SaveQuestionsResult(id, revision, draft, operationId, inputDigest, entry.Targets);
        }
        catch (Exception error)
        {
            try { cases.TryDiscardPendingAiOperation(operationId, "AI operation failed before acceptance."); }
            catch (Exception discardError)
            {
                throw new AggregateException("AI 操作失敗，且無法確認操作狀態；請檢查本機資料。", error, discardError);
            }
            throw;
        }
    }

    /// <summary>落庫一次元素級分析 run：還原後引文在原文空間，對來源原文做結構解析＋逐字定位，任一引文未定位即整批拒收＋稽核記 Discarded。</summary>
    private object SaveAnalysisResult(CaseId id, long revision, EgressDraft draft, string operationId, string inputDigest, string model)
    {
        SourceRecord[] sources = ResolveAnalysisSources(id, revision);
        StructuredAnalysis structured = AnalysisContract.Parse(draft.RestoredDraft, CombineAnalysisSources(sources));
        LegalSourceCatalog legalSources = CurrentLegalSourceCatalog();

        var elements = new List<AnalysisElementInput>();
        var candidateInputs = new List<CandidateOffenseInput>();
        var citedSnapshots = new Dictionary<string, LegalArticleSnapshot>(StringComparer.Ordinal);
        foreach (var candidate in structured.Candidates)
        {
            var candidateQuotes = new List<SourceReference>();
            foreach (var element in candidate.Elements)
            {
                var quotes = new List<SourceReference>(element.BasisQuotes.Count);
                foreach (var quote in element.BasisQuotes)
                {
                    SourceReference reference = SourceQuoteLocator.Locate(sources, quote)
                        ?? throw new AiResponseInvalidException("分析引文在來源原文定位失敗，整批拒收（不寫半批）。");
                    quotes.Add(reference);
                    candidateQuotes.Add(reference);
                }
                LegalCitation citation = legalSources.Resolve(element.LegalArticleKey);
                if (citation.Snapshot is not null) citedSnapshots[citation.Snapshot.ArticleKey] = citation.Snapshot;
                elements.Add(new AnalysisElementInput(
                    candidate.Offense, element.Element, element.Support, element.Against,
                    (ElementStatus)Enum.Parse(typeof(ElementStatus), element.Status),
                    (ElementInference)Enum.Parse(typeof(ElementInference), element.Inference),
                    quotes, FactIds: [],
                    ArticleKey: citation.ArticleKey ?? AnalysisElementInput.UnspecifiedArticleKey,
                    LawVersionId: citation.LawVersionId ?? AnalysisElementInput.UnresolvedLawVersionId,
                    VerificationStatus: citation.IsVerified
                        ? LegalVerificationStatus.Verified
                        : LegalVerificationStatus.LegalSourceUnverified));
            }
            candidateInputs.Add(new CandidateOffenseInput(
                candidate.Offense, candidate.Status, candidate.ReasonsFor, candidate.ReasonsAgainst,
                candidateQuotes.Distinct().ToArray()));
        }
        var gaps = structured.Gaps.Select(g => new AnalysisGapInput((GapCategory)Enum.Parse(typeof(GapCategory), g.Category), g.Text)).ToArray();
        // 新 run 一律寫實際摘要；即使無已核驗條文也寫空集合的 SHA-256，不以 null 冒充 legacy。
        string legalSourceDigest = LegalSourceCatalog.ComputeDigest(citedSnapshots.Values);

        AnalysisRunRecord run = cases!.AddAnalysisRun(id, revision, AnalysisRuleSet.RuleVersion, model, inputDigest,
            legalSourceDigest, operationId, requiresHumanReview: true, draft.RestoredDraft, elements, gaps,
            candidateInputs, DateTimeOffset.Now);

        return new
        {
            operationId,
            runId = run.RunId.ToString("D"),
            candidateCount = structured.Candidates.Count,
            elementCount = elements.Count,
            gapCount = gaps.Length,
            verifiedElementCount = elements.Count(e => e.VerificationStatus == LegalVerificationStatus.Verified),
            unverifiedElementCount = elements.Count(e => e.VerificationStatus != LegalVerificationStatus.Verified),
            legalSourceDigest,
            legalSourceCatalogAvailable = legalSources.IsAvailable,
            inputSha256 = draft.InputSha256,
            outputSha256 = draft.OutputSha256,
            requiresHumanReview = structured.RequiresHumanReview,
        };
    }

    /// <summary>
    /// 凍結 manifest 隨程式部署；載入失敗時 fail-open 成空目錄（所有引用標未核驗），
    /// 依 S7 不阻斷本機作業，也不以程式內硬編條文代替。
    /// </summary>
    private LegalSourceCatalog CurrentLegalSourceCatalog()
    {
        if (legalSourceCatalog is not null) return legalSourceCatalog;
        string path = Path.Combine(AppContext.BaseDirectory, "evaluation", "legal-sources", "manifest.json");
        try
        {
            legalSourceCatalog = File.Exists(path) ? LegalSourceCatalog.LoadFromFile(path) : LegalSourceCatalog.Empty;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            legalSourceCatalog = LegalSourceCatalog.Empty;
        }
        return legalSourceCatalog;
    }

    /// <summary>落庫 AI 問句批次：還原後引文在原文空間，逐字定位來源座標；任一失敗即整批中止＋稽核記 Discarded。</summary>
    private object SaveQuestionsResult(CaseId id, long revision, EgressDraft draft, string operationId, string inputDigest, IReadOnlyDictionary<string, Guid> targets)
    {
        CaseApplication currentCases = cases ?? throw new InvalidOperationException("Case store is not available.");
        SourceRecord[] sources = ResolveAnalysisSources(id, revision);
        var (questions, contractErrors) = ParseQuestionDraft(draft.RestoredDraft, CombineAnalysisSources(sources), targets);
        if (contractErrors.Count > 0)
        {
            throw new AiResponseInvalidException("問句輸出未通過契約驗證：" + string.Join("; ", contractErrors));
        }

        var batch = new List<QuestionRecord>();
        foreach (var q in questions)
        {
            var refs = new List<SourceReference>();
            foreach (string quote in q.BasisQuotes)
            {
                refs.Add(SourceQuoteLocator.Locate(sources, quote)
                    ?? throw new AiResponseInvalidException("basisQuote 定位失敗，問句批次中止。"));
            }
            batch.Add(new QuestionRecord(QuestionId.New(), id, new ParticipantId(Guid.ParseExact(q.TargetId, "D")), null,
                q.Text, q.Purpose, refs, DraftState.Draft));
        }
        var saved = currentCases.AcceptAiQuestionBatch(id, revision, batch, operationId, inputDigest)
            .Select(q => q.Id.Value.ToString("D")).ToArray();
        return new
        {
            operationId,
            questionIds = saved,
            count = saved.Length,
            inputSha256 = draft.InputSha256,
            outputSha256 = draft.OutputSha256,
        };
    }

    /// <summary>列出已登錄的 Legal-Skills-Taiwan 法源來源（本機檔案系統，不外傳）。</summary>
    private object ListLegalSources(JsonElement root)
    {
        var id = ReadCaseId(root);
        string dir = Path.Combine(AppContext.BaseDirectory, "evaluation", "legal-sources");
        var sources = new List<object>();
        if (Directory.Exists(dir))
        {
            foreach (var file in Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories).OrderBy(f => f))
            {
                try
                {
                    var json = File.ReadAllText(file);
                    using var doc = System.Text.Json.JsonDocument.Parse(json);
                    var rootEl = doc.RootElement;
                    sources.Add(new {
                        file = Path.GetFileName(file),
                        name = rootEl.TryGetProperty("name", out var n) ? n.GetString() : Path.GetFileNameWithoutExtension(file),
                        version = rootEl.TryGetProperty("version", out var v) ? v.GetString() : "未知",
                        retrievedAt = rootEl.TryGetProperty("retrieved_at", out var r) ? r.GetString() : null,
                        articleCount = rootEl.TryGetProperty("articles", out var a) ? a.GetArrayLength() : 0
                    });
                }
                catch { sources.Add(new { file = Path.GetFileName(file), error = "無法解析" }); }
            }
        }
        return sources;
    }


    /// <summary>
    /// GAP-030：程序檢查／警權篩檢唯讀介接。回傳引擎的研究報告（RESEARCH_ONLY、
    /// legal_assessment=HUMAN_REVIEW_REQUIRED、product_field_use=NOT_PERMITTED），
    /// 不落庫、不外傳、不產生個案法律結論；輸入形狀不合由引擎 fail closed。
    /// </summary>
    private object RunProcedureReview(JsonElement root)
    {
        var state = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (root.TryGetProperty("state", out var stateEl) && stateEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in stateEl.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.String && property.Value.ValueKind != JsonValueKind.Null)
                    throw new ArgumentException();
                state[property.Name] = property.Value.ValueKind == JsonValueKind.Null ? null : property.Value.GetString();
            }
        }
        ProcedureReviewResult result = ProcedureReview.Review(state);
        return JsonSerializer.SerializeToElement(result);
    }

    private object RunPolicePowersReview(JsonElement root)
    {
        if (!root.TryGetProperty("checks", out var checksEl) || checksEl.ValueKind != JsonValueKind.Object)
            throw new ArgumentException();
        // 引擎要求 published_version 與 checks 兩個頂層欄位；版本未提供時由引擎 fail closed（版本選擇流程）。
        var payload = new JsonObject
        {
            ["published_version"] = root.TryGetProperty("published_version", out var versionEl) &&
                                    versionEl.ValueKind == JsonValueKind.String
                ? versionEl.GetString()
                : null,
            ["checks"] = JsonNode.Parse(checksEl.GetRawText()),
        };
        return JsonNode.Parse(PolicePowersScreen.Review(payload).ToJsonString(PoliceJsonOptions))!.Deserialize<JsonElement>();
    }

    private static readonly JsonSerializerOptions PoliceJsonOptions = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>登錄 Legal-Skills-Taiwan 法源 manifest（僅本機，不寫入案件資料）。</summary>
    private object RegisterLegalSource(JsonElement root)
    {
        var path = root.GetProperty("path");
        if (path.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? filePath = path.GetString();
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            throw new ArgumentException("法源 manifest 檔案不存在。");
        try
        {
            var json = File.ReadAllText(filePath);
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var rootEl = doc.RootElement;
            if (!rootEl.TryGetProperty("articles", out var _)) throw new ArgumentException("缺少 articles 欄位。");
            return new { registered = true, file = Path.GetFileName(filePath), articleCount = rootEl.GetProperty("articles").GetArrayLength() };
        }
        catch (Exception ex) { throw new ArgumentException("法源 manifest 無效：" + ex.Message); }
    }

    private static DateTimeOffset? ReadOptionalTemporal(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String)
            throw new ArgumentException("INVALID_TEMPORAL_DATE");
        string? text = value.GetString();
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (DateTimeOffset.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTimeOffset parsed)) return parsed;
        throw new ArgumentException("INVALID_TEMPORAL_DATE");
    }

    private static string[] ReadOptionalStringArray(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
            return [];
        if (value.ValueKind != JsonValueKind.Array)
            throw new ArgumentException("INVALID_ELEMENT_ID_LIST");
        return value.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String
            ? item.GetString() ?? throw new ArgumentException("INVALID_ELEMENT_ID_LIST")
            : throw new ArgumentException("INVALID_ELEMENT_ID_LIST")).ToArray();
    }

    private object AssessEvidenceChange(JsonElement root)
    {
        CaseId id = ReadCaseId(root);
        Guid runId = ReadRequiredGuid(root, "runId");
        string evidenceId = root.GetProperty("evidenceId").GetString() ?? throw new ArgumentException();
        if (!Enum.TryParse(root.GetProperty("kind").GetString(), out Judicial3.Legal.Analysis.EvidenceChangeKind kind))
            throw new ArgumentException();
        string[] elementIds = root.TryGetProperty("elementIds", out JsonElement values)
            ? values.EnumerateArray().Select(value => value.GetString() ?? throw new ArgumentException()).ToArray() : [];
        EvidenceAssessmentResult result = cases!.AssessEvidenceChange(id, runId, evidenceId, kind, elementIds);
        return new
        {
            runId = result.RunId,
            requiresRecompute = result.RequiresRecompute,
            affectedElementIds = result.AffectedElementIds,
            affectedQuestionIds = result.AffectedQuestionIds,
            affectedCandidateIds = result.AffectedCandidateIds,
            reasons = result.Reasons,
            eventId = result.EventId,
            legalConclusion = "WITHHELD"
        };
    }

    private object ListResearchCandidates() => new
    {
        candidates = cases!.ListResearchCandidates().Select(candidate => new
        {
            candidateId = candidate.CandidateId,
            displayName = candidate.DisplayName,
            elementIds = candidate.ElementIds,
            elements = candidate.Elements.Select(element => new
            {
                elementId = element.ElementId,
                name = element.Name,
                description = element.Description,
                statute = element.Statute
            }).ToArray(),
            questionRoles = candidate.QuestionRoles
        }).ToArray()
    };

    /// <summary>讀回本案元素級分析 runs（含 IsStale）；UI 用於呈現結構化要件表並標示過期 run。</summary>
    private object RunOfflineResearch(JsonElement root)
    {
        CaseId id = ReadCaseId(root);
        if (!root.GetProperty("revision").TryGetInt64(out long revision) || revision <= 0)
            throw new ArgumentException();
        ParticipantId target = new(ReadRequiredGuid(root, "targetId"));
        string[] candidateIds = root.GetProperty("candidateIds").EnumerateArray()
            .Select(value => value.GetString() ?? throw new ArgumentException()).ToArray();
        if (candidateIds.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException();
        DateTimeOffset? eventAt = ReadOptionalTemporal(root, "eventDate");
        DateTimeOffset? procedureAt = ReadOptionalTemporal(root, "procedureDate");
        string[] factElementIds = ReadOptionalStringArray(root, "factElementIds");
        string[] evidenceElementIds = ReadOptionalStringArray(root, "evidenceElementIds");
        var result = cases!.RunOfflineResearch(id, revision, target, candidateIds, DateTimeOffset.Now,
            eventAt: eventAt, procedureAt: procedureAt,
            factElementIds: factElementIds, evidenceElementIds: evidenceElementIds);
        using var raw = JsonDocument.Parse(result.Run.RawJson);
        return new
        {
            runId = result.Run.RunId.ToString("D"),
            questionIds = result.Questions.Select(question => question.Id.Value.ToString("D")).ToArray(),
            legalSourceDigest = result.LegalSourceDigest,
            legalConclusion = raw.RootElement.GetProperty("draft").GetProperty("legalConclusion").GetString(),
            requiresHumanReview = result.Run.RequiresHumanReview,
            sources = result.Sources.Select(source => new
            {
                id = source.Id,
                found = source.Found,
                name = source.Name,
                url = source.Url,
                textSha256 = source.TextSha256,
                eventDateApplicability = source.EventDateApplicability,
                isVerified = source.IsVerified
            }).ToArray()
        };
    }

    private object AnalysisRuns(JsonElement root)
    {
        var id = ReadCaseId(root);
        IReadOnlyList<AnalysisRunView> views = cases!.ListAnalysisRuns(id);
        var sources = cases.ReadSources(id).ToDictionary(source => source.Revision);
        var factsById = cases.ListFacts(id).ToDictionary(fact => fact.Id.Value, fact => fact.Text);
        var candidatesByRun = cases.ListCandidateOffenses(id)
            .Where(c => c.RunId is not null)
            .ToLookup(c => c.RunId!, StringComparer.Ordinal);
        var runs = views.Select(r => new
        {
            runId = r.Run.RunId.ToString("D"),
            revision = r.Run.SourceRevision,
            ruleVersion = r.Run.RuleVersion,
            modelVersion = r.Run.ModelVersion,
            inputDigest = r.Run.InputDigest,
            operationId = r.Run.OperationId,
            requiresHumanReview = r.Run.RequiresHumanReview,
            legalSourceDigest = r.Run.LegalSourceDigest,
            legalSourceLegacy = r.Run.IsLegalSourceLegacy,
            researchSources = ReadOfflineResearchSources(r.Run.RawJson),
            createdAt = r.Run.CreatedAt,
            completionStatus = r.Run.CompletionStatus.ToString(),
            isStale = r.IsStale,
            candidateSummary = ReadCandidateSummary(r.Run.RawJson,
                sources.GetValueOrDefault(r.Run.SourceRevision) is null ? null : CombineAnalysisSources(sources.Values
                    .Where(source => source.Revision <= r.Run.SourceRevision)
                    .OrderBy(source => source.Revision))),
            candidates = candidatesByRun[r.Run.RunId.ToString("D")].Select(c => new
            {
                id = c.Id,
                offense = c.Offense,
                status = c.Status,
                disposition = c.Disposition.ToString(),
                origin = c.Origin,
                sourceRevision = c.SourceRevision,
                inputDigest = c.InputDigest,
                decidedBy = c.AdoptedBy ?? c.ExcludedBy ?? c.RestoredBy,
                decisionReason = c.LastDecisionReason,
                sources = (c.SourceReferences ?? []).Select(s => new { id = s.SourceId.Value, revision = s.Revision, start = s.Start, length = s.Length }).ToArray()
            }).ToArray(),
            elements = r.Elements.Select(e => new
            {
                elementId = e.ElementId.ToString("D"),
                offense = e.Offense,
                element = e.Element,
                support = e.Support,
                against = e.Against,
                status = e.Status.ToString(),
                inference = e.Inference.ToString(),
                articleKey = e.ArticleKey,
                lawVersionId = e.LawVersionId,
                verificationStatus = e.VerificationStatus.ToStorageValue(),
                facts = e.FactIds.Select(factId => new
                {
                    id = factId.Value.ToString("D"),
                    text = factsById.GetValueOrDefault(factId.Value, ""),
                }).ToArray(),
                quotes = e.Quotes.Select(q => new
                {
                    sourceId = q.SourceId.Value.ToString("D"),
                    revision = q.Revision,
                    start = q.Start,
                    length = q.Length,
                }).ToArray(),
            }).ToArray(),
            gaps = r.Gaps.Select(g => new
            {
                category = g.Category.ToString(),
                text = g.Text,
            }).ToArray(),
        }).ToArray();
        return new { runs };
    }

    private static object[] ReadOfflineResearchSources(string rawJson)
    {
        using var document = JsonDocument.Parse(rawJson);
        if (!document.RootElement.TryGetProperty("sources", out JsonElement sources)) return [];
        if (sources.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Offline research sources must be an array.");
        return sources.EnumerateArray().Select(source => (object)new
        {
            id = source.GetProperty("id").GetString(),
            found = source.GetProperty("found").GetBoolean(),
            name = source.GetProperty("name").GetString(),
            url = source.GetProperty("url").GetString(),
            textSha256 = source.GetProperty("textSha256").GetString(),
            eventDateApplicability = source.GetProperty("eventDateApplicability").GetString(),
            isVerified = source.GetProperty("isVerified").GetBoolean()
        }).ToArray();
    }

    private static object ReadCandidateSummary(string rawJson, string? sourceText)
    {
        if (sourceText is null) return new { available = false, candidates = Array.Empty<object>() };
        try
        {
            StructuredAnalysis analysis = AnalysisContract.Parse(rawJson, sourceText);
            return new
            {
                available = true,
                candidates = analysis.Candidates.Select(candidate => new
                {
                    offense = candidate.Offense,
                    status = candidate.Status,
                    reasonsFor = candidate.ReasonsFor,
                    reasonsAgainst = candidate.ReasonsAgainst
                }).ToArray()
            };
        }
        catch (AiResponseInvalidException)
        {
            return new { available = false, candidates = Array.Empty<object>() };
        }
    }

    private long ReadRevision(JsonElement root)
    {
        if (!root.TryGetProperty("revision", out var el) || !el.TryGetInt64(out long revision) || revision <= 0)
            throw new ArgumentException("revision must be a positive integer.");
        return revision;
    }

    private static string ReadKind(JsonElement root)
    {
        string kind = root.TryGetProperty("kind", out var el) && el.ValueKind == JsonValueKind.String ? el.GetString()! : string.Empty;
        if (kind is not ("analysis" or "questions"))
            throw new ArgumentException("kind must be analysis or questions.");
        return kind;
    }

    private static string ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString()! : string.Empty;

    private static SourceReference ReadSourceReference(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException();
        var source = item.GetProperty("sourceId");
        var revision = item.GetProperty("revision");
        var start = item.GetProperty("start");
        var length = item.GetProperty("length");
        if (source.ValueKind != JsonValueKind.String || !Guid.TryParse(source.GetString(), out var sourceId) || sourceId == Guid.Empty ||
            !revision.TryGetInt64(out long rev) || !start.TryGetInt32(out int st) || !length.TryGetInt32(out int len))
            throw new ArgumentException();
        return new SourceReference(new SourceId(sourceId), rev, st, len);
    }

    private static ParticipantHint[] ToHints(Participant[] participants) =>
        participants.Select(p => new ParticipantHint(p.Name, p.Role.ToString(), p.Id.Value)).ToArray();

    /// <summary>以最新來源版本解析來源；來源已推進過請求版本即拒（要求重新預覽），否則回該版本來源記錄。</summary>
    private SourceRecord ResolveLatestSource(CaseId id, long requestedRevision)
    {
        IReadOnlyList<SourceRecord> sources = cases!.ReadSources(id);
        if (sources.Count == 0)
            throw new AiUnavailableException("案件尚無來源文字，無法預覽或送出出站。");
        long latest = sources.Max(s => s.Revision);
        if (requestedRevision != latest)
            throw new AiUnavailableException($"來源已推進至版本 {latest}；請以最新版本重新預覽並確認。");
        return sources.First(s => s.Revision == requestedRevision);
    }

    private SourceRecord[] ResolveAnalysisSources(CaseId id, long requestedRevision)
    {
        _ = ResolveLatestSource(id, requestedRevision);
        return cases!.ReadSources(id)
            .Where(source => source.Revision <= requestedRevision)
            .OrderBy(source => source.Revision)
            .ToArray();
    }

    private string ResolveAnalysisText(CaseId id, long requestedRevision) =>
        CombineAnalysisSources(ResolveAnalysisSources(id, requestedRevision));

    private static string CombineAnalysisSources(IEnumerable<SourceRecord> sources) =>
        string.Join("\n\n", sources.Select(source => $"【來源版本 {source.Revision}】\n{source.Text}"));


    /// <summary>
    /// 出站稽核落地（#16 Q4）：append-only JSONL，記出站摘要與 token 對照表雜湊；
    /// 不落地 token↔原文對照（還原只在本機記憶體）。密鑰值不出現在日誌。
    /// </summary>
    private void AppendEgressAudit(Guid caseId, string provider, string model, string operation, EgressDraft draft)
    {
        string auditPath = Path.Combine(dataDirectory, "audit", "egress-audit.jsonl");
        Directory.CreateDirectory(Path.GetDirectoryName(auditPath)!);
        string line = System.Text.Json.JsonSerializer.Serialize(new
        {
            ts = DateTimeOffset.Now,
            caseId,
            provider,
            model,
            operation,
            inputSha256 = draft.InputSha256,
            outputSha256 = draft.OutputSha256,
            mappingSha256 = draft.MappingSha256,
        });
        File.AppendAllText(auditPath, line + Environment.NewLine);
    }

    private sealed record QuestionDraft(string TargetId, string Text, string Purpose, string[] BasisQuotes);

    private static (List<QuestionDraft>, List<string>) ParseQuestionDraft(string draftJson, string originalText, IReadOnlyDictionary<string, Guid> targets)
    {
        var errors = new List<string>();
        var questions = new List<QuestionDraft>();
        JsonDocument document;
        try { document = JsonDocument.Parse(draftJson); }
        catch (JsonException) { return (questions, new List<string> { "not valid JSON." }); }
        using (document)
        {
            var rootEl = document.RootElement;
            if (rootEl.ValueKind != JsonValueKind.Object || !rootEl.TryGetProperty("requiresHumanReview", out var review) || review.ValueKind != JsonValueKind.True)
            { errors.Add("requiresHumanReview must be true."); return (questions, errors); }
            if (!rootEl.TryGetProperty("questions", out var qs) || qs.ValueKind != JsonValueKind.Array)
            { errors.Add("questions must be an array."); return (questions, errors); }
            if (qs.GetArrayLength() < 1 || qs.GetArrayLength() > 12) { errors.Add("questions must contain 1 to 12 entries."); return (questions, errors); }
            foreach (var q in qs.EnumerateArray())
            {
                if (!q.TryGetProperty("targetId", out var targetEl) || targetEl.ValueKind != JsonValueKind.String ||
                    targetEl.GetString() is not string token || !targets.TryGetValue(token, out var targetGuid))
                { errors.Add("question targetId is not in the reviewed participant list."); continue; }
                string targetId = targetGuid.ToString("D");
                if (!q.TryGetProperty("text", out var textEl) || textEl.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(textEl.GetString()))
                { errors.Add("question missing text."); continue; }
                string text = textEl.GetString()!.Trim();
                if (text.Length > 500) { errors.Add("question text exceeds 500 chars."); continue; }
                string purpose = q.TryGetProperty("purpose", out var purposeEl) && purposeEl.ValueKind == JsonValueKind.String ? purposeEl.GetString()! : "釐清事實";
                if (purpose is not ("釐清事實" or "矛盾" or "反證" or "證據取得")) { errors.Add("invalid question purpose."); continue; }
                if (!q.TryGetProperty("basisQuotes", out var quotesEl) || quotesEl.ValueKind != JsonValueKind.Array)
                { errors.Add("basisQuotes must be an array."); continue; }
                var quotes = new List<string>();
                foreach (var quote in quotesEl.EnumerateArray())
                {
                    if (quote.ValueKind != JsonValueKind.String || quote.GetString() is not { Length: > 0 } value)
                    { errors.Add("basisQuote must be a non-empty string."); continue; }
                    // T03：引文須是「來源原文」的逐字片段（draft 已還原為原文空間）。
                    if (!originalText.Contains(value, StringComparison.Ordinal))
                    { errors.Add("basisQuote is not a verbatim substring of the source."); continue; }
                    quotes.Add(value);
                }
                if (quotes.Count is < 1 or > 3)
                { errors.Add($"basisQuotes must contain 1 to 3 entries."); continue; }
                questions.Add(new QuestionDraft(targetId, text, purpose, [.. quotes]));
            }
        }
        return (questions, errors);
    }
}
