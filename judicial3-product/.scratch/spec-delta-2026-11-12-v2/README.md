# 增量規格包 v2：法律分析深化、智慧問句、純文字條陳、正式公文書模板

- 產出日期：2026-11-12（第二輪獨立審查與最小必要修正）
- Git 基準：分支 `round1-agnes-provider`、HEAD `25063b46ddf0ef7e194a83f4bcf2d360f4950cd7`
- 性質：唯讀稽核＋規格增量＋票券草案。未改產品程式、未執行遷移、未發布外部 Issue、未變更既有票券狀態。
- 方法：Matt `ask-matt → to-spec → to-tickets`＋`domain-modeling`，**ADAPTED** 手動等效流程。
- 原始版本：`../spec-delta-2026-11-12/`（v1）完整保留；本版為 v2。

## 文件導覽

| 文件 | 用途 |
|---|---|
| `REVISION_NOTES.md` | **先讀**：v1 矛盾、修訂前後差異、最小票單、待決事項、證據狀態、變更清單、Git 對照 |
| `LOCAL_STATE_AUDIT.md` | 本機現況、HEAD 基準、程式落點、票券庫存、法源資產 |
| `SPEC_DELTA.md` | 增量規格（v2） |
| `TICKET_DELTA_MATRIX.md` | 需求→現況→缺口→票券矩陣與裁決 |
| `REGRESSION_AND_GATE_IMPACT.md` | 回歸、相容性、AI／DOCX 風險、正確閘門定義與影響 |
| `TEST_BASELINE_HEAD.txt` | 190 個測試識別碼基線（供逐項比對） |
| `issues/01`～`08` | 八張垂直切片票（含 Demo Path、負向測試、證據要求） |

## 票券依賴（v2）

```
01 ──> 02
  ├──> 03
  ├──> 04
  ├──> 05
  └──> 06 <── 08
07（獨立）
08（獨立）
```

- `07`、`08` 可立即並行。
- `06` 必須等 `08` 的預覽可行性結論；不可行則維持 `BLOCKED`。
- `05` 明確依賴 `01`（v1 曾誤標獨立）。

## 本版修正重點

1. 閘門定義改正：L0 公司實機、G0 外傳控制、G1 真實文字偵測評估、B0 案件智慧品質、M0 端到端。
2. Ticket 01 縮為最小共用契約；其餘資料表下放各垂直票。
3. Ticket 03 改為多重程序身分、分批與待查覆蓋；113 函維持未驗證轉錄。
4. Ticket 04 補上依賴連鎖 STALE；更正理由暫不強制。
5. Ticket 05 改為「使用者選定版本才複製」、逐字純文字、不清洗 HTML。
6. Ticket 06 先等 08 判定預覽；不得以 HTML 冒充 Word。
7. Ticket 07 拆分：07 只做 HEAD 基線；08 只做預覽可行性。
8. 狀態與 DAG 重訂；只有 07、08 為 `ready-for-agent`。
9. 測試改以 ID 基線比對，不以「190 全綠」結案。

## 三個必知事實

1. **J3-008～035 在本機不存在**，不虛構對照。
2. **113 函僅二手轉錄**，官方原件缺失 → `UNVERIFIED_TRANSCRIPT`／`SOURCE_MISSING`。
3. **DOCX 忠實預覽未證實**；08 未通過前，正式文書維持 `BLOCKED`。

## 使用方式

1. 先讀 `REVISION_NOTES.md`，確認要核定的 P-01～P-08。
2. 以 `TICKET_DELTA_MATRIX.md` 決定實際開票數。
3. 票券檔可直接搬入 `.scratch/<feature>/issues/`；編號依實際 Feature 重排，內容不需改。
