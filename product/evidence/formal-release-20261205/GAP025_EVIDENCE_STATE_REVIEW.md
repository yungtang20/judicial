# GAP-025 證據狀態分離審查

## 結論

**工程審查：READY。** 非實作者 reviewer 直接檢查工作樹、相關消費者與測試紀錄，無 P0／P1。此結論只表示程式可提交，不是法律詞義核定，也不宣告 GAP-025 結案。

程式與測試入庫於 commit `02089ef6c5635e4d2158f1acb41d21b84651f39b`。

## 已驗證行為

- 僅接受 `SUPPORTS`、`CONTRADICTS`、`INSUFFICIENT`、`WITHDRAWN` 四種方向；其他值以 `INVALID_EVIDENCE_DIRECTION` 拒絕。
- 只有 `SUPPORTS` 進支持集合、只有 `CONTRADICTS` 進反駁集合。不足與撤回不消除支持缺口，也不產生「反證／矛盾」問句目的。
- 每個 `EvidenceRelation` 明確保存 `ADMISSIBILITY_UNKNOWN` 與 `PROBATIVE_VALUE_UNDETERMINED`；即使主張支持 `EVIDENCE_ADMISSIBILITY`，要件仍全部 `NOT_DETERMINED`，法律結論仍 `WITHHELD`。
- 離線研究 raw JSON 保存方向、證據能力與證明力三個獨立欄位；實際 `AnalysisElementRecord.Support` 也保存三態，Desktop 可沿用現有 Support 顯示路徑。
- 舊四欄 raw JSON 缺少新欄位時， reviewer 以唯讀探針實測建構子預設值為兩個未判斷狀態；舊方向字串不影響 `EvidenceInvalidation` 的證據／要件定位。
- 活躍程式及 Loop4、候選篩選、竊盜案例 fixtures 已完成新詞彙切換；歷史 evidence 輸出保持原樣，不回填、不改寫。

## 測試證據

`gap025-evidence-state-tests.log`：

- Judicial3.Legal.Tests：219/219 PASS。
- Judicial3.Architecture.Tests：40/40 PASS。
- SHA-256：`82a7eadda20d45af28eff51c323ba9d31a28b00b490c4c543a667a42c2448a7a`。

核心新增行為測試先紅後綠：模型測試先因缺少兩個狀態欄位而編譯失敗；產品整合測試先證明保存字串只有 `INSUFFICIENT`，修正後才通過。

## 保留給法律審查

- 六態詞彙及法律語義仍須法律審查者核定。
- `CandidateSelection` 目前把 `WITHDRAWN` 的要件 key 保留為研究範圍主張，因此仍可圈選候選與問題；它不增加支持、不改變 `WITHHELD`，但「撤回是否應退出研究範圍」屬法律詞義決策，本次不擅自變更。
- Desktop UI 未實際操作；這不是 UI 驗收通過。正式勤務、法律核定及其他 Gate 均不受本工程 READY 影響。
