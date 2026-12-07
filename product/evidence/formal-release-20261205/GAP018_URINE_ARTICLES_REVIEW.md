# GAP-018 刑事訴訟法採驗條文公布日審查

## 結論

**3 筆子集工程與資料完整性：READY_SUBSET。** 非實作者以 HEAD JSON 對工作樹逐筆逐欄位比對，確認只有 `published_date` 及目錄中繼資料改變，無 P0／P1。整個 GAP-018 維持 OPEN，這不是法律核定或 GATE-01／03 PASS。

提交：`2067c6755968879182ee157574040b655adf3d87`。

## 官方依據與寫入值

刑事訴訟法官方沿革第 54 項記載：民國 114 年 11 月 11 日修正第 205-2 條，並增訂第 205-3、205-4 條。三筆 `published_date` 均寫為 `2025-11-11`。

第 205-3 條另由 MCP `article_history` 確認同日增訂；第 205-2、205-4 的個別查詢逾時，未宣稱成功。三者均以官方全法沿革第 54 項為共同依據，不補造個別查詢紀錄。

## 不變邊界

- 沿革未明定個別施行條款，`effective_date` 全部維持 `NOT_VERIFIED`。
- 未以公布日推定施行日，也未套用一般期間規則作成法律判斷。
- `event_date_applicability`、`verification_status` 均維持 `NOT_VERIFIED`。
- `text`、`text_sha256`、URL、provenance、retrieved_at 未改。
- PROVENANCE 的目錄雜湊為 `e37116f674d015eb2f6ff09d8676f3cdfb3b52996105adceb0cf5a74c1efa479`，筆數 43 相符。

## 驗證

- 新增測試釘選三筆公布日，並要求施行日、行為時適用性均為未核實。
- 完整 Legal：222/222 PASS。
- 完整 Architecture：40/40 PASS。
- 三筆 text SHA-256 與目錄雜湊實算相符。
- 測試紀錄：`gap018-urine-articles-tests.log`，SHA-256 `444f62030a40ec38be38a14e15503d7bf3a55e87ff1d1a56e674e9c6d503f4be`。

其餘來源與個案行為時、程序時及分析時適用性仍待官方資料與法律審查，GAP-018 不因此關閉。
