# GAP-041 法源比對精度審查

## 結論

**工程與資料完整性：READY。** 非實作者 reviewer 以 HEAD JSON 對工作樹逐筆逐欄位比對，確認 209 筆降準且其他來源欄位不變，無 P0／P1。此結論不是法律核定，也不是 GATE-01 PASS。

提交：`f3631048433d47163c2df529bc72e9ff0f06feb6`、`b44afca7f4e945360f6bf2bdd698028a3998a9c0`。

## 修正範圍

- civil 23、criminal 104、sexual_harassment 34、follow_harassment 23、police_procedure 25，共 209 筆。
- 僅將同時具有 `TEXT_MATCH_NO_WHITESPACE_*` 證據且原標 `TEXT_MATCH_OFFICIAL` 的來源降為 `TEXT_MATCH_NO_WHITESPACE`。
- `NOT_VERIFIED` 保持不變；`TEXT_MATCH_LAW_ALL` 的逐字證據保持 `TEXT_MATCH_OFFICIAL`。
- `text`、`text_sha256`、URL、provenance、法源版本與法律核定均未改變。
- 五個目錄日期是中繼資料修訂日，不是重新觀察官方原文日；PROVENANCE 九檔雜湊全部實算相符。
- `C0000001:27` 經官方 MCP 逐字复核一致，但未以此升格該筆或其他來源。

## 測試與審查

- 完整 Legal：220/220 PASS。
- 完整 Architecture：40/40 PASS。
- 最終 CRLF 與兩個提交後，LegalSourceAuthorityTests 聚焦測試：4/4 PASS。
- 全部公開目錄 text SHA-256、五個修訂目錄及 PROVENANCE 九檔雜湊通過。
- 測試雙向約束：去空白證據不得標逐字；去空白狀態也必須有對應證據前綴。
- 三筆 `TEXT_MATCH_LAW_ALL` 類代表來源均釘選逐字狀態，包括曾誤改並復原的 `K0040013:114`。

測試紀錄：`gap041-source-precision-tests.log`，SHA-256 `20df72629f190919762c1470dfa62a52fea21a99554b7ef0c3fceb9a35972746`。

## 邊界

- 本次是降準標記，不是 209 筆官方原文重新查證，不補造兩輪逐字核對。
- 未改變產品流程的 `IsVerified=false`、`WITHHELD` 或勤務限制。
- 後續只有取得保留原字串的官方核對證據，才可升為 `TEXT_MATCH_OFFICIAL`；法律審查與行為時適用性另行處理。
