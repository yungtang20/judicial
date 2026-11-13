# 增量規格包 v3：法律分析深化、智慧問句、純文字條陳、正式公文書模板

- 產出日期：2026-11-12（第三輪定點修正）
- Git 基準：分支 `round1-agnes-provider`、HEAD `25063b46ddf0ef7e194a83f4bcf2d360f4950cd7`
- 性質：唯讀稽核＋規格增量＋票券草案＋隔離探針。未改產品程式、未執行正式遷移、未發布外部 Issue、未變更既有票券狀態。
- 方法：Matt `ask-matt → to-spec → to-tickets`＋`domain-modeling`，**ADAPTED** 手動等效流程。
- 前版：`../spec-delta-2026-11-12-v2/`（v2）與 `../spec-delta-2026-11-12/`（v1）完整保留。

## 先讀哪一份

| 順序 | 文件 | 用途 |
|---|---|---|
| 1 | `REVISION_NOTES_v3.md` | v2 問題、v3 修正、已解／未解、待核定、對抗式自審 |
| 2 | `CONTRACT_VERIFICATION.md` | 六個核心契約與可重跑證據 |
| 3 | `TICKET_DAG.md` | READY／BLOCKED／PENDING_DECISION／EXISTING_NO_REDO |
| 4 | `SPEC_DELTA_v3.md` | 增量規格本體 |
| 5 | `TICKET_DELTA_MATRIX_v3.md` | 需求→現況→缺口→票券 |
| 6 | `REGRESSION_AND_GATE_IMPACT_v3.md` | 回歸、閘門、安全隔離 |
| 7 | `LOCAL_STATE_AUDIT_v3.md` | 本機現況與 F-03 判定 |
| 8 | `ACCEPTANCE_EVIDENCE.md` | 實際執行、命令、環境、結果、未執行 |
| 9 | `issues/01`～`09` | 票券本體 |

## 文件導覽

| 文件 | 用途 |
|---|---|
| `REVISION_NOTES_v3.md` | 變更說明與自審 |
| `SPEC_DELTA_v3.md` | 增量規格（v3） |
| `TICKET_DELTA_MATRIX_v3.md` | 票券矩陣與裁決 |
| `TICKET_DAG.md` | 依賴圖與 READY 判定 |
| `REGRESSION_AND_GATE_IMPACT_v3.md` | 回歸／閘門／風險 |
| `LOCAL_STATE_AUDIT_v3.md` | 程式落點與探針判定 |
| `CONTRACT_VERIFICATION.md` | 契約驗證報告 |
| `ACCEPTANCE_EVIDENCE.md` | 驗收證據摘要 |
| `TEST_BASELINE_HEAD.txt` | 190 個測試識別碼基線（自 v2 原樣複製） |
| `issues/01`～`09` | 九張票（09 為候選） |

## 票券狀態（v3）

| 票 | 標題 | Blocked By | 狀態 |
|---|---|---|---|
| 01 | 最小共用前置契約 | 無（P-01/P-02 待核） | `PENDING_DECISION` |
| 02 | 法律分析元素級涵攝 | 01 | `BLOCKED` |
| 03 | 批次詢問計畫、多重身分、詢問場次 | 01 | `BLOCKED` |
| 04 | 回答更正、依賴連鎖、AI 輸入版本 | 01 | `BLOCKED` |
| 05 | 純文字條陳與一鍵複製 | 01 | `BLOCKED` |
| 06 | 正式公文書模板填空與下載 | 01、08 | `BLOCKED` |
| 07 | HEAD Phase 4／M0 基線重取 | 無 | `READY` |
| 08 | DOCX 預覽可行性 spike | 無 | `READY` |
| 09 | CaseStage 完成事件（候選） | P-03、P-04 | `PENDING_DECISION` |

```
01 ──> 02
  ├──> 03
  ├──> 04
  ├──> 05
  └──> 06 <── 08
07（獨立，唯讀）
08（獨立，spike）
09（核定後才成立）
```

## 本輪修正重點

1. **法源**：CHECK 不足；改五狀態＋`legal_source_verification`＋轉移／凍結 trigger。
2. **欄位授權**：`approved != 1` 有 NULL 繞過；改封閉式 `NOT EXISTS`，INSERT／UPDATE 各一。
3. **AI 輸入版本**：不再只看 `sourceRevision`；加回答／證據／法源 digest 與 `input_snapshot`。
4. **依賴邊**：產出時寫邊、更正時遞迴、驗收附邊與受影響清單。
5. **身分與場次**：加 `effective_from/to`、`basis_ref`、`inquiry_session`；問答可追溯。
6. **F-03**：以隔離探針判定現況；票 07 改九列矩陣，不得改測試真值。
7. **CaseStage**：複製≠送出；取消 Word 不卡住；P-03／P-04 維持 PENDING；候選 09 不 READY。
8. **條陳複製**：簡化為「目前條陳 → 修改 → 一鍵複製目前顯示內容」。
9. **DOCX**：L1／L2／L3＋`DEVELOPMENT_TEST_PASS`／`COMPANY_RUNTIME_NOT_VERIFIED`。
10. **測試**：190 實跑、0 failed、0 skip、ID 0 diff；但只代表既有測試，不代表新功能。

## 三個必知事實

1. **J3-008～035 在本機不存在**，不虛構對照。
2. **113 函僅二手轉錄**，維持 `UnverifiedTranscript`；本輪未升級。
3. **DOCX 忠實 L2 預覽未證實**；08 未給 A/B 前，06 維持 `BLOCKED`。

## 使用方式

1. 先讀 `REVISION_NOTES_v3.md`，確認要核定的 P-01～P-08。
2. 以 `TICKET_DAG.md` 決定可開始的票；目前只有 07、08。
3. 票券檔可直接搬入 `.scratch/<feature>/issues/`；編號依實際 Feature 重排，內容不需改。
4. 不要把「190 passed」當成新功能或 Gate 通過。
