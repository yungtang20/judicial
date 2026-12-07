# GAP-018 洗錢防制法版本中繼資料審查

## 結論

**6 筆子集工程與資料完整性：READY。** 非實作者以 HEAD JSON 對工作樹逐筆逐欄位比對，確認只有 `effective_date` 及目錄中繼資料改變，無 P0／P1。整個 GAP-018 維持 OPEN，這不是法律核定或 GATE-01／03 PASS。

提交：`3fbe78327dfc14150529b51f6b40f3ccff886c97`。

## 官方依據與寫入值

- 現行《洗錢防制法》第 31 條：除第 6、11 條外自公布日施行。2024-07-31 版第 2、3、19 條的 `effective_date` 為 `2024-07-31`。
  https://law.moj.gov.tw/LawClass/LawAll.aspx?pcode=G0380131
- 105 年版本第 23 條：自公布日後六個月施行。2016-12-28 版第 2、3、14 條的 `effective_date` 為 `2017-06-28`。
  https://law.moj.gov.tw/LawClass/LawOldVer.aspx?pcode=G0380131&lnndate=20161228&lser=001
- 官方沿革另記 2024 年全文 31 條的同樣施行規則，以及 2016 年全文 23 條的公布後六個月規則。

`published_date` 沒有被直接複製到舊版 `effective_date`；舊版公布後六個月的差異已保留。

## 不變邊界

- `text`、`text_sha256`、URL、provenance、published_version／published_date 未改。
- `verification_status=NOT_VERIFIED` 與 `event_date_applicability=NOT_VERIFIED` 未改。
- 版本施行日不是個案行為時適用核定，未新增 `VERSION_VERIFIED` 或 `APPLICABILITY_VERIFIED`。
- `valid_until` 未推定，避免把下一次整部修正日誤當個別條文失效日。
- PROVENANCE 的洗錢目錄雜湊為 `83328ab19f1ee0bb3538c313f645688bdc3e11c8366f9b6e75c174b10a0aeb54`，筆數 6 相符。

## 驗證

- 新增測試釘選 6 筆公布日、施行日及行為時未核實狀態。
- 完整 Legal：221/221 PASS。
- 完整 Architecture：40/40 PASS。
- 每筆 text SHA-256 與目錄雜湊實算相符。
- 測試紀錄：`gap018-money-laundering-tests.log`，SHA-256 `c073a90bc2ad2ae22a2591c67e6e3a9c693be00ee9ee3dfc4f9d8d37ae10e9b4`。

其餘來源的公布／施行／沿革與行為時適用性仍待官方資料及法律審查，GAP-018 不因此關閉。
