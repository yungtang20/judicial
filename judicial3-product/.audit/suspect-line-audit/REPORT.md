# 票 06 盤點報告：破獲主線 UI 接線

**日期**：2026-11-11
**起點 HEAD**：`14e0658`（乾淨）；工作期間 peer 提交 `8df3326` 一併帶入本目錄產物，`app.js` 變更內容不變（見〈落地驗證〉）。
**方法**：真實 WebView2 + CDP（`WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--force-renderer-accessibility --remote-debugging-port=<port>`，沿 `tools/Judicial3.UiHarness/Phase3E2E.cs` 模式），驅動真實 UI 逐步實測後再落地恢復；不以「integration 宣稱」為據。
**不變更**：未新增後端邏輯、未動 TrustBoundary／外傳政策、未動 TrustBoundary 契約。

## 1. 可重跑方式

```
python .audit/suspect-line-audit/probe_suspect_line.py [輸出檔]
```

- 入口腳本：`.audit/suspect-line-audit/probe_suspect_line.py`（自帶極簡 CDP client）。
- 產物：`probe-result.json`（恢復後，findings 空）、`probe-result-prefix.json`（恢復前，重現缺陷）。
- 每次執行使用新的臨時資料目錄，不污染開發資料庫。

## 2. 逐步盤點（恢復前 → 恢復後）

| # | 主線步驟 | UI 入口 | handler | 恢復前 | 恢復後 | 證據 |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 新增案件 | `#btn-workspace-create` → `#modal-input-case-name` → `#btn-submit-create-case` | `case.create` | WIRED | WIRED | 標題列出現 `名稱（caseId）` |
| 2 | 案情來源 | `#source-text` → `#btn-append-source` | `source.append` | WIRED | WIRED | `#sources-list` 出現案情 |
| 3 | 新增涉嫌人 | `#participant-role-select`（option `Suspect`＝涉嫌人）＋ `#participant-name-input` → `#btn-add-participant` | `participant.add` | WIRED | WIRED | 角色選項 `["Victim","Suspect","Witness"]`；清單出現 `角色=Suspect` |
| 4 | 涉嫌人問句 | `#qa-target-select`（選項值＝參與者 id）＋ `#qa-text-input` ＋ `#qa-purpose-input` → `#btn-add-question` | `question.add`（`targetId`＝參與者 id） | WIRED | WIRED | 選項 `陳○明（Suspect）`；問句進 `#qa-container`（狀態＝草稿） |
| 5 | 回答 | `.btn-qa-confirm` → 確認後才出現 `.qa-answer-input` / `.btn-qa-answer` | `question.review`、`answer.add` | WIRED | WIRED | 草稿態回答框 disabled（票 05 gate 生效）；確認後回答寫入 |
| 6 | 破獲條陳 | `#brief-slot-select`（option `Solved`＝破獲條陳）→ 預覽 → `#btn-save-brief` | `brief.add` ＋ `brief.review` | WIRED | WIRED | 標題轉 `📋 破獲條陳預覽`；無被害人時用「無被害人版」模板（查獲案由）；toast `條陳已建立新版本並確認` |
| 7 | 更名 | `#btn-edit-basic-info` → `#edit-input-name` → `#btn-save-edit-case` | `case.rename` | **MISMATCH**（見缺陷 1、2） | WIRED | 恢復前 toast `被害人姓名需為 1 至 200 字`、標題不變；恢復後 toast `案件名稱已保存。`、標題轉 `1151103林○華涉嫌詐欺案（陳大明）（<caseId>）` |
| 8 | 匯出 Word | `#btn-export-brief-docx`（`#btn-export-brief-header` 轉呼叫） | `document.export`（`brief.list` 取 Confirmed） | WIRED | WIRED | toast `已匯出 Word：…-Solved-v.docx（v1，sha256 …）`；DB `document_version(slot=Solved, v1, is_active=1)` |

恢復後 `probe-result.json`：11 個步驟全 `WIRED`／`PRESENT`，`findings: []`。
恢復前 `probe-result-prefix.json`：步驟 7 兩項 `MISMATCH`／`MISSING`。

## 3. 缺陷與最小 diff 恢復

### 缺陷 1：更名入口被空的人物欄位阻斷（失配，非缺失）

- 症狀（`probe-result-prefix.json` 步驟 7）：`#btn-save-edit-case` 回報 `被害人姓名需為 1 至 200 字`，彈窗不關、標題不變。
- 但 DB 已完成更名：`case_record.initial_name = '1151103林○華涉嫌詐欺案（陳大明）'`（`case.rename` 在驗證之前已送出）。→ 使用者看到錯誤訊息，實際名稱已改，屬「訊息誤導＋流程中斷」。
- 根因：`app.js` 編輯彈窗的「被害⼈／涉嫌⼈」欄位於開啟時以最新人物**預填**，尚未建立該角色時為空字串；儲存時的驗證把「空白」當成「格式錯誤」而 `return`，連帶中止同一交易中的案件更名與後續欄位。
- 前：
  ```js
  for (const item of requested) {
    if (!item.name || item.name.length > 200) { showToast(`${item.label}需為 1 至 200 字`); return; }
  ```
- 後：
  ```js
  // 空白＝該角色本次不變更（欄位於開啟彈窗時以最新人物預填；尚未建立人物時為空）。
  for (const item of requested) {
    if (item.name.length > 200) { showToast(`${item.label}需為 1 至 200 字`); return; }
    if (!item.name) continue;
  ```
- 授權理由：這是既有呼叫路徑的行為修正，非新契約。>200 字的拒絕訊息與 `participant.add` 呼叫完全不變；只是把「未填」由「視為錯誤」改為「本次不變更」，與欄位預填語義一致。未動 `name` 長度上限、未動後端。

