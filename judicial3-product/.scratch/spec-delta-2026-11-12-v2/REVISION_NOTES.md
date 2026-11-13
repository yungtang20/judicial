# 第二輪獨立審查與最小必要修正（REVISION_NOTES）

- 審查日期：2026-11-12
- 基準：Git HEAD `25063b46ddf0ef7e194a83f4bcf2d360f4950cd7`、`PLAN_v8.1.md`、`CONTRACTS.md`、使用者本輪 12 點指示
- 性質：**規格層修訂**。未修改產品程式、未執行資料庫遷移、未部署、未發布外部 Issue、未變更任何既有票券狀態。
- 原始版本：`../spec-delta-2026-11-12/`（v1）完整保留，未覆寫。
- 本版：`../spec-delta-2026-11-12-v2/`（v2，本資料夾）。
- 方法：Matt `to-spec`／`to-tickets`／`domain-modeling` 的 **ADAPTED** 手動等效流程。

---

## 0. 先檢查 v1 自身的問題（內部矛盾與需求衝突）

| # | v1 問題 | 類型 | 影響 |
|---|---|---|---|
| C-01 | 關卡語意錯置：v1 把 L0 寫成「法源／人工手冊」、G1 寫成「人工確認」、B0 寫成「備份／還原」 | 事實錯誤 | 整份閘門評估失效 |
| C-02 | `SPEC_DELTA §4.1` 與 `issues/01` 把 7 類結構放進同一票，與「最小共用契約」要求衝突；票內又要求逐項驗收，範圍過寬 | 需求衝突 | 票券無法獨立交付 |
| C-03 | `issues/01` 要求舊條陳「全數回填為 Confirmed」，未依原始 `DraftState` 映射 | 需求衝突 | 會把草稿誤升為定稿 |
| C-04 | `TICKET_DELTA_MATRIX` 說 05「無（可與 01 並行）」；`issues/05` 又用 `brief_revision` | 依賴錯標 |
| C-05 | `issues/07` 同時做「預覽可行性」與「Phase 4／M0 基線」，且 blocked by 06 | 基線被無關功能綁住 |
| C-06 | `issues/06` 把「結構化預覽」寫成可接受的預覽，未先證明 Word 版面 | 可能把 HTML 預覽冒充 Word |
| C-07 | `issues/03` 五角色互斥；113 函被寫成可引用的必問規則 | 角色模型不合理；法源未驗證卻像已核定 |
| C-08 | `issues/04` 把「更正理由」寫成必填（P-06 建議必填） | 未決政策被當已核定 |
| C-09 | `issues/06` 要求 DB 對 `approved=false` 拒寫，但沒有欄位值儲存與約束設計 | 無法實作／驗證的驗收條件 |
| C-10 | 多處以「190 測試全綠」當相容性證據 | 測試被刪／放寬也會全綠 |
| C-11 | 多票在 blocker 未完成、關鍵需求未決時仍標 `ready-for-agent` | 狀態失真 |

> 以上矛盾已在 v2 逐項修正；下表為修訂前後差異。

---

## 1. 修訂前後差異表

