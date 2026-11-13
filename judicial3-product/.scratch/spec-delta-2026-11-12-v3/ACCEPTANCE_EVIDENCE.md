# 驗收證據摘要（ACCEPTANCE_EVIDENCE）

- 日期：2026-11-12
- Git HEAD：`25063b46ddf0ef7e194a83f4bcf2d360f4950cd7`
- 分支：`round1-agnes-provider`
- 平台：Windows / pwsh / .NET SDK 10.0.403
- 證據目錄：`.audit/v3-probe-20261112/`

> 本輪只執行「既有測試」與「隔離探針」。**未執行**任何增量功能（01～09）的產品實作或正式資料庫遷移。

---

## 1. 已實際執行的測試

### 1.1 既有測試套件

| 項目 | 內容 |
|---|---|
| 指令 | `dotnet test Judicial3.sln -c Debug --nologo` |
| 專案 | 6（Ai／Architecture／Domain／Privacy／Storage／TemplateCheck） |
| 總計 | 190（Ai 21／Architecture 5／Domain 16／Privacy 6／Storage 136／TemplateCheck 6） |
| 通過 | 190 |
| 失敗 | 0 |
| 略過 | 0 |
| 結束碼 | 0 |
| 證據 | `test-run.txt` |

### 1.2 測試清單與基線比對

| 項目 | 內容 |
|---|---|
| 指令 | `dotnet test Judicial3.sln -c Debug --nologo --list-tests` |
| 基線 | `TEST_BASELINE_HEAD.txt`（190 個唯一 ID；SHA-256 `7333CB78…C0502B`） |
| 目前 ID | 190 |
| 唯一方法名 | 116 vs 116 |
| 差異 | 0（以方法名比對；參數化資料列的顯示編碼差異不影響結構） |
| `Skip` | 0（六個專案皆 0） |
| 證據 | `test-list.txt`、`test-baseline-diff.txt`（0 行＝0 diff） |

**限制**：這只證明「既有 190 個測試在 HEAD 通過」。它不證明：

- 測試沒有被改名／合併／放寬；
- 新功能可用；
- Gate L0／G0／G1／B0／M0 已通過。

本輪沒有修改任何測試檔。

---

## 2. 隔離探針（不是產品測試）

### 2.1 設定

| 項目 | 內容 |
|---|---|
| 專案 | `.scratch/v3-probe/Probe.csproj`（未追蹤；不在 solution） |
| 引用 | `Judicial3.Storage`、`Judicial3.Application`、`Microsoft.Data.Sqlite` |
| A 組 DB | 系統暫存資料夾 `j3-v3-probe-<guid>/probe.db`（`SourceStore.CreateNew`） |
| B／C 組 DB | `Data Source=:memory:` |
| 正式 DB | **未碰觸** |
| AI | **未呼叫** |
| 指令 | `dotnet run --project .scratch/v3-probe/Probe.csproj -c Debug -- .audit/v3-probe-20261112/probe-console.txt` |
| 證據 | `probe-console.txt`（SHA-256 `F7E4F9C7…9628956`） |

### 2.2 A 組：問句 STALE 現況

| # | EXPECTED | ACTUAL | 判定 |
|---|---|---|---|
| A1 人工＋已確認＋有回答 | Stale | Confirmed | FAIL（功能缺口） |
| A2 人工＋已確認＋無回答 | Stale | Confirmed | FAIL（功能缺口） |
| A3 人工＋草稿 | Stale | Draft | FAIL（功能缺口） |
| A4 人工＋已拒絕 | Rejected | Rejected | PASS |
| A10 人工＋已確認＋無來源連結 | Confirmed | Confirmed | PASS |
| A5 已確認分析草稿（對照） | Stale | Stale | PASS |
| A6 直接 SQL `Confirmed→Stale` | REJECT | REJECT | PASS |
| A7 直接 SQL `Draft→Stale` | ALLOW | ALLOW | PASS |
| A8 問句有 AI／人工來源欄位 | 有 | 無 | FAIL（無法區分） |

### 2.3 B 組：範本欄位授權

| 類型 | 測項 | 結果 |
|---|---|---|
| naive `approved != 1` | B1 核准／B2 未核准 | ALLOW／REJECT |
| naive 繞過 | B3 不存在／B4 template 不符／B5 NULL／B6 舊版本 | **全部 ALLOW（繞過）** |
| 封閉式 | B7 核准／B8 未核准／B9 不存在 | ALLOW／REJECT／REJECT |
| 封閉式 | B10 template 不符／B11 NULL／B12 舊版本 | REJECT／REJECT／REJECT |
| 封閉式 | B13 撤銷核准／B14 改未核准／B15 改不存在 | REJECT／REJECT／REJECT |

