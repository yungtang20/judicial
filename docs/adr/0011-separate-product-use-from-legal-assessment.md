# ADR-0011：分離產品使用限制與個案法律評估

- 日期：2026-12-03
- 狀態：PROPOSED
- 關聯：GAP-024（P0）、GATE-07

## 背景

`ProcedureReview` 與 `PolicePowersScreen` 是離線研究篩檢，不是法律判斷器。原輸出以 `NOT_PERMITTED` 表示不可供正式現場使用；消費者容易將它理解成個案行為依法禁止，混淆產品限制與法律評估。

## 決策

- `status=RESEARCH_ONLY` 表示輸出性質。
- `legal_assessment=HUMAN_REVIEW_REQUIRED` 表示系統未作成個案合法／違法結論，需人工審查；輸入完整、缺漏或篩檢條件不支持，都不得自行改成法律禁止或允許。
- `product_field_use=NOT_PERMITTED` 表示此研究功能不授權正式現場使用，不是個案違法判定。
- 保留 `event_date_applicability=NOT_VERIFIED`、內部 SOP `UNKNOWN` 與各檢查點 `HUMAN_REVIEW_REQUIRED`。
- 不新增推定違法狀態。未來如需表達法律禁止，須由法律審查者核定狀態定義、證據門檻與使用方式，再另行決策。

## 後果

序列化輸出由含糊的 `field_use` 改為 `product_field_use`，並新增 `legal_assessment`。目前沒有 Application／Desktop 消費端；未來整合必須依分欄呈現，不能把篩檢輸入狀態翻譯成合法性結論。工程測試僅證明契約，不等於法律審查通過。

## 驗收

- 缺輸入、輸入不支持與輸入支持三類情境，法律狀態均為 `HUMAN_REVIEW_REQUIRED`。
- 產品使用限制固定為 `NOT_PERMITTED` 且獨立欄位。
- `ProcedureReview` 與 `PolicePowersScreen` 均不輸出法律禁止或合法結論。
- 獨立法律審查前，GAP-024 維持 OPEN，GATE-07 法律層不得標 PASS。