| 編號 | 檔案 | v1 問題 | v2 修正 | 嚴重性 |
|---|---|---|---|---|
| R-01 | `REGRESSION_AND_GATE_IMPACT.md` | L0／G0／G1／B0／M0 定義錯置 | 依 PLAN v8.1 與本輪指示重寫：L0 公司實機可行性、G0 外傳控制、G1 真實文字偵測評估、B0 案件智慧品質、M0 端到端驗收；備份還原改列 M0 前置 | 高 |
| R-02 | `issues/01` | 單票塞入角色、回答更正、法源、分析、問句、條陳、模板等不相干結構；舊條陳無條件 Confirmed | 縮為**最小共用前置契約**：遷移基礎＋`ai_operation`＋`legal_source`；其餘表下放各垂直票；舊條陳映射規則移到 05，且依原始 `DraftState` 一對一映射 | 高 |
| R-03 | `issues/03` | 五角色互斥；113 函被當成已驗證法定必問 | 改為**多重程序身分**（`participant_role_assignment`，可同時具多身分並保留歷程）；113 函標 `UNVERIFIED_TRANSCRIPT`，只能當候選清單；保留單批 12 題上限，新增分批與待查覆蓋追蹤 | 高 |
| R-04 | `issues/04` | 更正後未定義連鎖 STALE；更正理由被寫成必填 | 新增 `artifact_dependency` 傳遞標記：分析、問句、條陳、**未定稿**正式文書；已定稿文件不改，只加「來源已變更」提示；`reason` 改 nullable，政策列 PENDING | 高 |
| R-05 | `issues/05` | 複製默默取較舊確認版；以 HTML 清洗可能刪掉合法 `<`、`&` 文字 | 改為「使用者明確選定版本才複製」；以純文字緩衝區逐字輸出，**不做 HTML 清洗**；與 01 的依賴明確化 | 高 |
| R-06 | `issues/06` | 把結構化 HTML 預覽當 Word 排版；預覽未先驗證就進完整實作 | 06 改為 blocked by 08；明文禁止以 HTML 預覽冒充 Word；若無忠實預覽則整票維持 `BLOCKED`，不得標完成 | 高 |
| R-07 | `issues/07`（拆分） | 預覽可行性與 HEAD 基線混為一票，且依賴 06 | 拆為 **07（HEAD Phase 4／M0 基線，獨立）** 與 **08（DOCX 預覽可行性 spike，獨立）** | 高 |
| R-08 | `SPEC_DELTA.md`、`issues/05` | 只說「不推進階段」，未定義何時可完成 | 提出每槽**需人工核定**的業務完成條件與 `case_stage_event`；明禁以檔名或剪貼簿推定程序完成；條陳 Word 取消不得使案件永久卡住 | 高 |
| R-09 | `TICKET_DELTA_MATRIX.md`、全部票 | blocker 未完成或關鍵需求未決仍標 `ready-for-agent`；05 標獨立 | 重訂狀態：僅 07、08 為 `ready-for-agent`；02～06 為 `blocked`；01 為 `pending-decision`；DAG 重畫 | 高 |
| R-10 | `issues/06` | `approved=false` DB 拒寫無儲存與約束支撐 | 指定 `template_field_value` 表＋`BEFORE INSERT/UPDATE` trigger（檢查 `approved=1`），或明採應用層驗證；二者皆可測 | 中 |
| R-11 | `REGRESSION_AND_GATE_IMPACT.md` | 以 190 全綠當相容性證據 | 改為**測試識別碼基線**（`TEST_BASELINE_HEAD.txt`，190 個唯一 ID）＋逐項比對規則；禁止刪除／略過／放寬後仍算通過 | 高 |
| R-12 | `SPEC_DELTA.md §4.1` | 宣稱一次 v9 建全部表 | 改為「共用契約表在 01；其餘各票以 additive migration 自帶」，並定義遷移順序協調 | 中 |
| R-13 | `issues/02` | 未表明分析表所有權 | 明列 `analysis_*` 由 02 擁有，01 只提供遷移基礎與 `legal_source`／`ai_operation` | 中 |
| R-14 | `LOCAL_STATE_AUDIT.md` | 測試節只寫 190 全綠 | 加註須逐項比對並引用基線檔 | 低 |
| R-15 | 多處 | 113 函「5 項可被引用」語意像已核定 | 一律改為「未驗證轉錄／候選清單」，不得標法定必問 | 中 |
| R-16 | `issues/01`／`06` | 模板與分析表歸屬重疊 | 明確單一擁有者，禁止兩票同時建同一表 | 中 |
| R-17 | `README.md` | 仍寫 7 票與舊依賴 | 改為 8 票與新 DAG | 低 |

---

## 2. 修訂後最小 Ticket 清單與 Blocked By

