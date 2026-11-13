using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.Data.Sqlite;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Judicial3.L0;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\Judicial3.L0", out bool created);
        if (!created) { MessageBox.Show("L0 已經執行。", "Judicial3 L0"); return; }
        ApplicationConfiguration.Initialize();
        Application.Run(new L0Form());
    }
}

internal sealed class L0Form : Form
{
    private readonly string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Judicial3-L0");
    private readonly WebView2 web = new() { Dock = DockStyle.Fill };
    private readonly TextBox key = new() { UseSystemPasswordChar = true, Width = 300, PlaceholderText = "Gemini API Key（僅記憶體，不儲存）" };
    private readonly TextBox model = new() { Width = 180, Text = "gemini-2.5-flash" };
    private readonly Label result = new() { AutoSize = true, Text = "Gemini：尚未測試" };
    private const string Origin = "https://judicial3-l0.local/";

    public L0Form()
    {
        Text = "Judicial3 L0 — 僅限虛構資料";
        Width = 1000; Height = 700;
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 70, AutoSize = false };
        var test = new Button { Text = "測試 Gemini", AutoSize = true };
        test.Click += async (_, _) => await TestGemini();
        bar.Controls.AddRange([new Label { Text = "模型：", AutoSize = true }, model, key, test, result]);
        Controls.Add(web); Controls.Add(bar);
        Load += async (_, _) => await Initialize();
    }

    private async Task Initialize()
    {
        try
        {
            Directory.CreateDirectory(data);
            await web.EnsureCoreWebView2Async();
            web.CoreWebView2.Settings.AreDevToolsEnabled = false;
            web.CoreWebView2.SetVirtualHostNameToFolderMapping("judicial3-l0.local", Path.Combine(AppContext.BaseDirectory, "ui"), CoreWebView2HostResourceAccessKind.DenyCors);
            web.CoreWebView2.NavigationStarting += (_, e) => { if (e.Uri != Origin + "index.html") e.Cancel = true; };
            web.CoreWebView2.NewWindowRequested += (_, e) => e.Handled = true;
            web.CoreWebView2.WebMessageReceived += OnMessage;
            web.Source = new Uri(Origin + "index.html");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "L0 初始化失敗"); Close(); }
    }

    private void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (e.Source != Origin + "index.html") return;
        try
        {
            string command = e.TryGetWebMessageAsString();
            string message = command switch
            {
                "save" => SaveCase(),
                "read" => ReadCase(),
                "word" => TestWord(),
                "dpapi" => TestDpapi(),
                _ => "拒絕未知命令"
            };
            web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message));
        }
        catch (Exception ex) { web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize("失敗：" + ex.Message)); }
    }

    private SqliteConnection OpenDb()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(data, "synthetic.sqlite3") }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE IF NOT EXISTS synthetic_case (id INTEGER PRIMARY KEY, description TEXT NOT NULL)";
        command.ExecuteNonQuery();
        return connection;
    }

    private string SaveCase()
    {
        using var connection = OpenDb();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO synthetic_case(id, description) VALUES (1, '虛構測試案件，沒有真實個人資料')";
        command.ExecuteNonQuery();
        return "已寫入虛構案件。";
    }

    private string ReadCase()
    {
        using var connection = OpenDb();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT description FROM synthetic_case WHERE id = 1";
        return command.ExecuteScalar() is string value ? "已讀取：" + value : "尚無案件，請先建立。";
    }

    private string TestWord()
    {
        string path = Path.Combine(data, $"synthetic-test-{Guid.NewGuid():N}.docx");
        using (var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new Document(new Body(new Paragraph(new Run(new Text("虛構案件 L0 測試文件")))));
            main.Document.Save();
        }
        using var opened = WordprocessingDocument.Open(path, false);
        if (new OpenXmlValidator().Validate(opened).Any() || opened.MainDocumentPart?.Document.InnerText != "虛構案件 L0 測試文件")
            throw new InvalidDataException("Word 結構或內容驗證失敗。");
        return "已建立、驗證並讀取測試 Word：" + path + "。公司 Word 開啟與存檔仍須人工測試。";
    }

    private string TestDpapi()
    {
        byte[] original = Encoding.UTF8.GetBytes("judicial3-l0-synthetic-setting");
        byte[] encrypted = ProtectedData.Protect(original, null, DataProtectionScope.CurrentUser);
        string settingPath = Path.Combine(data, $"synthetic-setting-{Guid.NewGuid():N}.bin");
        using (var stream = new FileStream(settingPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            stream.Write(encrypted);
        byte[] decrypted = ProtectedData.Unprotect(File.ReadAllBytes(settingPath), null, DataProtectionScope.CurrentUser);
        if (!original.SequenceEqual(decrypted)) throw new CryptographicException("DPAPI 還原不一致。");
        return "目前 Windows 使用者 DPAPI 往返成功；換機與換帳號未測試。";
    }

    private async Task TestGemini()
    {
        if (string.IsNullOrWhiteSpace(key.Text) || !System.Text.RegularExpressions.Regex.IsMatch(model.Text, "^[A-Za-z0-9._-]+$")) { result.Text = "請輸入 Key 和有效模型名稱。"; return; }
        result.Text = "測試中…";
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            using var request = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{model.Text}:generateContent");
            request.Headers.Add("x-goog-api-key", key.Text);
            request.Content = new StringContent("{\"contents\":[{\"parts\":[{\"text\":\"Reply with the word TEST. This is synthetic data.\"}]}]}", Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request);
            result.Text = response.IsSuccessStatusCode ? "Gemini：HTTPS 回應成功；內容未評估" : $"Gemini：HTTP {(int)response.StatusCode}";
        }
        catch (HttpRequestException) { result.Text = "Gemini：連線失敗"; }
        catch (TaskCanceledException) { result.Text = "Gemini：逾時或取消"; }
    }
}
