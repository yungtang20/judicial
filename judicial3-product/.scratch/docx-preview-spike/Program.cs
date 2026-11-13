using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace J3DocxSpike;

/// <summary>
/// 票 08 DOCX 預覽可行性 spike（可丟棄產物）：
/// 以 Open XML SDK 產生七類測試 DOCX，抽出 L1 結構，供外部 LibreOffice 轉 PDF 後做 L2 量測。
/// 不呼叫 Word Automation，不改產品程式。
/// </summary>
internal static class Program
{
    private const string TemplateSource =
        @"D:\工作用\judicial\judicial3-product\templates\reception-brief-v1.docx";

    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string outDir = args.Length > 0
            ? Path.GetFullPath(args[0])
            : Path.Combine(AppContext.BaseDirectory, "out");
        string docDir = Path.Combine(outDir, "docs");
        Directory.CreateDirectory(docDir);

        // ---- 1. 虛構短文 ----
        string p1 = Path.Combine(docDir, "01-short.docx");
        Create(p1, (body, _) =>
        {
            body.AppendChild(Para("虛構短文稿", "標楷體", 32, bold: true, align: W.JustificationValues.Center));
            body.AppendChild(Sdt("case-id", "CASE-SPK-0001"));
            body.AppendChild(Para("第一段固定文字：本文件僅供 DOCX 預覽可行性 spike 使用。", "新細明體", 24));
            body.AppendChild(Para("第二段固定文字：可填欄位為 CASE-SPK-0001。", "新細明體", 24));
            body.AppendChild(Sect());
        });

        // ---- 2. 固定寬度表格 ----
        string p2 = Path.Combine(docDir, "02-table-fixed.docx");
        Create(p2, (body, _) =>
        {
            body.AppendChild(Para("固定寬度表格測試", "標楷體", 30, bold: true));
            body.AppendChild(Table(
                new[] { 2400, 3000, 3600 },
                new[]
                {
                    new[] { "欄位A", "欄位B", "欄位C" },
                    new[] { "受理案由", "發生時間", "承辦人員" },
                }));
            body.AppendChild(Sect());
        });

        // ---- 3. 長文跨頁 ----
        string p3 = Path.Combine(docDir, "03-long.docx");
        Create(p3, (body, _) =>
        {
            body.AppendChild(Para("長文跨頁測試", "標楷體", 30, bold: true));
            for (int i = 1; i <= 90; i++)
            {
                body.AppendChild(Para(
                    $"第{i:D2}段：本段為跨頁測試用虛構文字，內容不涉任何真實案件。" +
                    "為確認分頁行為，重複填入足以佔滿版面的中文字句，並維持固定行距與字型。" +
                    "若渲染器分頁方式不同，頁數或斷行位置應可被量測出來。",
                    "新細明體", 24, line: 360));
            }

            body.AppendChild(Sect());
        });

        // ---- 4. 頁首／頁尾 ----
        string p4 = Path.Combine(docDir, "04-header-footer.docx");
        Create(p4, (body, main) =>
        {
            var hp = main.AddNewPart<HeaderPart>();
            hp.Header = new W.Header(new W.Paragraph(
                new W.Run(new W.Text("虛構測試頁首｜DOCX 預覽 spike"))));

            var fp = main.AddNewPart<FooterPart>();
            var pageField = new W.SimpleField(new W.Run(new W.Text("1"))) { Instruction = "PAGE" };
            fp.Footer = new W.Footer(new W.Paragraph(
                new W.Run(new W.Text("第 ")), pageField, new W.Run(new W.Text(" 頁"))));

            body.AppendChild(Para("頁首頁尾測試", "標楷體", 30, bold: true));
            body.AppendChild(Para("本頁應顯示固定頁首與頁尾頁碼。", "新細明體", 24));
            body.AppendChild(Para("第二段固定文字，用於確認頁首頁尾不佔用本文。", "新細明體", 24));
            body.AppendChild(new W.SectionProperties(
                new W.HeaderReference { Type = W.HeaderFooterValues.Default, Id = main.GetIdOfPart(hp) },
                new W.FooterReference { Type = W.HeaderFooterValues.Default, Id = main.GetIdOfPart(fp) },
                new W.PageSize { Width = 11906, Height = 16838 },
                new W.PageMargin { Top = 1440, Right = 1440, Bottom = 1440, Left = 1440, Header = 720, Footer = 720 }));
        });

