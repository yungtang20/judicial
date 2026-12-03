## 本輪範圍與未做

- 執行任務：LEGAL-000 → LEGAL-001 → LEGAL-002 → LEGAL-003 → LEGAL-004（第一階段 G02 官方法源完整性）及 LEGAL-000-R1 → LEGAL-001-R1 → LEGAL-002-R1（退回補正：法源完整性複驗、公開法源研究、法源語義驗證）。
- 未做：未碰觸程式、測試、私有快取資料內容；未新增或刪除任何檔案；未 commit/push/tag；未處理真實案件、個資、筆錄或未公開材料；未進入第二階段 §14（G03–G07、G10 法律審查工作包）。
- 明確寫：「未宣稱法律審查完成；法律結論 WITHHELD。」

## 變更檔案與摘要

- `legal-skill/knowledge/public/fraud_debt_public_sources.json`：35→43 筆來源（移除 2 筆裁判資料 TPSM/PTDM、4 筆跨目錄重複 ID，新增 8 筆官方單條頁來源：毒品 §25、採驗尿液實施辦法 §1、刑訴 §205-2~205-4、少年 §3-2、§18、§18-1~18-7），補加 11 個 additive 欄位及語義要素（related_workflows、related_legal_elements）；未知值 NOT_VERIFIED / [] / null；不改既有 text/url/id/kind/name/provenance/text_sha256/event_date_applicability。
- `legal-skill/knowledge/public/money_laundering_public_sources.json`：6 筆來源，同上 additive 欄位補齊。
- `legal-skill/knowledge/public/follow_harassment_public_sources.json`：2 筆來源，同上 additive 欄位補齊。
- `legal-skill/knowledge/public/police_procedure_public_sources.json`：20 筆來源；補加 11 個 additive 欄位；新增 6 筆官方單條頁來源（C0010011:3-1、D0080079:19、D0050071:18、D0080211:4、C0000008:32-1、C0000013:11），text 與 text_sha256 取自官網原文並嚴格對應；所有 PROVIDED 項目 legal_basis 來源（17 筆）已補寫 official_page_crosscheck 與 11 項語義要素（related_workflows、related_legal_elements）。
- `legal-skill/knowledge/public/police_powers_public_sources.json`：3 筆來源，補加 11 個 additive 欄位；3 筆 PROVIDED 項目 legal_basis 來源（D0080145:6、7、29）已補寫 official_page_crosscheck 與 11 項語義要素（related_workflows、related_legal_elements）。
- `legal-skill/knowledge/public/police_coverage_map.json`：CASE_DIVERSION 與 SPECIAL_CASE_PROCEDURES 維持 PENDING、legal_basis 為空陣列；open_questions 補充已查範圍、候選條文、未覆蓋面與判定；未覆蓋者不列入 legal_basis；內部簽核／派案固定 UNKNOWN，不列入 legal_basis。
- `legal-skill/knowledge/public/PROVENANCE.json`：同步更新所有來源目錄與 police_coverage_map.json 的 sha256 與筆數（fraud_debt 35→43 筆，police_procedure 20 筆，police_powers 3 筆，follow_harassment 2 筆，money_laundering 6 筆）；snapshot_date 為 2026-11-28；notes 補充 LEGAL-000-R1／LEGAL-001-R1／LEGAL-002-R1 變更紀錄；authority 維持 legal-skill/knowledge/public 為工作權威。

## 法源驗證證據

LEGAL-000-R1（法源完整性複驗）：
- §9.1 完整性腳本：RESULT PASS；74 筆來源（5 個來源目錄）均 TEXT_OK 且 PROVENANCE_OK；coverage_hash OK；missing_basis []；無跨目錄重複 ID；PROVENANCE 全檔案 sha256 與筆數一致；event_date_applicability 全部 NOT_VERIFIED；官方單條頁兩輪 TEXT_MATCH 皆通過；problems []。

LEGAL-001-R1（公開法源研究）：
- 優先研究 6 類法源：毒品危害防制條例第25條（C0000008:25）、採驗尿液實施辦法第1條（I0030029:1）、刑事訴訟法第205條之2~205-4（C0010001:205-2~205-4）、組織犯罪防制條例第11條（C0000013:11，重複於 police_procedure 目錄，保留該目錄版本）、少年事件處理法第3條之2（C0010011:3-2）、第18條（C0010011:18）、第18條之1~7（C0010011:18-1~18-7）。
- 所有新來源來自全國法規資料庫官方單條頁，catalog_crosscheck 兩輪 TEXT_MATCH，problems []；SHA-256 與官方原文嚴格對應；event_date_applicability 維持 NOT_VERIFIED。
- 原 LEGAL-001 6 筆候選來源（C0010011:3-1、D0080079:19、D0050071:18、D0080211:4、C0000008:32-1、C0000013:11）維持兩輪 TEXT_MATCH。
- C0010011:3-1 少年事件處理法第3-1條，https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010011&flno=3-1，SHA256 90a705b8…，TEXT_MATCH（兩輪）
- D0080079:19 性侵害犯罪防治法第19條，https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=D0080079&flno=19，SHA256 1e3ed3f4…，TEXT_MATCH（兩輪）
- D0050071:18 家庭暴力防治法第18條，https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=D0050071&flno=18，SHA256 6e3172e7…，TEXT_MATCH（兩輪）
- D0080211:4 跟蹤騷擾防制法第4條，https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=D0080211&flno=4，SHA256 6260004e…，TEXT_MATCH（兩輪，已在 follow_harassment 目錄）
- C0000008:32-1 毒品危害防制條例第32-1條，https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000008&flno=32-1，SHA256 0bd67ccb…，TEXT_MATCH（兩輪，判定為不足：主體為檢察官）
- C0000013:11 組織犯罪防制條例第11條，https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000013&flno=11，SHA256 424cc572…，TEXT_MATCH（兩輪，判定為不足：僅檢舉人保密）
- catalog_crosscheck 第1輪：checked 20，statuses {TEXT_MATCH: 20}，problems []
- catalog_crosscheck 第2輪：checked 20，statuses {TEXT_MATCH: 20}，problems []
- 對應關係：上述 6 條寫入 CASE_DIVERSION（少年事件面）與 SPECIAL_CASE_PROCEDURES（六類中部分類別）的 open_questions 作為候選線索；兩項因未達「全部類別皆有直接規範警察處理程序條文」而維持 PENDING。

