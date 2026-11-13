# 增量規格包：法律分析深化、智慧問句、純文字條陳、正式公文書模板

- 產出日期：2026-11-12
- Git 基準：分支 `round1-agnes-provider`、HEAD `25063b46ddf0ef7e194a83f4bcf2d360f4950cd7`
- 性質：**唯讀稽核＋規格增量＋票券草案**。未修改產品程式、未執行遷移、未發布外部 Issue、未變更任何既有票券狀態。
- 方法：Matt `ask-matt → to-spec → to-tickets` 的 **ADAPTED** 手動等效流程（技能已安裝但本 harness 無法直接呼叫），並套用 `domain-modeling` 的概念邊界檢查。

## 文件導覽

| 文件 | 用途 |
|---|---|
| `LOCAL_STATE_AUDIT.md` | 本機現況、HEAD 基準、程式落點、票券庫存、法源資產、未驗證事項 |
| `SPEC_DELTA.md` | 增量規格（Matt 章節結構）＋未決事項＋expand–migrate–contract |
| `TICKET_DELTA_MATRIX.md` | 需求→現況→缺口→票券矩陣；合併／不開票裁決 |
| `REGRESSION_AND_GATE_IMPACT.md` | 回歸、相容性、AI／DOCX 風險、L0／G0／G1／B0／M0 影響 |
| `issues/01`～`07` | 七張垂直切片票券草案（含 Demo Path、負向測試、證據要求） |

## 票券依賴

```
01 ──> 02
  ├──> 03
  ├──> 04
  └──> 06 ──> 07
05（獨立，可並行）
```

## 三個必須先知道的事實

1. **J3-008～035 在本機不存在**（全 repo 無 `J3-` 字樣）。本包以實際票券與程式落點比對，不虛構 J3 對照。
2. **113 函僅有二手轉錄**，官方原件缺失；任何引用一律 `SOURCE_MISSING`，不得當成已驗證。
3. **DOCX 忠實預覽未證實**；在 07 票給出證據前，正式文書預覽一律標 `BLOCKED`／`NOT VERIFIED`。

## 未決事項（需主線核定）

| 編號 | 問題 | 建議 |
|---|---|---|
| P-01 | 確認純文字條陳是否推進 CaseStage | 不推進 |
| P-02 | `Other` 角色是否保留 | 保留＋`role_note` |
| P-03 | 法源存 manifest 或 SQLite | SQLite＋manifest 匯入 |
| P-04 | schema 一次 v9 或拆 v9/v10 | 先 v9 核心 |
| P-05 | DOCX 忠實預覽是否引入 Word 渲染 | 先結構化預覽並標 `NOT VERIFIED` |
| P-06 | 回答更正是否需理由欄 | 必填 |

## 如何使用

1. 先讀 `LOCAL_STATE_AUDIT.md` 確認基準沒有漂移（HEAD 或工作樹若已變，需重取證據）。
2. 用 `SPEC_DELTA.md` 對齊範圍與未決事項。
3. 用 `TICKET_DELTA_MATRIX.md` 決定實際要開哪幾票（本包建議 7 票，但不強制全開）。
4. 票券檔可整批搬進既有 `.scratch/<feature>/issues/`；編號需依實際 Feature 重新排列，內容不需改。