        // ---- 5. 指定字型與行距 ----
        string p5 = Path.Combine(docDir, "05-font-spacing.docx");
        Create(p5, (body, _) =>
        {
            body.AppendChild(Para("字型與行距測試", "標楷體", 36, bold: true, align: W.JustificationValues.Center));
            body.AppendChild(Para("本文使用新細明體十二點，行距固定為十八點。", "新細明體", 24, line: 360));
            body.AppendChild(LineSpacingBlock());
            body.AppendChild(Para("結尾使用微軟正黑體十一點。", "微軟正黑體", 22, line: 240));
            body.AppendChild(Sect());
        });

        // ---- 6. gridCol 固定表格寬度 ----
        string p6 = Path.Combine(docDir, "06-gridcol.docx");
        Create(p6, (body, _) =>
        {
            body.AppendChild(Para("gridCol 固定寬度測試", "標楷體", 30, bold: true));
            body.AppendChild(Table(
                new[] { 1200, 4800, 2400 },
                new[]
                {
                    new[] { "序", "欄位內容", "備註" },
                    new[] { "1", "左欄窄、中欄寬、右欄中等", "對照 gridCol" },
                }));
            body.AppendChild(Sect());
        });

        // ---- 7. 已存在之空白正式範本（複本；核准狀態未驗證）----
        string p7 = Path.Combine(docDir, "07-template-copy.docx");
        File.Copy(TemplateSource, p7, overwrite: true);

        // ---- L1 抽取 ----
        var l1 = new List<object>();
        l1.Add(ExtractL1("01-short.docx", p1, maxParas: -1, note: "generated"));
        l1.Add(ExtractL1("02-table-fixed.docx", p2, maxParas: -1, note: "generated"));
        l1.Add(ExtractL1("03-long.docx", p3, maxParas: 12, note: "generated; paragraphs truncated in JSON"));
        l1.Add(ExtractL1("04-header-footer.docx", p4, maxParas: -1, note: "generated"));
        l1.Add(ExtractL1("05-font-spacing.docx", p5, maxParas: -1, note: "generated"));
        l1.Add(ExtractL1("06-gridcol.docx", p6, maxParas: -1, note: "generated"));
        l1.Add(ExtractL1("07-template-copy.docx", p7, maxParas: 25,
            note: "copied from templates/reception-brief-v1.docx; approval not verified"));

        var checks = new List<object>();
        void Check(bool pass, string doc, string id, string desc, string expected, string actual) =>
            checks.Add(new { document = doc, id, description = desc, expected, actual, pass });

        var d1 = (Dictionary<string, object>)l1[0];
        Check(Str(d1, "paragraphs", 0, "text") == "虛構短文稿", "01-short.docx", "fixed-title",
            "首段固定標題", "虛構短文稿", Str(d1, "paragraphs", 0, "text"));
        Check(Str(d1, "sdtFields", 0, "text") == "CASE-SPK-0001", "01-short.docx", "sdt-field",
            "可填欄位存在", "CASE-SPK-0001", Str(d1, "sdtFields", 0, "text"));
        Check(Int(d1, "section", "pageWidthTwips") == 11906 && Int(d1, "section", "pageHeightTwips") == 16838,
            "01-short.docx", "page-size", "A4 直式", "11906x16838",
            $"{Int(d1, "section", "pageWidthTwips")}x{Int(d1, "section", "pageHeightTwips")}");

