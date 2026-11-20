# 法律專責人員核對清單 — 條號待核回填

專案：`D:\工作用\judicial\Legal-Skills-Taiwan`
版本：2026-11-20（未發布）
核對日：___________________
核對人：___________________

## 一、作業說明

1. **已查核表**（下表「可直接引用」）：條號已經過逐條核對，技能中可直接引用，不須再標 `條號[待核]`。
2. **待核清單**（下表「待核回填」）：skill 中出現的條號與法規名，但尚未完成臺灣法內容核對。每一行必須由法律專責人員決定：
   - **「確認並填入已查核表」**：條號正確、內容對應臺灣現行法，可加入 `docs/TW-LAW-SOURCES.md` 已查核表。
   - **「保留 [待核]」**：暫不確定，維持 `條號[待核]`，不可當作確定候選輸出。
   - **「刪除/替換」**：條號錯誤、屬大陸法規或非現行法，從 skill 中移除或替換為正確臺灣條號。
3. 核對完成後，執行 `python tools/lint_tw.py` 與 `python tools/run_evals.py` 確認 38/38 通過、37/37 案例通過。

## 二、可直接引用（已查核表，無待核義務）

下表摘錄自 `docs/TW-LAW-SOURCES.md` 第一節（部分，共 194 筆）。核對時先確認待核條號是否已在此表內，若已在則僅需確認 skill 中沒有誤植 `[待核]`。

| 法規 | 條號 | 查核日 | 來源 |
|:--|:--|:--|:--|
| 民法 | 第19條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第72條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第88條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第125條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第148條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第154條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第170條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第171條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第172條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第179條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第184條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第185條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第186條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第188條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第190條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第195條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第197條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第216條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第217條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第225條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第230條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第252條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第272條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第273條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第274條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第311條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第421條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第1140條 | 2026-11-16 | law.moj.gov.tw |
| 民法 | 第1145條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第15條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第67條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第277條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第279條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第344條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第345條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第440條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第466-1條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第487條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第500條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第516條 | 2026-11-16 | law.moj.gov.tw |
| 民事訴訟法 | 第77-13條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第154條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第155條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第156條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第157條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第158條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第159條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第160條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第161條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第161-1條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第161-2條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第253-1條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第349條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第406條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第449條 | 2026-11-16 | law.moj.gov.tw |
| 刑事訴訟法 | 第455-2條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第25條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第27條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第28條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第38-1條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第41條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第47條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第57條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第62條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第74條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第80條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第87條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第99條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第320條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第321條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第328條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第329條 | 2026-11-16 | law.moj.gov.tw |
| 刑法 | 第339條 | 2026-11-16 | law.moj.gov.tw |
| 行政罰法 | 第27條 | 2026-11-16 | law.moj.gov.tw |
| 行政程序法 | 第7條 | 2026-11-16 | law.moj.gov.tw |
| 個人資料保護法 | 第6條 | 2026-11-16 | law.moj.gov.tw |
| 個人資料保護法 | 第8條 | 2026-11-16 | law.moj.gov.tw |
| 個人資料保護法 | 第15條 | 2026-11-16 | law.moj.gov.tw |
| 個人資料保護法 | 第19條 | 2026-11-16 | law.moj.gov.tw |
| 營業秘密法 | 第2條 | 2026-11-16 | law.moj.gov.tw |
| 法院組織法 | 第57條之1 | 2026-11-16 | judicial.gov.tw |
| 憲法訴訟法 | 全法 | 2026-11-16 | judicial.gov.tw |
| 勞動事件法 | 全法 | 2026-11-16 | judicial.gov.tw |

> 完整 194 筆（含 54 個條號區間）請見 `docs/TW-LAW-SOURCES.md` 第一節。

## 三、待核回填清單（待法律專責人員逐條決定）

以下條號與法規名出現在 skill 中，標記 `條號[待核]` 或 `條號範圍[待核]`，尚未完成臺灣法核對。共約 110 項。

| 法規 | 條號 | 出現在哪些 skill | 核對決定（□ 確認填入 / □ 保留 [待核] / □ 刪除替換） | 備註 |
|:--|:--|:--|:--|:--|



| 個人資料保護法 | 第13條 | internal-compliance-risk-identification, legal-document-summarization | □□□ | |
| 個人資料保護法 | 第17條 | internal-compliance-risk-identification | □□□ | |
| 個人資料保護法 | 第21條 | internal-compliance-risk-identification | □□□ | |
| 個人資料保護法 | 第23條 | internal-compliance-risk-identification | □□□ | |
| 個人資料保護法 | 第31條 | internal-compliance-risk-identification | □□□ | |
| 個人資料保護法 | 第41-50條 | internal-compliance-risk-identification | □□□ | |

