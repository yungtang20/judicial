# ADR-0015：以唯讀評估呈現證據失效範圍

- 日期：2026-12-05
- 狀態：PROPOSED
- 關聯：GAP-031、GATE-06、GATE-09

## 背景

`EvidenceInvalidation` 已能計算證據新增、撤回或修改後的影響範圍，但主程式沒有操作入口。直接改寫舊分析會破壞原始證據與草稿的可追溯性。

## 決策

- 新增 `CaseApplication.AssessEvidenceChange` 與 Desktop `evidence.assess`，讀取指定 run 的實際分析封套，從 `draft` 重新計算影響範圍。
- 回傳受影響要件、候選、問句與理由，標示 `RequiresRecompute`。問句只從該 run 封套的 `questionIds` 關聯；舊 run 無關聯時回報 `QUESTION_LINKS_NOT_RECORDED`，不得掃全案同要件問句代替。不得把撤回或修改轉成已證實事實，也不自動作廢或改寫原分析。
- 原 run、問題與回答保留。後續重算必須建立新 run，並由人工判斷是否採用。
- 無對應證據、未知要件、未知 run、`Incomplete` run 或封套格式錯誤時 fail closed。追問、爭點、缺口與候選決策也統一拒絕 `Incomplete` run。
- Schema v20 遷移逐筆核對舊離線 run 的 `questionIds`、question 與 question_meta；缺鏈或無法證明完整者標 `Incomplete`，不以預設 `Complete` 掩蓋舊部分失敗。

## 後果

- 使用者可在 Desktop 看到待重算範圍，而非只依賴引擎測試。
- 此功能是唯讀研究評估，不等於完成證據能力、證明力或法律審查。

## 驗收

- 修改既有證據可找出原關聯要件、候選與問句。
- 撤回不存在證據時回報 `EVIDENCE_NOT_FOUND`。
- Desktop 實際顯示待重算範圍，法律結論維持 `WITHHELD`。