        var d2 = (Dictionary<string, object>)l1[1];
        Check(GridOf(d2) == "2400,3000,3600", "02-table-fixed.docx", "grid-cols",
            "固定表格欄寬", "2400,3000,3600", GridOf(d2));

        var d3 = (Dictionary<string, object>)l1[2];
        Check(Int(d3, "paragraphCount") >= 60, "03-long.docx", "long-doc",
            "長文至少 60 段", ">=60", Int(d3, "paragraphCount").ToString());

        var d4 = (Dictionary<string, object>)l1[3];
        Check(Str(d4, "headers", 0, "text").Contains("虛構測試頁首"), "04-header-footer.docx", "header",
            "頁首固定文字", "contains 虛構測試頁首", Str(d4, "headers", 0, "text"));
        Check(Bool(d4, "footerHasPageField"), "04-header-footer.docx", "footer-page-field",
            "頁尾 PAGE 欄位", "true", Bool(d4, "footerHasPageField").ToString());

        var d5 = (Dictionary<string, object>)l1[4];
        string fonts5 = string.Join(",", (List<string>)d5["fonts"]);
        Check(fonts5.Contains("標楷體") && fonts5.Contains("新細明體") && fonts5.Contains("微軟正黑體"),
            "05-font-spacing.docx", "fonts", "三種指定字型", "標楷體,新細明體,微軟正黑體", fonts5);
        string lines5 = string.Join(",", (List<string>)d5["lineSpacings"]);
        Check(lines5.Contains("360") && lines5.Contains("240"), "05-font-spacing.docx", "line-spacing",
            "行距宣告", "360,240", lines5);

        var d6 = (Dictionary<string, object>)l1[5];
        Check(GridOf(d6) == "1200,4800,2400", "06-gridcol.docx", "grid-cols",
            "gridCol 固定寬度", "1200,4800,2400", GridOf(d6));

        var d7 = (Dictionary<string, object>)l1[6];
        bool sameHash = Sha256(p7) == Sha256(TemplateSource);
        Check(sameHash, "07-template-copy.docx", "copy-identical",
            "複本與來源範本一致", "true", sameHash.ToString());
        Check(true, "07-template-copy.docx", "approval",
            "正式範本核准狀態", "APPROVAL_NOT_VERIFIED", "APPROVAL_NOT_VERIFIED");

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        File.WriteAllText(Path.Combine(outDir, "l1.json"),
            JsonSerializer.Serialize(new
            {
                templateSource = TemplateSource,
                templateApproval = "APPROVAL_NOT_VERIFIED",
                documents = l1,
            }, options), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(outDir, "l1-checks.json"),
            JsonSerializer.Serialize(new
            {
                generatedAtUtc = DateTimeOffset.UtcNow,
                checks,
                passed = checks.Count(c => (bool)c.GetType().GetProperty("pass")!.GetValue(c)!),
                total = checks.Count,
            }, options), new UTF8Encoding(false));

