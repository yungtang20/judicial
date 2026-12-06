# ADR-0013：統一法源載入與部署快照核驗

- 日期：2026-12-05
- 狀態：PROPOSED
- 關聯：GAP-041、GAP-042、GATE-01、GATE-09

## 背景

AI 與離線研究各自解析法源檔。公開目錄的核對欄位在載入時被捨棄，發布包也缺少公開目錄與原始快照，導致產品無法在獨立目錄重現核驗。

## 決策

- `Judicial3.Legal.Catalog.LegalSourceAuthority` 是 manifest 的唯一解析器。`Judicial3.Ai.LegalSourceCatalog` 只配接既有型別，不另讀檔或解析 JSON。
- `PublicSource` 保留核對方式、取得時間、效力層級、日期與關聯資料。關聯資料以 `JsonElement` 保留原形，不強制轉成字串。
- 原始快照狀態分為 `VERIFIED`、`RAW_SNAPSHOT_ABSENT`、`RAW_SNAPSHOT_MISMATCH`。缺快照不得標為已驗證位元組；AI 綁定行為仍依既有條文快照規則，不改成另一種失敗模式。
- Desktop 發布包包含 manifest、raw 與 `legal-skill/knowledge/public`。公開目錄與 manifest 的版本、項次及核對精度各自保留，不以原始雜湊不同推定法律衝突。
- `Judicial3.Legal.Sources` 繼續作為法規更新專用管線，不當成 Desktop 的第四套即時載入器。

## 後果

- 既有 `Resolve` 與 digest 的公開行為不變。缺 raw 時會明確回報，不再只有開發機的雜湊證據。
- 發布版必須重新執行外部目錄 E2E。原有 zero-install 證據不得直接沿用。
- 此 ADR 不證明原文字元與去空白比對相同，也不證明行為時適用或法律審查完成。

## 驗收

- 100 筆條文與 128 個原始快照可在發布目錄重算雜湊。
- 缺 raw 的案例明確回報 `RAW_SNAPSHOT_ABSENT`。
- 公開來源的核對欄位可由呼叫端讀取。
- AI 的項次與 digest 測試全部通過。