| 票 | 標題 | 擁有資料結構 | Blocked By | 狀態 |
|---|---|---|---|---|
| 01 | 最小共用前置契約：遷移基礎、`ai_operation`、`legal_source` | 遷移框架、`ai_operation`、`legal_source` | 無（需先核 P-01/P-02） | `pending-decision` |
| 02 | 法律分析元素級涵攝與法源版本 | `analysis_run`、`analysis_element`、`analysis_dispute`、`analysis_gap` | 01 | `blocked` |
| 03 | 批次詢問計畫與多重程序身分 | `participant_role_assignment`、`question_plan_item`、`pending_check`、`pending_check_coverage` | 01 | `blocked` |
| 04 | 回答更正、依賴連鎖 STALE、AI 守門 | `answer_correction`、`artifact_dependency`、`ai_operation`（共用） | 01 | `blocked` |
| 05 | 純文字條陳四態與「所見即所複製」 | `brief_revision`、`brief_copy_log` | 01（明確依賴，不再標獨立） | `blocked` |
| 06 | 正式公文書模板填空、檢核與 DOCX 下載 | `document_template`、`template_field`、`template_field_value`、`document_render` | 01、08（且 08 結論不得為「無忠實預覽」） | `blocked` |
| 07 | HEAD Phase 4／M0 基線重取 | 無（唯讀驗證） | 無 | `ready-for-agent` |
| 08 | DOCX 預覽可行性決策 spike | 無（spike／決策） | 無 | `ready-for-agent` |

### DAG

```
01 ──> 02
  ├──> 03
  ├──> 04
  ├──> 05
  └──> 06 <── 08
07（獨立）
08（獨立）
```

- 07、08 可立即並行，不等待任何功能票。
- 06 必須等 08 給出「可忠實預覽」或使用者明確接受限制；否則 06 維持 `BLOCKED`。
- 02～05 共用 01 的遷移基礎，但資料表各自擁有；不得兩票同建一表。

### 遷移順序協調（避免並行衝突）

- 每票只新增自己的表／欄，不改他人表。
- schema 版本號由整合者依合併順序遞增（v9、v10…），票內 migration 以「可重入、只增不減」撰寫。
- 若同時合併，整合者負責重排 migration 並重跑 `TEST_BASELINE_HEAD.txt` 比對。

---

## 3. 尚待使用者決策的事項

| 編號 | 問題 | 選項 | 建議 | 卡住的票 |
|---|---|---|---|---|
| P-01 | 法源存哪裡 | A. 只讀 `evaluation/legal-sources/manifest.json`；B. 匯入 SQLite `legal_source` | B（可備份、可版本化），manifest 作匯入來源 | 01、02、03 |
| P-02 | schema 節奏 | A. 01 建全部；B. 01 只建共用，其餘各票自帶 | **B**（本版已採） | 01 |
| P-03 | 案件完成條件 | A. 維持檔名推導；B. 新增 `case_stage_event` 人工核定；C. 兩者並行 | B＋舊資料唯讀相容 | 05、後續 |
| P-04 | 受理／破獲是否必須有正式文件才算完成 | A. 必須；B. 條陳確認即可；C. 可人工豁免並記錄理由 | C（避免 Word 取消導致永久卡住） | 05、06 |
| P-05 | 回答更正理由是否必填 | A. 必填；B. 選填；C. 先選填、政策核定後再強制 | C | 04 |
| P-06 | 多重程序身分是否需生效時間 | A. 只需目前身分＋歷程；B. 需生效／失效時間 | A 先做，B 若程序需求明確再加 | 03 |
| P-07 | DOCX 忠實預覽方式 | A. Word 渲染；B. LibreOffice；C. 無忠實預覽，功能 BLOCKED | 由 08 spike 以公司環境實測決定 | 06、08 |
| P-08 | 113 函原件取得 | 外部依賴；未取得前不得標法定必問 | 維持 `UNVERIFIED_TRANSCRIPT` | 03 |

---

## 4. 已有證據與仍需驗證

### 4.1 已有證據（本輪可引用）