LEGAL-002-R1（法源語義驗證）：
- 17 個 PROVIDED 項目 legal_basis 來源全部補齊 11 項語義要素（法規名稱及條次、規範主體、適用對象、啟動條件、法律義務或權限、例外及禁止事項、權利保障、程序期限、法律效果、對應 Judicial3 功能、版本與適用時點）。
- C0010001:88、88-1、92、95、100-2、122、133、139、196-1、230、231、242（刑事訴訟法，12 筆）；I0050005:3、12（犯罪被害人權益保障法，2 筆）；D0080145:6、7、29（警察職權行使法，3 筆）。
- 判定：17/17 去空白後與官方單條頁原文完全一致，text_sha256 正確，保持 PROVIDED；已補寫 official_page_crosscheck = TEXT_MATCH_OFFICIAL_SINGLE_PAGE_20261128。
- 無來源降回 PENDING。
- C0010001:88、88-1、92、95、100-2、122、133、139、196-1、230、231、242（刑事訴訟法，12 筆）
- I0050005:3、12（犯罪被害人權益保障法，2 筆）
- D0080145:6、7、29（警察職權行使法，3 筆）
- 判定：17/17 去空白後與官方單條頁原文完全一致，text_sha256 正確，保持 PROVIDED；已補寫 official_page_crosscheck = TEXT_MATCH_OFFICIAL_SINGLE_PAGE_20261128。
- 無來源降回 PENDING。

## 測試與檢查結果

- §9.1 資料腳本：RESULT PASS（見上文統計）。
- `dotnet test tests/Judicial3.Legal.Tests/Judicial3.Legal.Tests.csproj -c Release`：變更後 99/99 通過、0 失敗。
- §9.4 私有目錄：僅 `.gitignore` 與 `PRIVATE_SOURCE.json`；`git status` 僅顯示我修改的 `legal-skill/knowledge/public/*.json`，無 `.cs`、`.csproj`、測試、架構文件變更；未 commit、未 push。
- LEGAL-003：13 個項目（12 items + POLICE_POWERS）均有非空 open_questions；內部簽核／派案／表單固定 UNKNOWN；未以推測或二手整理補足；WITHHELD 與 NOT_VERIFIED 未變。現狀符合，無須修改。
- LEGAL-004：本輪未使用私有快取；私有目錄仍只有兩個允許檔；無外送紀錄。

## 未解、PENDING 與風險

- CASE_DIVERSION：PENDING；legal_basis 為空。已查：刑事訴訟法第5、8、9、10條為法院管轄（非警察端直接規範）、第250條主體為檢察官；少年事件處理法第3、18、3-1條可直接規範少年移送與詢問；社會秩序維護法第33、35條僅涵蓋社維案件；行政程序法第17、18條（PCode A0030055）屬無管轄權移送，警察是否適用須法律評價；內部簽核／派案無公開法源（UNKNOWN）。下一步：待具資格人員確認刑事／行政／其他機關分流面之適用性；若確認有直接條文再補入 legal_basis 並改為 PROVIDED。
- SPECIAL_CASE_PROCEDURES：PENDING；legal_basis 為空。已覆蓋：少年3-1、性侵害19、家暴18、跟騷4；未覆蓋：毒品32-1（檢察官主體）、組織犯罪11（僅檢舉人保密）。下一步：待具資格人員判定毒品與組織犯罪是否仍缺直接警察處理程序條文；若補足六類，再改為 PROVIDED。
- 所有來源 `event_date_applicability` 均為 NOT_VERIFIED（GAP-018），行為時法適用未判斷，不得對特定行為日宣稱版本適用。
- `PROVENANCE.json` 檔案雜湊與統計已由 §9.1 腳本全數驗證 PASS（GAP-004 缺口已由 §9.1 腳本補強，尚待 C# 測試納入）。
- `PoliceCoverageMap` C# 載入器不載入 additional_areas（GAP-003），POLICE_POWERS 不進入 C# 驗證與統計，法律 agent 不得改程式補救。
- 已知整合缺口不影響本輪 G0–G7 結論，但 GATE-01 法律層仍需獨立審查者判定。

## 下一步與交接

- 下一個最高優先且可執行的任務：PROGRESS.json 已由 Legal Skill Agent 更新（G02 PARTIAL、GATE-01 PARTIAL），確認 G0–G7 全部通過後，方可依 §14 接第二階段法律審查工作包（LR-01–LR-06）。
- 交接時要讀的檔案與指令：`legal-skill/knowledge/public/PROVENANCE.json`、`police_coverage_map.json`、`police_procedure_public_sources.json`；驗證指令見 LEGAL_AGENT_PLAN.md §9。
- 再次確認：未 commit、未 push、未外送私有資料。

未宣稱法律審查完成；法律結論 WITHHELD。
event_date_applicability 全部維持 NOT_VERIFIED。