| 個人資料保護法 | 第8條 | multi-document-summarization | □□□ | |
| 公司法 | 第57條 | argument-strength-evaluation | □□□ | |
| 公平交易法 | 第12條 | legal-document-summarization | □□□ | |
| 公平交易法 | 第2條 | legal-document-summarization, multi-document-summarization | □□□ | |
| 公平交易法 | 第7條 | internal-compliance-risk-identification | □□□ | |
| 公平交易法 | 第9條 | legal-interpretation-argument | □□□ | |
| 公平交易法 | 第九條 | argument-chain-construction | □□□ | |
| 刑事訴訟法 | 第154-161條之2 | conflict-resolution | □□□ | |
| 刑法 | 第25-27條 | judgment-document-generation, legal-judgment-prediction | □□□ | |
| 刑法 | 第264條 | judgment-document-generation, legal-judgment-prediction | □□□ | |
| 刑法 | 第33-36條 | formal-legal-consequence | □□□ | |
| 刑法 | 第50-55條 | formal-legal-consequence | □□□ | |
| 刑法 | 第59條 | formal-legal-consequence | □□□ | |
| 刑法 | 第74條 | formal-legal-consequence | □□□ | |
| 刑法 | 第二百六十六條 | legal-judgment-prediction | □□□ | |
| 勞動基準法 | 第10條 | structured-element-extraction | □□□ | |
| 勞動基準法 | 第16-17條 | evidence-argument-chain | □□□ | |
| 勞動基準法 | 第30條 | structured-element-extraction | □□□ | |
| 勞動基準法 | 第36-50條 | structured-element-extraction | □□□ | |
| 勞動基準法 | 第43條 | argument-strength-evaluation | □□□ | |
| 勞動基準法 | 第7條 | structured-element-extraction | □□□ | |
| 勞動基準法 | 第9-1條 | argument-chain-construction | □□□ | |
| 勞動基準法 | 第二十三條 | argument-chain-construction | □□□ | |
| 勞動基準法 | 第二十四條 | argument-chain-construction | □□□ | |

| 建築法 | 第26條 | conflict-resolution | □□□ | |
| 政府採購法 | 第1條 | conflict-resolution | □□□ | |
| 政府採購法 | 第24條 | conflict-resolution | □□□ | |
| 民事訴訟法 | 第130條 | legal-document-summarization | □□□ | |
| 民事訴訟法 | 第222條 | evidence-argument-chain | □□□ | |
| 民事訴訟法 | 第277-282條 | conflict-resolution | □□□ | |
| 民事訴訟法 | 第279-280條 | evidence-argument-chain | □□□ | |
| 民事訴訟法 | 第29條 | legal-document-summarization, structured-element-extraction | □□□ | |
| 民事訴訟法 | 第344-346條 | evidence-argument-chain | □□□ | |
| 民事訴訟法 | 第67條 | evidence-argument-chain | □□□ | |
| 民事訴訟法證據章 | 第45條 | evidence-argument-chain | □□□ | |
| 民事訴訟法證據章及最高法院相關裁判 | 第51條 | conflict-resolution | □□□ | |
| 民法 | 第1030-1條 | evidence-argument-chain | □□□ | |
| 民法 | 第1122條 | analogical-reasoning | □□□ | |
| 民法 | 第1165條 | counterfactual-reasoning, evidence-argument-chain, structured-element-extraction | □□□ | |
| 民法 | 第1169條 | systematic-interpretation | □□□ | |
| 民法 | 第1173條 | structured-element-extraction | □□□ | |
| 民法 | 第1174-1177條 | structured-element-extraction | □□□ | |
| 民法 | 第1175條 | structured-element-extraction | □□□ | |
| 民法 | 第1179條 | formal-legal-consequence, structured-element-extraction | □□□ | |
| 民法 | 第1183條 | structured-element-extraction | □□□ | |
| 民法 | 第1203條 | evidence-argument-chain | □□□ | |
| 民法 | 第1207條 | conflict-resolution | □□□ | |
| 民法 | 第1213條 | formal-legal-consequence | □□□ | |
| 民法 | 第123條 | legal-terminology | □□□ | |