### 2.4 C 組：法源 Verified

| # | 操作 | EXPECTED | ACTUAL | 判定 |
|---|---|---|---|---|
| C1 | 只有 CHECK，`UnverifiedTranscript→Verified` | REJECT | ALLOW | **證明 CHECK 不足** |
| C3 | 無驗證紀錄→Verified | REJECT | REJECT | PASS |
| C4 | 直接 INSERT Verified | REJECT | REJECT | PASS |
| C5 | 驗證紀錄 SHA 不符 | REJECT | REJECT | PASS |
| C6 | 相符驗證紀錄→Verified | ALLOW | ALLOW | PASS |
| C7 | Verified 後換 SHA | REJECT | REJECT | PASS |
| C8 | 已 Verified 重複更新 | ALLOW | ALLOW | 符合 |
| C9 | 標記 Superseded | ALLOW | ALLOW | 符合 |

### 2.5 探針總結

- 5/9 PASS；4 個 KNOWN-GAP（A1、A2、A3、A8）。
- A3 的 EXPECTED 於本輪修正為 `Stale`（原探針誤植為 `Draft`，與票 07 的 F3-1 不一致），因此由 PASS 改列 KNOWN-GAP。
- 探針程式以 0 結束；PASS／FAIL 是證據分類，不是執行失敗。

---

## 3. 證據檔案與 SHA-256

| 檔案 | 大小 | SHA-256 |
|---|---|---|
| `probe-console.txt` | 4697 | `F7E4F9C78F8E002F9FFF5AD80C29B62B94AA468D3F431F451B1346C396628956` |
| `test-run.txt` | 8284 | `ABE2E493160EE313DECD1B3C47DE1EC3BD73ED37F1691571D4A98E152036DEEA` |
| `test-list.txt` | 27449 | `C2B6EBAEB37F73C49CCD4A35A9E4EC4A01A2415B311FDF37E320BA4B76A09947` |
| `test-baseline-diff.txt` | 0 | `E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855`（空檔＝0 diff） |
| `TEST_BASELINE_HEAD.txt` | 19870 | `7333CB787E7697A88CCAC7749CBEF3346D2B5DB230C8115C6E6083D6EAC0502B` |

---

## 4. 尚未執行／無法執行

| 項目 | 狀態 | 原因 | 需要什麼 |
|---|---|---|---|
| 票 07 Phase 4 E2E | 未執行 | 本輪只做規格修正 | 執行 `--phase4-e2e` 並附證據 |
| 票 07 M0 E2E | 未執行 | 無獨立 `--m0-e2e` 旗標 | 以 Phase 3＋Phase 4＋備份還原組合驗證 |
| 票 08 DOCX 預覽 | 未執行 | 需 Word／LibreOffice 與實際範本 | 公司環境、具名結論 |
| 票 01 遷移 | 未執行 | P-01／P-02 未核定 | 複本 DB、備份、還原 |
| 票 02～06 功能 | 未執行 | 01 未完成 | 依 DAG |
| 票 09 CaseStage | 未執行 | P-03／P-04 未核定 | 業務決策 |
| 真實 Gemini／G0 | 未執行 | 無 Key | 授權環境與 Key |
| G1 真實文字評估 | 未執行 | 未開始 | 人類評估流程 |
| B0 人類評分 | 未執行 | 未開始 | 審查者 |
| 公司實機 L0 | 未執行 | 需公司端 | 手動檢查與時間戳 |
| 113 函原件 | 未取得 | 外部依賴 | 官方文件 |

---

## 5. 判定

| 問題 | 回答 |
|---|---|
| 既有測試有沒有退化？ | 在本輪 HEAD 上，190／190 通過、0 skip、ID 結構 0 diff；但這不等於未來變更後不退步。 |
| 新功能有沒有完成？ | 沒有。本輪只修規格與票券，未實作。 |
| P0 契約有沒有證據？ | 法源與欄位授權有隔離 SQLite 證據；AI 輸入 digest 與依賴邊尚無產品實作證據。 |
| 能不能宣稱 Gate PASS？ | 不能。L0／G1／B0／M0 仍缺證據；G0 只有骨架測試覆蓋。 |
| 能不能開始 01？ | 需先核定 P-01／P-02；核定後可在複本開始。 |