| 項目 | 證據 |
|---|---|
| Git 基準 | HEAD `25063b4`、分支 `round1-agnes-provider`、工作樹乾淨（v1/v2 為未追蹤新檔） |
| 測試清單基線 | `TEST_BASELINE_HEAD.txt`：190 個唯一測試識別碼，SHA-256 `7333CB78…C0502B` |
| 測試實跑 | 190 passed／0 failed（2026-11-12 本輪） |
| 既有架構 | 分層、命令匯流排、schema v8、append-only、STALE、備份、Privacy 骨架 |
| 115 手冊 | PDF 與文字抽取；第 119／120 點位置已定位 |
| 113 函 | **僅二手轉錄**（5 項），官方原件不存在 |
| 黃金案例 | `GOLD_CASES_v1.0.json` 已含要件／缺口／證據／禁止假設 |
| 法源 manifest | `evaluation/legal-sources/manifest.json` 存在，產品未消費 |
| Phase 4 舊報告 | `.audit/phase4-exit-e2e-20261112/REPORT.md`（**非 HEAD 證據**） |

### 4.2 仍需驗證

| 項目 | 狀態 | 由誰／哪票 |
|---|---|---|
| HEAD Phase 4 E2E（F-01～F-03） | `NOT VERIFIED` | 07 |
| M0 端到端 | `NOT VERIFIED` | 07 |
| DOCX 忠實預覽 | `NOT VERIFIED`／可能 `BLOCKED` | 08 |
| 真實 Gemini／G0 出站 | `NOT VERIFIED`（無 Key） | 04＋G0 |
| G1 真實文字偵測評估 | 未開始 | 02／03 上線前 |
| B0 案件智慧品質 | 方法債待修 | 02／03＋人類審查 |
| L0 公司實機手動項 | PARTIAL | 公司端回傳 |
| ApprovalBaseline 文號 | PENDING | 使用者 |

---

## 5. 本輪實際變更的文件清單

### 5.1 新增（v2）

| 檔案 | 說明 |
|---|---|
| `REVISION_NOTES.md` | 本文件 |
| `README.md` | v2 導覽（8 票、新 DAG、狀態） |
| `SPEC_DELTA.md` | 修訂版規格 |
| `TICKET_DELTA_MATRIX.md` | 修訂版矩陣與裁決 |
| `REGRESSION_AND_GATE_IMPACT.md` | 修訂版閘門與回歸 |
| `LOCAL_STATE_AUDIT.md` | 修訂版稽核（測試節補基線比對） |
| `TEST_BASELINE_HEAD.txt` | 190 個測試識別碼基線 |
| `issues/01-minimal-shared-contract.md` | 重寫 |
| `issues/02-legal-analysis-element-mapping.md` | 修訂 |
| `issues/03-question-batch-plan.md` | 重寫 |
| `issues/04-answer-correction-and-ai-guard.md` | 修訂 |
| `issues/05-plain-text-brief.md` | 重寫 |
| `issues/06-formal-document-template.md` | 修訂 |
| `issues/07-head-baseline-verification.md` | 拆分後（僅基線） |
| `issues/08-docx-preview-feasibility.md` | 新增（spike） |

### 5.2 未變更

- `../spec-delta-2026-11-12/` 全部 v1 檔案（原樣保留）。
- 產品程式、SQLite、文件、既有票券、`.audit` 報告：均未變更。

> 註：v1 的 `issues/07-docx-preview-fidelity-and-regression.md` 在 v2 不再存在；其內容已拆入 07 與 08。v1 原檔保留供對照。

---

## 6. Git 前後狀態對照

| 時點 | HEAD | 分支 | 追蹤檔變更 | 未追蹤 |
|---|---|---|---|---|
| 本輪開始前 | `25063b4` | `round1-agnes-provider` | 0 | `.scratch/spec-delta-2026-11-12/` |
| 本輪結束後 | `25063b4`（未變） | `round1-agnes-provider`（未變） | 0 | v1 目錄＋`.scratch/spec-delta-2026-11-12-v2/` |

- 未執行 commit、未切換分支、未 rebase、未 reset。
- 所有修訂皆為新檔案；無任何既有檔案被覆寫。

---

## 7. 本輪未做

- 未改產品程式碼、未跑遷移、未部署。
- 未重跑 Phase 4／M0（那是 07 的工作）。
- 未呼叫真實 Gemini。
- 未更新任何既有票券狀態、未建立外部 Issue。
- 未刪除 v1 或任何歷史文件。
