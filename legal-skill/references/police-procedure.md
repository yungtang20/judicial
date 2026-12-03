# 臺灣警察程序審查邊界

按「目前身分、可能轉換、權利表達、下一步人工核對」記錄。下表是合成研究查證清單，不能代替值勤單位核定流程。

| 情境 | 查證與暫停條件 |
|---|---|
| 犯罪嫌疑人 | 核對[刑事訴訟法第 95 條](https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010001&flno=95)與[第 100 條之 2](https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010001&flno=100-2)。先由人工核對犯罪嫌疑及罪名、緘默、辯護人及適用法扶、請求調查有利證據等告知事項。罪名變更時核對再告知。遇疑似拒答、緘默、請求律師或停止，程式保守暫停且不作為事證，不自行判斷任何例外或同意續行。 |
| 詢問方式、紀錄與時間 | 依[第 96、98、100 條之 1 至之 3](https://law.moj.gov.tw/LawClass/LawAll.aspx?pcode=C0010001)查辯明機會、有利事證、不正方法、錄音錄影及夜間限制。若涉及錄音錄影保管或例外，另查授權規範與核定流程，不由程式判定。第 154、156 條是無罪推定、證據及自白等審查依據；不能用緘默填補證明不足。 |
| 證人 | 依[第 196 條之 1](https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010001&flno=196-1)查通知與準用範圍，包括適用的拒絕證言規定。不能因原稱證人就忽略可能成為嫌疑人；身分變化或不明即停止自動問答，請人工重新確認。 |
| 被害人或報案人 | 區分報案、告訴與證言；[第 242 條](https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010001&flno=242)是告訴或告發途徑的起點，不是每件報案都已合法提起告訴。受理查詢參照[警政署公開說明](https://www.npa.gov.tw/ch/app/faq/view?id=2144&module=faq&serno=A1083925)。不得代填姓名或識別碼至查詢服務。 |

官方表單請查[警政署權利告知書專區](https://www.npa.gov.tw/ch/app/data/list?module=wg203&id=18151)及單位核定版本。研究 DOCX 不沿用正式表單，不自動完成告知，不執行程序例外。未驗證轄區、內部作業規程與機關授權前，不得部署至勤務。

## 離線檢查合成受理狀態

將下列狀態存成 UTF-8 JSON，執行 `legal-skills-taiwan police-review intake.json`。不得加入姓名、聯絡資訊、案情、附件或任何真實案件內容。

```json
{"intake":"REPORT","criminal_suspicion":"UNKNOWN","role":"VICTIM","role_change_pending":"NO","rights_expression":"NO","voluntary_material_received":"YES"}
```

`intake` 可為 `REPORT`、`COMPLAINT`、`DENUNCIATION` 或 `UNKNOWN`；`intake_form` 可為 `ORAL`、`WRITTEN` 或 `UNKNOWN`；`role` 可為 `SUSPECT`、`WITNESS`、`VICTIM`、`REPORTER` 或 `UNKNOWN`。其餘欄位只接受 `YES`、`NO`、`UNKNOWN`，另含 `complaint_required` 及 `victim_protection_scope`。省略一律為 `UNKNOWN`，不是 `NO`；輸入值是供檢查的分類假設，不是法律判斷。

- 一般報案不視為合法告訴；[刑事訴訟法第 242 條](https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010001&flno=242)提供告訴／告發的形式及筆錄查核。已有犯罪嫌疑時，依[第 230、231 條](https://law.moj.gov.tw/LawClass/LawAll.aspx?pcode=C0010001)分辨身分及報告對象；這不是自動移送，也不選轄區。
- 待確認是否告訴乃論時，不能從來件標記為「告訴」跳過定性。有告訴或已知需告訴，另依[第 232 至 236 條之 1](https://law.moj.gov.tw/LawClass/LawAll.aspx?pcode=C0010001)查告訴權人、特例、代行與委任。輸入假設為告訴乃論時另提示[第 237 條](https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010001&flno=237)：應逐一核對得為告訴者何時知悉犯人，不能一律從事件或報案日計；一人遲誤不直接影響其他人。要件拆解、公開判決逐字引文、歷審排除與證據缺口見[告訴程序要件與公開案例實證](complaint-procedure.md)。程式不接收日期、不計算期間、不判定告訴合法。
- 被害人保護先核對[《犯罪被害人權益保障法》第 3、12 條](https://law.moj.gov.tw/LawClass/LawAll.aspx?pcode=I0050005)對象及告知義務，不能以「報案人」或「被害人」身分直接推定受該法所有給付保障。
- 自願交付材料只列人工清冊檢查：核對取得來源、時間、原件／複本、完整性與交接紀錄。不推定合法取證或證據能力，也不當成扣押。內部保管程序與正式勤務仍未驗證。

結果的 `source_ids` 可用 `law-lookup` 取得快照原文。`PAUSE_INTERVIEW` 不產生新問題，也不代為告知、完結或判定程序例外。