        int passed = checks.Count(c => (bool)c.GetType().GetProperty("pass")!.GetValue(c)!);
        Console.WriteLine($"L1 checks: {passed}/{checks.Count} PASS");
        foreach (var c in checks)
        {
            bool ok = (bool)c.GetType().GetProperty("pass")!.GetValue(c)!;
            Console.WriteLine($"  [{(ok ? "PASS" : "FAIL")}] {c.GetType().GetProperty("document")!.GetValue(c)} " +
                $"{c.GetType().GetProperty("id")!.GetValue(c)} expected={c.GetType().GetProperty("expected")!.GetValue(c)} " +
                $"actual={c.GetType().GetProperty("actual")!.GetValue(c)}");
        }
        return passed == checks.Count ? 0 : 1;
    }

    // ---------------- DOCX builders ----------------

    private static void Create(string path, Action<W.Body, MainDocumentPart> build)
    {
        using var doc = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = doc.AddMainDocumentPart();
        main.Document = new W.Document(new W.Body());
        build(main.Document.Body!, main);
    }

    private static W.RunProperties Rp(string font, int halfPoints, bool bold)
    {
        var rp = new W.RunProperties(
            new W.RunFonts { Ascii = font, HighAnsi = font, EastAsia = font, ComplexScript = font },
            new W.FontSize { Val = halfPoints.ToString() },
            new W.FontSizeComplexScript { Val = halfPoints.ToString() });
        if (bold) rp.AppendChild(new W.Bold());
        return rp;
    }

    private static W.Paragraph Para(string text, string font, int halfPoints, bool bold = false,
        W.JustificationValues? align = null, int line = 240, int before = 0, int after = 0)
    {
        var pp = new W.ParagraphProperties(
            new W.SpacingBetweenLines
            {
                Line = line.ToString(),
                LineRule = W.LineSpacingRuleValues.Auto,
                Before = before.ToString(),
                After = after.ToString(),
            });
        if (align is not null) pp.AppendChild(new W.Justification { Val = align.Value });
        return new W.Paragraph(pp, new W.Run(Rp(font, halfPoints, bold), new W.Text(text)));
    }

    private static W.SdtBlock Sdt(string tag, string text) =>
        new(
            new W.SdtProperties(new W.Tag { Val = tag }, new W.SdtId { Val = 1 }),
            new W.SdtContentBlock(new W.Paragraph(new W.Run(new W.Text(text)))));

    private static W.Paragraph LineSpacingBlock()
    {
        var pp = new W.ParagraphProperties(
            new W.SpacingBetweenLines { Line = "360", LineRule = W.LineSpacingRuleValues.Auto });
        return new W.Paragraph(
            pp,
            new W.Run(Rp("新細明體", 24, false), new W.Text("行距測試行一")),
            new W.Run(new W.Break()),
            new W.Run(Rp("新細明體", 24, false), new W.Text("行距測試行二")),
            new W.Run(new W.Break()),
            new W.Run(Rp("新細明體", 24, false), new W.Text("行距測試行三")),
            new W.Run(new W.Break()),
            new W.Run(Rp("新細明體", 24, false), new W.Text("行距測試行四")));
    }

    private static W.Table Table(int[] widths, string[][] rows)
    {
        var borders = new W.TableBorders(
            new W.TopBorder { Val = W.BorderValues.Single, Size = 4, Color = "000000" },
            new W.LeftBorder { Val = W.BorderValues.Single, Size = 4, Color = "000000" },
            new W.BottomBorder { Val = W.BorderValues.Single, Size = 4, Color = "000000" },
            new W.RightBorder { Val = W.BorderValues.Single, Size = 4, Color = "000000" },
            new W.InsideHorizontalBorder { Val = W.BorderValues.Single, Size = 4, Color = "000000" },
            new W.InsideVerticalBorder { Val = W.BorderValues.Single, Size = 4, Color = "000000" });

        var table = new W.Table(
            new W.TableProperties(
                new W.TableLayout { Type = W.TableLayoutValues.Fixed },
                new W.TableWidth { Width = "0", Type = W.TableWidthUnitValues.Auto },
                borders),
            new W.TableGrid(widths.Select(w => new W.GridColumn { Width = w.ToString() })));

        foreach (var row in rows)
        {
            var tr = new W.TableRow();
            for (int i = 0; i < row.Length; i++)
            {
                tr.AppendChild(new W.TableCell(
                    new W.TableCellProperties(
                        new W.TableCellWidth { Width = widths[i].ToString(), Type = W.TableWidthUnitValues.Dxa }),
                    new W.Paragraph(new W.Run(new W.Text(row[i])))));
            }
            table.AppendChild(tr);
        }
        return table;
    }

    private static W.SectionProperties Sect() =>
        new(
            new W.PageSize { Width = 11906, Height = 16838 },
            new W.PageMargin { Top = 1440, Right = 1440, Bottom = 1440, Left = 1440, Header = 720, Footer = 720 });

    // ---------------- L1 extraction ----------------

    private static Dictionary<string, object> ExtractL1(string name, string path, int maxParas, string note)
    {
        using var doc = WordprocessingDocument.Open(path, false);
        var main = doc.MainDocumentPart!;
        var body = main.Document.Body!;

        var paras = new List<object>();
        var tables = new List<object>();
        var sdts = new List<object>();
        int paraCount = 0, tableCount = 0;

        foreach (var el in body.Elements())
        {
            switch (el)
            {
                case W.Paragraph p:
                    paraCount++;
                    if (maxParas < 0 || paras.Count < maxParas) paras.Add(DescribeParagraph(p));
                    break;
                case W.Table t:
                    tableCount++;
                    if (maxParas < 0 || tables.Count < 10) tables.Add(DescribeTable(t));
                    break;
                case W.SdtBlock s:
                    sdts.Add(new Dictionary<string, object>
                    {
                        ["tag"] = s.Descendants<W.Tag>().FirstOrDefault()?.Val?.Value ?? string.Empty,
                        ["text"] = TextOf(s),
                    });
                    break;
            }
        }

        var sect = body.Descendants<W.SectionProperties>().LastOrDefault();
        var size = sect?.GetFirstChild<W.PageSize>();
        var margin = sect?.GetFirstChild<W.PageMargin>();

        var headers = main.HeaderParts.Select(h => (object)new Dictionary<string, object>
        {
            ["text"] = Truncate(h.Header?.InnerText ?? string.Empty, 500),
            ["paragraphCount"] = h.Header?.Elements<W.Paragraph>().Count() ?? 0,
        }).ToList();

        var footers = main.FooterParts.Select(f => (object)new Dictionary<string, object>
        {
            ["text"] = Truncate(f.Footer?.InnerText ?? string.Empty, 500),
            ["paragraphCount"] = f.Footer?.Elements<W.Paragraph>().Count() ?? 0,
        }).ToList();

        bool pageField = main.FooterParts.Any(f => f.Footer is not null &&
            (f.Footer.Descendants<W.SimpleField>().Any(sf => (sf.Instruction?.Value ?? "").Contains("PAGE")) ||
             f.Footer.Descendants<W.FieldCode>().Any(fc => (fc.Text ?? "").Contains("PAGE"))));

        var fonts = body.Descendants<W.Run>()
            .Select(r => r.RunProperties?.RunFonts?.EastAsia?.Value
                ?? r.RunProperties?.RunFonts?.Ascii?.Value)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => f!)
            .Distinct()
            .OrderBy(f => f)
            .ToList();

        var lineSpacings = body.Descendants<W.SpacingBetweenLines>()
            .Select(s => s.Line?.Value)
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l!)
            .Distinct()
            .OrderBy(l => l)
            .ToList();

        return new Dictionary<string, object>
        {
            ["document"] = name,
            ["note"] = note,
            ["templateApproval"] = name.StartsWith("07") ? "APPROVAL_NOT_VERIFIED" : "N/A",
            ["paragraphCount"] = paraCount,
            ["tableCount"] = tableCount,
            ["paragraphsTruncated"] = maxParas >= 0 && paraCount > maxParas,
            ["paragraphs"] = paras,
            ["tables"] = tables,
            ["sdtFields"] = sdts,
            ["headers"] = headers,
            ["footers"] = footers,
            ["footerHasPageField"] = pageField,
            ["fonts"] = fonts,
            ["lineSpacings"] = lineSpacings,
            ["section"] = new Dictionary<string, object>
            {
                ["pageWidthTwips"] = size?.Width?.Value ?? 0,
                ["pageHeightTwips"] = size?.Height?.Value ?? 0,
                ["marginTop"] = margin?.Top?.Value ?? 0,
                ["marginRight"] = margin?.Right?.Value ?? 0,
                ["marginBottom"] = margin?.Bottom?.Value ?? 0,
                ["marginLeft"] = margin?.Left?.Value ?? 0,
            },
        };
    }

    private static object DescribeParagraph(W.Paragraph p)
    {
        var run = p.Descendants<W.Run>().FirstOrDefault(r => r.RunProperties is not null);
        var props = run?.RunProperties;
        var spacing = p.ParagraphProperties?.SpacingBetweenLines;
        return new Dictionary<string, object>
        {
            ["text"] = TextOf(p),
            ["eastAsiaFont"] = props?.RunFonts?.EastAsia?.Value ?? props?.RunFonts?.Ascii?.Value ?? string.Empty,
            ["sizeHalfPoints"] = props?.FontSize?.Val?.Value ?? "0",
            ["bold"] = props?.Bold is not null,
            ["lineTwips"] = spacing?.Line?.Value ?? string.Empty,
            ["beforeTwips"] = spacing?.Before?.Value ?? string.Empty,
            ["afterTwips"] = spacing?.After?.Value ?? string.Empty,
            ["alignment"] = p.ParagraphProperties?.Justification?.Val?.ToString() ?? string.Empty,
        };
    }

    private static object DescribeTable(W.Table t)
    {
        var grid = t.Elements<W.TableGrid>().FirstOrDefault()
            ?.Elements<W.GridColumn>().Select(c => c.Width?.Value ?? string.Empty).ToList()
            ?? new List<string>();
        var rows = t.Elements<W.TableRow>().Select(r => (object)new Dictionary<string, object>
        {
            ["cells"] = r.Elements<W.TableCell>().Select(c => TextOf(c)).ToList(),
        }).ToList();
        return new Dictionary<string, object>
        {
            ["gridColumnsTwips"] = grid,
            ["layout"] = t.TableProperties?.TableLayout?.Type?.ToString() ?? string.Empty,
            ["rowCount"] = rows.Count,
            ["rows"] = rows,
        };
    }

    private static string TextOf(OpenXmlElement e) =>
        string.Concat(e.Descendants<W.Text>().Select(t => t.Text)).Trim();

    private static string Truncate(string s, int max) =>
        s.Length <= max ? s : s[..max] + "…(truncated)";

    private static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    // ---------------- JSON helpers ----------------

    private static string Str(object root, string list, int index, string field)
    {
        var dict = (Dictionary<string, object>)root;
        var items = (List<object>)dict[list];
        if (items.Count <= index) return string.Empty;
        var item = (Dictionary<string, object>)items[index];
        return item.TryGetValue(field, out var v) ? v?.ToString() ?? string.Empty : string.Empty;
    }

    private static int Int(object root, string field)
    {
        var dict = (Dictionary<string, object>)root;
        return dict.TryGetValue(field, out var v) && v is IConvertible c ? c.ToInt32(null) : 0;
    }

    private static int Int(object root, string obj, string field)
    {
        var dict = (Dictionary<string, object>)root;
        if (!dict.TryGetValue(obj, out var o) || o is not Dictionary<string, object> child) return 0;
        return child.TryGetValue(field, out var v) && v is IConvertible c ? c.ToInt32(null) : 0;
    }

    private static bool Bool(object root, string field)
    {
        var dict = (Dictionary<string, object>)root;
        return dict.TryGetValue(field, out var v) && v is bool b && b;
    }

    private static string GridOf(object root)
    {
        var dict = (Dictionary<string, object>)root;
        var tables = (List<object>)dict["tables"];
        if (tables.Count == 0) return string.Empty;
        var table = (Dictionary<string, object>)tables[0];
        var grid = (List<string>)table["gridColumnsTwips"];
        return string.Join(",", grid);
    }
}
