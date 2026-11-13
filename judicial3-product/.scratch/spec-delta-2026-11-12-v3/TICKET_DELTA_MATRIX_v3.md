# 票券增量矩陣 v3（TICKET_DELTA_MATRIX_v3）

- 基準：HEAD `25063b4`、`PLAN_v8.1.md`、`SPEC_DELTA_v3.md`
- 原則：只為真實缺口開票；能合併就合併；不把票數當品質。
- 前提：本機不存在 `J3-008～035`；不虛構對照。
- 狀態用語：`READY`／`BLOCKED`／`PENDING_DECISION`／`EXISTING_NO_REDO`。

---

## 0. 裁決摘要

| 類別 | 數量 | 票券 |
|---|---|---|
| 新開票 | 8 | `01`～`08`（與 v2 相同，定點修正） |
| 候選新票 | 1 | `09`（CaseStage；**僅 P-03/P-04 核定後才成立**） |
| 併入既有票券 | 0 | — |
| 不開票／已存在 | 8 類 | 見 §4 |

v3 沒有為了「看起來完整」而增加票；`09` 是責任缺口的最小候選，不是既定工作。

---

## 1. 需求 → 現況 → 缺口 → 票券（只列 v3 變動）

### 1.1 法律分析（02）

| ID | 需求 | v2 | v3 修正 |
|---|---|---|---|
| A4 | 法源版本與驗證狀態 | `legal_source` 三狀態 | 五狀態＋驗證事件；02 顯示驗證紀錄 ID |
| A8 | 來源修訂後重檢 | 只比 `sourceRevision` | 來源或法源狀態變更都進 STALE 判定 |
| A9 | 不得把推論當結論 | `InferenceFlag` | 不變；新增人工確認紀錄要求 |

### 1.2 智慧問句（03）

| ID | 需求 | v2 | v3 修正 |
|---|---|---|---|
| B2 | 多重程序身分 | `sequence` | 加 `effective_from/to`、`basis_kind/ref`、`recorded_at` |
| B3 | 目的／待確認／依據 | 有 | 加 `inquiry_session_id`、`target_role` |
| B8 | 來源修訂 → 問句 STALE | 列為驗收，但無實作機制 | 加 `question.source_revision`、`origin`；放寬 `Confirmed→Stale`；append 時標記受影響問句 |
| B11 | 詢問場次與權利告知 | 無 | 新增 `inquiry_session`；告知只能人工記錄 |

### 1.3 AI 呼叫（04）

| ID | 需求 | v2 | v3 修正 |
|---|---|---|---|
| C5 | 綁五個 ID | `sourceRevision`＋`operationId` 等 | 加 `answer_state_digest`、`evidence_digest`、`legal_source_digest`、`input_digest`、`input_snapshot` |
| C6 | 晚到／取消不覆蓋 | 比 `operationId`＋`sourceRevision` | 比 `input_digest`；回答更正也會失效 |
| C9 | 依賴連鎖 | 只列 `artifact_dependency` | 明訂產出時寫邊、更正時遞迴、驗收附邊與清單 |

### 1.4 純文字條陳（05）

| ID | 需求 | v2 | v3 修正 |
|---|---|---|---|
| D5 | 四態 | 有 | 不變 |
| D10 | 複製來源 | 強制版本選取 | 預設目前編輯器；歷史另開；未存明示 |
| D11 | 不做 HTML 清洗 | 有 | 加 `<script>` 原樣保留與複製≠貼上 |

### 1.5 正式公文書（06／08）

| ID | 需求 | v2 | v3 修正 |
|---|---|---|---|
| E4 | 只有核准欄位可填 | `approved != 1` | 封閉式 `NOT EXISTS`；INSERT／UPDATE 各一 |
| E11 | 預覽忠實度 | 單一「預覽」 | L1／L2／L3＋`DEVELOPMENT_TEST_PASS`／`COMPANY_RUNTIME_NOT_VERIFIED` |
| E14 | 不存在／NULL／舊版本 | 未列 | 八類反例全部納入 |

### 1.6 案件階段（09 候選）

| ID | 需求 | v2 | v3 修正 |
|---|---|---|---|
| S3 | CaseStage 相容 | 列 P-03，無票 | 明訂 05／06 排除；核定後由 09 承擔 |
| S10 | 複製≠送出 | 只寫在 05 | 提升為跨票契約；05／09 都要測 |
| S11 | 取消 Word 不卡住 | 只有一句 | 09 明訂撤回／豁免事件 |

---

## 2. 票券清單與狀態（v3）

