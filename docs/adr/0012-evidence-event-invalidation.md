# ADR-0012：以附加證據事件驅動局部失效

- 日期：2026-12-08
- 狀態：ACCEPTED（工程實作；法律與正式勤務審查未完成）
- 關聯：GAP-031、INV-007、GATE-06

## 背景

`EvidenceInvalidation` 已能計算證據變更的影響，但主程式沒有事件、持久化或操作路徑。來源修訂造成的 STALE 不能代替證據撤回或矛盾。失效必須沿依賴鏈計算，不能把全案產物一律標為失效，也不能新增未核定的法律狀態。

## 決策

- schema v20 新增 `evidence_event`、`evidence_impact`、`evidence_question_impact`，全部 append-only。
- 事件種類沿用現有 `Added`、`Withdrawn`、`Modified`。矛盾或更正使用 `Modified`，不新增法律狀態詞彙。
- Application 以分析 run 的原始草稿執行 `EvidenceInvalidation.Assess`，只保存該 run 實際包含的要件影響。無法解析的 run 記為未評估，不補推測。
- 分析 run 的 `IsStale` 由來源 revision 或事件影響計算。問句只透過 `question_meta.element` 的明確關聯轉為 `Stale`。
- 事件、影響與問句狀態更新在同一 SQLite 交易。歷史草稿、候選處分、回答與原始證據描述不刪除、不改寫。
- v19 遷移先備份，再加新表。舊資料不重建、不回填事件。

## 後果

目前只對能還原 `FraudDebtDraft` 的離線研究 run 計算關聯影響。其他格式列為未評估。新證據必須指定有效要件；撤回或修改可沿用原關聯。沒有明確要件關聯的手動問句不受影響。

這是工程失效傳播，不代表證據能力、證明力、法律結論或正式勤務核准。獨立法律與安全審查仍必要。

## 驗收

- 撤回 `E1` 只讓關聯 run 與問句轉為 STALE，無關 run 與問句保持原狀。
- 新增或修改只影響指定要件，影響與原因可讀回。
- 未知要件與無依據事件拒寫，且不留下部分事件。
- v19 資料與既有來源保留，遷移備份存在，schema 為 v20。
- 桌面可新增事件並看到局部 STALE 與未評估提示。