| 民法 | 第127條 | analogical-reasoning | □□□ | |
| 民法 | 第143條 | structured-element-extraction | □□□ | |
| 民法 | 第153條 | conflict-resolution, structured-element-extraction | □□□ | |
| 民法 | 第154條 | legal-terminology | □□□ | |
| 民法 | 第157條 | conflict-resolution, formal-legal-consequence | □□□ | |
| 民法 | 第180條 | legal-terminology, structured-element-extraction | □□□ | |
| 民法 | 第184-195條 | formal-legal-consequence | □□□ | |
| 民法 | 第188條 | legal-terminology | □□□ | |
| 民法 | 第192-193條 | formal-legal-consequence | □□□ | |
| 民法 | 第225-233條 | dispute-and-performance-risk, formal-legal-consequence, structured-element-extraction | □□□ | |
| 民法 | 第240條 | legal-terminology | □□□ | |
| 民法 | 第242-244條 | dispute-and-performance-risk, legal-terminology | □□□ | |
| 民法 | 第272-274條 | legal-terminology | □□□ | |
| 民法 | 第345-397條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第345條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第421-463條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第458條 | legal-concept-comprehension | □□□ | |
| 民法 | 第474-481條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第490-514條 | dispute-and-performance-risk, structured-element-extraction | □□□ | |
| 民法 | 第492-495條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第497條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第500條 | counterfactual-reasoning | □□□ | |
| 民法 | 第509條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第510條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第511條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第528條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第533條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第543條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第553-564條 | legal-terminology | □□□ | |
| 民法 | 第557條 | legal-terminology | □□□ | |
| 民法 | 第563條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第566條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第576-588條 | legal-terminology | □□□ | |
| 民法 | 第577條 | conflict-resolution, evidence-argument-chain, structured-element-extraction | □□□ | |
| 民法 | 第57條 | legal-terminology | □□□ | |
| 民法 | 第580條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第582條 | legal-element-extraction | □□□ | |
| 民法 | 第584條 | counterfactual-reasoning, dispute-and-performance-risk | □□□ | |
| 民法 | 第585條 | dispute-and-performance-risk, legal-concept-comprehension, legal-terminology, strategic-risk-prioritization | □□□ | |
| 民法 | 第587條 | legal-terminology | □□□ | |
| 民法 | 第588條 | formal-legal-consequence | □□□ | |
| 民法 | 第590條 | structured-element-extraction | □□□ | |
| 民法 | 第591條 | counterfactual-reasoning | □□□ | |
| 民法 | 第61條 | legal-terminology | □□□ | |
| 民法 | 第621條 | strategic-risk-prioritization | □□□ | |
| 民法 | 第667-699條 | evidence-argument-chain | □□□ | |
| 民法 | 第674條 | evidence-argument-chain | □□□ | |
| 民法 | 第675條 | evidence-argument-chain, legal-element-extraction | □□□ | |
| 民法 | 第680條 | legal-terminology | □□□ | |

| 民法 | 第71-98條 | dispute-and-performance-risk, legal-terminology | □□□ | |
| 民法 | 第710-718條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第712條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第715條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第734條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第739-756條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第851條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第853條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第859條 | dispute-and-performance-risk | □□□ | |
| 民法 | 第985條 | legal-concept-comprehension | □□□ | |
| 民法 | 第987條 | legal-concept-comprehension | □□□ | |
| 民法 | 第五百七十七條 | argument-chain-construction | □□□ | |
| 民法 | 第五百九十條 | legal-terminology | □□□ | |
| 民法 | 第五百八十七條 | legal-terminology | □□□ | |
| 民法 | 第五百八十五條 | argument-chain-construction | □□□ | |
| 民法 | 第四百六十九條 | argument-chain-construction | □□□ | |
| 海關法 | 第11條 | legal-risk-assessment | □□□ | |
| 消費者保護法 | 第40條 | conflict-resolution | □□□ | |
| 消費者保護法 | 第55條 | legal-element-extraction | □□□ | |
| 消費者保護法 | 第7-10條 | counterfactual-reasoning, formal-legal-consequence | □□□ | |
| 消費者保護法 | 第8條 | conflict-resolution | □□□ | |
| 稅捐稽徵法 | 第41-46條 | formal-legal-consequence | □□□ | |
| 空氣污染防制法 | 第46條 | legal-risk-assessment | □□□ | |
| 空氣污染防制法 | 第99條 | legal-risk-assessment | □□□ | |
| 著作權法 | 第19條 | dispute-and-performance-risk | □□□ | |
| 著作權法 | 第1條 | analogical-reasoning | □□□ | |
| 著作權法 | 第3條 | analogical-reasoning | □□□ | |
| 行政罰法 | 第1-3條 | formal-legal-consequence | □□□ | |
| 行政罰法 | 第18條 | formal-legal-consequence | □□□ | |
| 行政罰法 | 第1條 | formal-legal-consequence | □□□ | |
| 行政罰法 | 第33條 | legal-concept-comprehension | □□□ | |
| 行政罰法 | 第9條 | legal-interpretation-argument | □□□ | |
| 行政訴訟法 | 第133-137條 | conflict-resolution | □□□ | |
| 行政訴訟法 | 第25條 | legal-interpretation-argument | □□□ | |
| 行政訴訟法 | 第70條 | legal-interpretation-argument, structured-element-extraction | □□□ | |
| 道路交通管理處罰條例 | 第22條 | structured-element-extraction | □□□ | |
| 醫療法 | 第82條 | counterfactual-reasoning, formal-legal-consequence | □□□ | |

## 四、核對完成後的驗收指令

```bash
cd D:\工作用\judicial\Legal-Skills-Taiwan
python tools/lint_tw.py              # 須 38/38 通過，exit 0
python tools/run_evals.py          # 須 37/37 案例通過
```

## 五、簽核

法律專責人員簽名：___________________  日期：___________________
專案負責人簽名：___________________  日期：___________________