### 缺陷 2：更名後頁首標題與案件下拉選單不刷新

- 症狀：`case.rename` 成功後 `#case-display-name` 仍為舊名（`reloadCaseDetails` 只重載子項目，不寫名稱顯示；`selectedCase.name` 亦未更新）。
- 前：
  ```js
  await call('case.rename', { caseId: selectedCase.caseId, name: newName });
  saved.push('案件名稱');
  …
  await reloadCaseDetails(selectedCase.caseId);
  ```
- 後：
  ```js
  await call('case.rename', …);
  selectedCase = { ...selectedCase, name: newName };   // 記憶體狀態同步
  saved.push('案件名稱');
  …
  await reloadCaseDetails(selectedCase.caseId);
  // 更名後同步頁首標題與案件下拉選單（reloadCaseDetails 只重載子項目，不動名稱顯示）
  const displayNameEl = document.getElementById('case-display-name');
  if (displayNameEl) displayNameEl.textContent = `${selectedCase.name}（${selectedCase.caseId}）`;
  await loadOverviewCases();                            // 重用既有清單載入，下拉標籤與階段一致
  ```
- 授權理由：只補「顯示同步」，重用既有 `loadOverviewCases()`（不新增函式、不新增命令）。未改 `case.rename` 契約、未改 DB 形狀；`case_record.revision` 維持 1（更名不動來源修訂）。

落地 diff 僅 `src/Judicial3.Desktop/ui/app.js` +8/−1，`index.html`／`style.css`／後端零變更。

## 4. 涉嫌人問句中立性查核（對照 PROCEDURAL_RULES_v1.0）

- **UI 不產生問句文本**：詢問頁籤只有空白自由輸入（`#qa-text-input` placeholder＝「問句內容」、`#qa-purpose-input`＝「問句目的」），沒有任何預填、範本或誘導性提示語。
- **詞彙掃描**：對 `ui/*.js`、`ui/*.html`、`ui/*.txt` 掃 `犯人|嫌犯|犯罪成立|你涉嫌|為什麼要|承認犯|已經犯罪|證明你` → 0 命中。角色標籤為中性法務用語「涉嫌人」（`option value="Suspect"`）。
- **問句與參與者的綁定**：`#qa-target-select` 由 `currentParticipants` 生成，值為參與者 id；UI 不會在無涉嫌人時自動生成嫌疑問句。
- **AI 路徑（未接 UI）**：`src/Judicial3.Desktop/Program.cs:1176` 系統提示詞要求「涉嫌人（Suspect）：中立查證行程與解釋，不預設犯罪成立，保留反向可能」，並由 `ParseQuestionDraft` 做結構契約（`targetId` 白名單、`purpose` 列舉、`basisQuotes` 逐字、題數上限）。此路徑 UI 無入口（見第 5 節），故不構成本票 UI 中立性風險。
- **判定**：PASS。UI 層無「預設犯罪成立」的入口、文案或預填。

## 5. 未修復項（記錄待主線核定，未靜默擴權）

1. **`questions.generate` 無 UI 入口**：命令已在 dispatcher 接線（`Program.cs:151`），但 `ui/` 從未有對應按鈕（`git log -S"questions.generate" -- src/Judicial3.Desktop/ui/` 無任何提交）。`PLAN_v8.1.md` 的「已接線（11-09 integration）」指 dispatcher 層，UI 層不成立。補入口屬**新增使用者行為**（且觸發 AI 出站），非「恢復被移除的接線」，依契約不自行補。
2. **破獲後 STALE 重評估提示**：來源修訂後，`renderAnalyses`／`renderQuestionsAndAnswers` 有 STALE 徽章（`STALE｜來源已變更`／`已過期`），但 `renderBriefPreview`／`renderBriefOutput` 只列 `Confirmed`，已確認條陳轉 Stale 後會**靜默消失**（退回模板／顯示「尚未有已確認條陳」），UI 沒有「已過期，請重新評估」的提示。屬 R-12 鏈路需求（票 07 範圍）。
3. **更名無名稱歷史**：`SourceStore.RenameCase` 直接 `UPDATE case_record SET initial_name`，無歷史表；票 07 的「名稱歷史」在資料層尚不存在（票 04/05 範圍）。
4. **文案**：`renderParticipants` 顯示 `角色=Suspect｜id=<guid>`、`#qa-target-select` 顯示 `姓名（Suspect）`，對使用者暴露內部 enum 與 id（非中立性問題，屬文案債）。

以上皆未修改。

## 6. 落地驗證與回歸證據

| 項目 | 指令 | 結果 |
| --- | --- | --- |
| JS 語法 | `node --check src/Judicial3.Desktop/ui/app.js` | 通過 |
| 桌面建置 | `dotnet build src/Judicial3.Desktop/Judicial3.Desktop.csproj -c Debug` | 成功（0 錯誤；1 既有警告 `Program.cs:596` CS8600） |
| UiHarness 預設流程 | `dotnet run --project tools/Judicial3.UiHarness/Judicial3.UiHarness.csproj -c Debug` ×3 | **3/3 PASS（exit 0）**；caseId `2edd04c1…`、`301db8d0…`、`0dbfdb20…` |
| 破獲主線探針（恢復後） | `python .audit/suspect-line-audit/probe_suspect_line.py` | 11/11 WIRED，findings 空 |
| 破獲主線探針（恢復前） | 同上，`bin/ui/app.js` 換回 `14e0658` 版 | 步驟 7 MISMATCH（缺陷 1、2 重現） |

- 恢復前後對照用的 `bin/ui/app.js` 於量測後已還原（`git hash-object` = `d0e61a6…`，與 `HEAD` 一致）。
- **全套 `dotnet test Judicial3.sln` 未執行**（依指派留主線）。
