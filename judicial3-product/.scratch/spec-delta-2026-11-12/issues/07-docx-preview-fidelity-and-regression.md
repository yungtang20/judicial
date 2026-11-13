# 07: DOCX 忠實預覽可行性與 Phase 4／M0 回歸證據

**What to build:** 兩個不可混入功能票的驗證工作，合成一張決策切片：

1. **DOCX 忠實預覽可行性**：判定在不引入 Word 的前提下，能否保證「預覽與下載 DOCX 外觀一致」。若不能，產出**具名**的 `BLOCKED`／`NOT VERIFIED` 結論與已知限制清單，而不是假裝已檢核。
2. **HEAD 回歸證據**：在 HEAD `25063b4` 重跑 Phase 4 E2E 與 M0 E2E，確認 F-01／F-02／F-03 修復是否真的成立，並留下可重跑證據。

**Blocked by:** 06（需要模板填空與檢核管線才能比較預覽）

**Status:** ready-for-agent（可先做第 2 部分；第 1 部分可能以 BLOCKED 結案）

## Demo Path

- 第 1 部分：取 06 產出的 DOCX，分別用（a）結構化預覽、（b）公司環境可用的渲染方式，比較固定文字位置、分頁、表格寬度、字型；輸出「一致／不一致／無法判定」矩陣。
- 第 2 部分：`Judicial3.UiHarness --phase4-e2e --evidence .audit/<新目錄>`；另跑 M0 E2E；讀回 DB 與文件版本。

## Acceptance Criteria

### 7.1 預覽保真

- [ ] 建立比較矩陣：固定文字、段落順序、分頁位置、表格寬度、字型、行距。
- [ ] 長文（跨頁）必須被測試；分頁差異可被偵測。
- [ ] 若無法取得 Word 渲染，明確標 `BLOCKED`／`NOT VERIFIED`，並列出受影響欄位與風險。
- [ ] 不得以「Open XML SDK 可開啟」推論「外觀一致」。
- [ ] 結論需具名（誰判定、何時、用什麼環境）。

### 7.2 Phase 4／M0 回歸

- [ ] 在 HEAD 重跑 Phase 4 E2E，逐項確認 F-01（破獲條陳可匯出）、F-02（三槽位各一 active）、F-03（舊條陳／舊問句轉 STALE）。
- [ ] 結果為 PASS／FAIL／NOT_RUNNABLE 三態，不得把 NOT_RUNNABLE 記為 PASS。
- [ ] 無 Key 的 AI 步驟標 `NOT_RUNNABLE`。
- [ ] M0 E2E 重跑並附證據。
- [ ] 證據含：console、DB 唯讀複本、文件版本 SHA-256、報告。
- [ ] 連續兩次執行結果一致（可重複性）。

## Negative Tests

- [ ] 長文分頁差異未被偵測 → 失敗。
- [ ] 把「SDK 可開啟」當成「預覽一致」→ 失敗（流程禁止）。
- [ ] 把 `NOT_RUNNABLE` 記成 PASS → 失敗。
- [ ] 只跑一次就宣稱可重複 → 失敗。

## Evidence Required

- 預覽比較矩陣與判定紀錄。
- `.audit/<新目錄>/REPORT.md`、`run-console.txt`、DB 複本、文件複本。
- F-01／F-02／F-03 的逐項狀態。
- 若 `BLOCKED`：具體阻斷原因與可選解法（例如引入 Word 渲染需公司授權）。

## Out of Scope

- 不為了預覽一致而引入未授權的 Word 自動化。
- 不修改產品功能（本票只驗證與判定）。
- 不重跑已存在的舊報告當成新證據。