| 票 | 標題 | 擁有結構 | Blocked By | 狀態 |
|---|---|---|---|---|
| 01 | 最小共用前置契約 | 遷移框架、`ai_operation`、`legal_source`＋驗證事件 | 無（P-01/P-02 待核） | `PENDING_DECISION` |
| 02 | 法律分析元素級涵攝 | `analysis_*` | 01 | `BLOCKED` |
| 03 | 批次詢問計畫、多重身分、詢問場次 | `participant_role_assignment`、`inquiry_session`、`question_plan_item`、`pending_check*`、`question` 擴充 | 01 | `BLOCKED` |
| 04 | 回答更正、依賴連鎖、AI 輸入版本 | `answer_correction`、`artifact_dependency` | 01 | `BLOCKED` |
| 05 | 純文字條陳與一鍵複製 | `brief_revision`、`brief_copy_log` | 01（明確依賴） | `BLOCKED` |
| 06 | 正式公文書模板填空與下載 | `document_template`、`template_field*`、`document_render` | 01、08 | `BLOCKED` |
| 07 | HEAD Phase 4／M0 基線重取 | 無 | 無 | `READY`（唯讀驗證） |
| 08 | DOCX 預覽可行性 spike | 無 | 無 | `READY`（決策 spike） |
| 09 | CaseStage 完成事件 | `case_stage_event`（核定後） | P-03、P-04 | `PENDING_DECISION`（候選） |

> `07`／`08` 是唯讀／決策工作，不阻塞任何功能票；但它們的結論會影響 06 與 M0。
> `09` 不是 READY；未核定前不得實作、不得標完成。

### DAG

```
01 ──> 02
  ├──> 03
  ├──> 04
  ├──> 05
  └──> 06 <── 08
07（獨立，唯讀）
08（獨立，spike）
09（P-03/P-04 核定後才成立；不阻塞 01～08）
```

- `07`、`08` 立即並行。
- `06` 若 08 判定 C／D 且使用者未明確接受限制 → 維持 `BLOCKED`。
- `05` 若改用既有欄位而不建 `brief_revision`，可重新評估依賴；目前設計依賴 01。
- `03` 與 `04` 都碰問句／回答狀態，但擁有權不同：03 管問句生命週期與來源修訂標記；04 管回答更正與依賴閉包。不得互建對方的表。

### 遷移協調

- 每票只建自己的表；schema 版本由整合者遞增。
- 合併後重跑 `TEST_BASELINE_HEAD.txt` 逐項比對。
- `01` 只建共用表；不得偷建 `analysis_*`、`question_plan_*`、`answer_correction`、`brief_revision`、`document_template`、`case_stage_event`。

---

## 3. 為什麼是這 8＋1 票

- **01 縮減並加深**：只留跨票共用，但把法源從「值域」提升為「驗證事件契約」。
- **02 不變範圍**：元素級分析仍是獨立垂直切片；只調整法源狀態與 STALE 判定。
- **03 加深**：多重身分＋詢問場次＋問句 STALE 三者必須同一票，否則問答無法追溯。
- **04 加深**：回答更正與 AI 輸入版本必須同一票，否則 `input_digest` 沒有生產者。
- **05 簡化**：取消強制版本選取，降低 UI 複雜度；仍保留版本鏈。
- **06 後移**：先由 08 判定預覽；欄位授權改封閉式。
- **07／08 拆分**：基線驗證與預覽 spike 責任不同，都不得被功能票綁住。
- **09 候選**：只有 P-03／P-04 核定才成立；用來避免「規格要求但所有票都排除」的缺口。

---

## 4. 不開票／已存在且不需重做

| 項目 | 理由 |
|---|---|
| 回答閘門（僅 Confirmed 可答） | `round8-b0-phase4/05` 已完成；本輪只加測試鎖住 |
| 既有 `document.export` Word 匯出 | 已存在；不得刪除或取代 |
| append-only 來源 | 已存在；新表比照 |
| 備份／還原 | 已存在；新表納入 M0 前置 |
| Privacy Gateway 骨架 | 已存在；新 AI 呼叫一律經過 |
| 115 手冊／舊函釋點次 | 已存在；不重寫、不冒充 |
| 黃金案例與評分規則 | 已存在；不得改寫 |
| 法源 manifest | 已存在；01 只做匯入與狀態，不重建 |
| 重跑 Phase 4 | 併入 07，不另開純驗證票 |
| J3-008～035 對照 | 不存在，無法對照 |
| 113 函原件 | 外部依賴，以未驗證轉錄處理 |
| DOCX 像素級一致 | 超出可保證範圍，由 08 判定 |

---

## 5. 與既有票券（不改狀態）

| 既有票 | 關係 |
|---|---|
| `surgical-refactor/09` | manifest 被引用；不改狀態 |
| `round8-b0-phase4/03` | AI 可用性風險 |
| `round8-b0-phase4/05` | 回答閘門基線 |
| `round8-b0-phase4/07` | 由 07 票重取 HEAD 證據；F-03 現況見 `LOCAL_STATE_AUDIT_v3 §3` |

---

## 6. 共通驗收定義

- 每票必須有可實跑 Demo Path。
- 每票至少一條負向測試，且修復前必須失敗。
- AI 票無 Key 時 `NOT_RUNNABLE`。
- 文件票不得以整檔雜湊取代保護內容比對。
- 遷移票必須在複本驗證，附備份與還原。
- 不得降低 L0／G0／G1／B0／M0。
- 測試必須附 ID diff，不以「全綠」結案。
- 有 blocker 的票不得標 `READY`。
- 待決事項不得升級為強制規格。
