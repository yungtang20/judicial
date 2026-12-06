# GATE-09 獨立工程契約審查

## 審查範圍

非實作者 reviewer 唯讀檢查 `OfflineLegalResearchFlowTests`、`OfflineLegalResearchApplication`、Desktop `research.run`、法源載入器及原始 E2E。審查不是法律審查、公司環境驗收或正式勤務核准。

## 初次發現

- 主程式呼叫鏈真實存在，不是測試手工接線冒充整合。
- `research.run` 將 `legalConclusion` 與 `requiresHumanReview` 硬編在 DTO，形成第二個狀態來源。
- 既有 `offline-research-e2e.json` 早於後續研究引擎與來源引文修正，不能代表目前程式。
- `LegalSourceCatalog.Empty` 會在 manifest 缺失時將所有引用標為未核驗。這是文件化的 fail-open 可用性選擇，不是法源已核驗的證據。
- Desktop 指令分派層只有 CDP E2E，沒有較快的單元測試。

## 修正與重跑

Commit `3d8ff5f6016aabfa986d50c01470505d961c8e52` 將 DTO 改為從 `result.Run.RawJson` 的 `draft.legalConclusion` 及 `result.Run.RequiresHumanReview` 派生。

同一 commit 重新建置並執行：

- Architecture.Tests：39/39 PASS。
- 實際 Desktop `--offline-research-e2e`：14/14 PASS。
- 正式 `research.run` 入口、SQLite 讀回、STALE、證據事件、程序檢查與無外部 AI 路徑均保存於 `offline-research-gate09-final.json`。
- 測試與建置紀錄保存於 `gate09-final-tests.log`。

## 四項判定

| GATE-09 條件 | 結果 | 依據 |
| --- | --- | --- |
| 契約、版本與失敗模式測試 | PASS | `offline-candidate-research-v3`、缺候選、缺要件、角色不相容、Incomplete 阻擋 |
| 單一法源載入器與資料權威 | PASS | `LegalSourceAuthority` 唯一解析 manifest；`PublicSourceCatalog` 是不同知識產物，未另建第二份產品目錄 |
| 未移植功能 fail closed | PASS | `WITHHELD`、`Unknown`、`Unresolved`、`IsVerified:false`；缺法源與注入失敗不升格 |
| 虛構資料主程式整合路徑 | PASS | 目前 commit 的實際 Desktop `research.run` E2E |

## 結論與移交

**ENGINEERING: READY。**

`LegalSourceCatalog.Empty` 的 fail-open 限制仍須在正式簽認時揭露。Desktop 分派層目前由較慢的 CDP E2E 兜底。`OfflineLegalResearchApplication` 的 `TEST-` caseKey 前綴沒有行為影響，保留為維護事項。

法律結論維持 `WITHHELD`。本結論不取代法律、公司環境或其他 Gate 的驗收。
