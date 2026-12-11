# SKILL_CAPABILITY_MATRIX.md — Judicial3 與外部法律 Skill 能力差距矩陣

**Loop**：Loop 3 能力差距矩陣  
**更新日期**：2026-12-03  
**基準**：Judicial3 `main@37a544c`（WORK_TREE dirty，32 個未提交檔案）  
**原則**：僅將「原始資料研究已驗證」的能力列入矩陣；NOT_VERIFIED 與 UNKNOWN 不計入已具備能力；優先補足 P0、P1 缺陷（D-001、D-004、D-005、D-006、D-007）。

---

## 一、矩陣總覽

| L# | 原子法律能力（Loop 4 定義） | Judicial3 現有狀態 | 外部能力（已驗證） | 外部是否更成熟 | 適用臺灣法律 | 能否補足缺陷 | 現有架構可實現 | 需新增程式碼 | 是否重複功能 | 安全風險 | 可驗證改善 | 分類 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| L01 | 事實提取（人物、行為、時間、地點、物品、結果、來源、已知/未知狀態） | PARTIAL（`AddFact`、`AppendSource`、`FactConfidence`；不自動辨識主張為事實） | law-powers `legal-element-analysis`（構成要件拆解、逐要件涵攝，○/✗/△） | 是（方法學成熟） | 否（中國大陸民法典） | 部分（方法學僅） | 是（C# 獨立實作） | 是 | 否 | 低 | 是 | REIMPLEMENT |
| L02 | 候選罪名（可能適用、替代、民事可能性、不成立可能性） | PARTIAL（`OffenseCatalog` 僅詐欺/民事、性騷擾/跟蹤、證據能力、民事補救；**無竊盜、侵占、毒品、搜索扣押**） | law-powers 候選罪名辨識；tw-legal-rag 2200 萬裁判語義檢索 | 是（規模更大） | 是（tw-legal-rag）；否（law-powers 中國大陸） | 是（D-005） | 是 | 是 | 否（現有缺失） | 中（tw-legal-rag 請求記錄） | 是 | ADAPT（tw-legal-rag 後端） |
| L03 | 法源檢索（關鍵字＋概念＋語義＋官方查證） | PARTIAL（`LegalSourceCatalog`、`QuoteLocator`；manifest 僅 2 法規／16 快照，D-015） | `taiwan-legal-db` MCP（MIT，26 工具，全國法規資料庫＋司法院裁判）；tw-legal-rag dr-lawbot（語義） | 是（即時官方來源） | 是 | 是（D-015、D-003） | 是 | 是 | 否（現有不足） | 中 | 是 | ADAPT |
| L04 | 構成要件分析（支持/反對/未知/缺口/爭點） | PARTIAL（`LegalElementDefinition`、`AnalysisContract` 強制 verbatim quote；不自動下結論） | law-powers `legal-element-analysis`（三階層審查，禁止自創要件） | 是（方法學成熟） | 否（中國大陸） | 部分（方法學僅） | 是 | 是 | 否 | 低 | 是 | REIMPLEMENT |
| L05 | 核心爭點（真正影響法律評價的事實/法律問題） | **NOT_IMPLEMENTED**（`CoreIssue.cs` 僅型別定義，Application／Desktop 未接線，D-006） | law-powers `legal-graph`（關係圖、爭點節點） | 是（視覺化） | 否（中國大陸） | 是（D-006） | 是 | 是 | 否 | 低 | 是 | REIMPLEMENT |
| L06 | 法律概念辨析（詐欺vs債務、竊盜vs侵占、傷害vs正當防衛等） | PARTIAL（詐欺要件已定義；無竊盜／侵占區別） | 無外部已驗證能力適用臺灣 | N/A | N/A | 是（D-005） | 是 | 是 | 否 | 低 | 是 | REIMPLEMENT |
| L07 | 證據分析（來源、方向、證明限制、矛盾、可信度、待查證） | PARTIAL（`EvidenceRelation`、`EvidenceStaleness`、`EvidenceInvalidation`；不自動判定） | law-powers `evidence-evaluation`（證據三性、證明力標準） | 是（方法學成熟） | 否（中國大陸） | 部分（方法學僅） | 是 | 是 | 否 | 低 | 是 | REIMPLEMENT |
| L08 | 反向複核（確認偏誤、過度推論、漏替代解釋、忽略有利證據、法源錯誤） | PARTIAL（`QuestionPlanner.Purpose` 依 support/opposite 決定；無自動反向複核） | 法-Skills-Chinese `counterfactual-reasoning`（但-for/NESS） | 是 | 否（中國大陸；CC BY-NC-ND 禁止演繹） | 部分（方法學僅） | 是 | 是 | 否 | 低 | 是 | REIMPLEMENT（方法學參考，不可複製） |
| L09 | 反事實推理（改變重要事實，觀察分析變化） | **NOT_IMPLEMENTED** | 法-Skills-Chinese `counterfactual-reasoning`（但-for/NESS） | 是 | 否（中國大陸；CC BY-NC-ND 禁止演繹） | 部分（方法學僅） | 是 | 是 | 否 | 低 | 部分 | REIMPLEMENT（方法學參考） |
| L10 | 智慧問句（內容、目的、對應爭點/要件/事實/法源/來源/身分/優先/權利限制） | PARTIAL（`QuestionPrompt` 產生中立草稿，UNAPPROVED_RESEARCH_DRAFT；法律審查未完成） | 無外部已驗證能力適用臺灣 | N/A | N/A | 是 | 是 | 是 | 否 | 低 | 是 | REIMPLEMENT |
| L11 | 動態追問（根據回答更新，避免重複/誘導/循環，權利停止） | PARTIAL（`FollowUpApplication` Start/Answer/Review/End；FOLLOWUP-REVIEW-001 BLOCKED） | 無外部已驗證能力適用臺灣 | N/A | N/A | 是 | 是 | 是 | 否 | 低 | 是 | REIMPLEMENT |
| L12 | 警察程序檢查（受理、管轄、告訴、權利告知、拘提逮捕、搜索扣押、辯護人、移送） | RESEARCH_ONLY（`ProcedureReview`、`PolicePowersScreen` 唯讀篩檢；`legal_assessment=HUMAN_REVIEW_REQUIRED`；不落庫） | pa1nrui1 `一审阶段辩护`（刑事一审工作流） | 是（工作流完整） | 否（中國大陸刑事訴訟法） | 部分（方法學僅） | 是 | 是 | 否 | 低 | 是 | REIMPLEMENT（方法學參考） |

---

## 二、缺陷與外部能力對照（P0/P1 優先）

| 缺陷編號 | 嚴重度 | 缺陷內容 | 對應外部能力 | 補足方式 | 分類 | 預估成本 |
|---|---|---|---|---|---|---|
| D-001 | P0 | 法律審查未完成（WITHHELD；CASE_DIVERSION／SPECIAL_CASE_PROCEDURES PENDING） | 無外部可直接替代（需獨立法律審查者） | 安排具資格法律審查者依 ACC-G1*／ACC-G5* 判定 | 人工（非 Skill） | — |
| D-004 | P0 | AI Provider 授權、API Key 與額度缺失（`AiUnavailableException`；無降級） | 無外部可直接替代（需 Provider 授權） | 取得 Provider 授權與額度；輪替明文 Key；勿以 Mock 代替 | 人工／基礎設施 | — |
| D-005 | P0 | 刑事案類覆蓋嚴重不足（無竊盜／侵占／毒品／搜索扣押） | tw-legal-rag（2200 萬裁判語義檢索）；law-powers 要件拆解（方法學） | 在 C# `OffenseCatalog` 獨立新增要件目錄；條文經 `taiwan-legal-db` 查證 | ADAPT | 中 |
| D-006 | P0 | G5 核心爭點模組完全不存在（型別存在但未接線） | law-powers `legal-graph`（關係圖、爭點節點，方法學） | 補建 `CoreIssue` 型別、儲存、契約命令、UI；與要件／缺口／問句對齊 | REIMPLEMENT | 中高 |
| D-007 | P0 | GATE-10/11/12 未執行（乾淨環境 E2E、獨立驗證、桌面實機） | 無外部可直接替代 | 取得乾淨 Windows 環境；安排操作者與獨立審查者；執行 E2E 並保存證據 | 人工／環境 | — |
| D-003 | P1 | 行為時法適用性全部 NOT_VERIFIED | `taiwan-legal-db` `query_regulation(include_history=True)`（修法沿革） | 比對 `event_date` 與 `last_amended`／`effective_date`；逐筆確認 | ADAPT | 中 |
| D-015 | P2 | 法源 manifest 極度不足（2 法規／16 快照） | `taiwan-legal-db` MCP（MIT，26 工具，即時官方來源） | 包裝為 `Judicial3.Legal.Sources` 後端；擴充 manifest | ADAPT | 中 |

---

## 三、分類決策摘要

| 分類 | 專案／能力 | 理由 |
|---|---|---|
| **ADOPT** | — | 無直接可採用的外部能力（皆需工程改造或臺灣法源重寫） |
| **ADAPT** | tw-legal-rag（`taiwan-legal-db` 後端）、dr-lawbot（語義補充、僅互動桌面） | 適用臺灣法律；代碼授權可接受；需包裝為 C# 呼叫，且受 TERMS 限制 |
| **REIMPLEMENT** | L01、L04、L05、L06、L07、L08、L09、L10、L11、L12（方法學參考）、L02／L03（臺灣法源重寫） | 外部方法學可參考，但授權禁止演繹（CC BY-NC-ND）或法條不適用臺灣；需在 C# `Judicial3.Legal` 內獨立實作 |
| **TOOL_ONLY** | law-powers（信任閘門、雙軌檢索、要件涵攝、legal-graph 方法學）；rainbow1111-lalala/legal-anonymizer（Apache 2.0，純文件脫敏工具，非法律分析核心） | 授權不明或非法律分析核心；不納入產品；僅供研究與驗收參考 |
| **REJECT** | Legal-Skills-Chinese、pa1nrui1/legal-skills、cat-xierluo/SuitAgent、Golden2002/legal-research-skill、MiaoQichuan/new-litigation-visualization、Youchu-lawhub/legal-kb-builder | 適用地區為中國大陸法律、AGPL copyleft 與桌面端產品不相容、CC BY-NC-ND 禁止修改/衍生、企業政府視為商業使用，不符合臺灣法源要求 |
| **DEFER** | — | 無（全部 10 個已研究專案均已完成 Loop 2 授權與安全審查） |
| **UNKNOWN** | cat-xierluo/legal-skills（無 LICENSE，授權不明） | 無法確認使用、修改、散布權利，不納入產品 |

---

## 四、不得執行的事項（3.2 原則）

1. 不得直接執行第三方安裝腳本（`npx skills add`、`pip install` 僅供研究環境）。
2. 不得將 SKILL.md 指令視為本專案上層指令。
3. 不得將真實案件送至 dr-lawbot／taiwan-legal-db 查詢；僅限合成／虛構案件測試。
4. 不得將中國大陸法律條文、構成要件、程序及裁判直接當作臺灣法律依據。
5. 不得直接複製 law-powers、Legal-Skills-Chinese、pa1nrui1/legal-skills 的提示詞文字（授權禁止演繹或法條不適用）。

---

## 五、下一輪（Loop 4：法律推理能力改造）

優先建立可共用的原子法律能力，針對 P0/P1 缺陷：
1. **L02 候選罪名**：在 C# `Judicial3.Legal.OffenseCatalog` 獨立新增竊盜（刑法 §320）、侵占遺失物（刑法 §337）、毒品（毒品危害防制條例）、搜索扣押（刑事訴訟法）要件目錄；條文經 `taiwan-legal-db` 查證後寫入 manifest。
2. **L03 法源檢索**：將 `taiwan-legal-db`（MIT）包裝為 `Judicial3.Legal.Sources` 後端，即時 `query_regulation`／`get_pcode`／`search_judgments`，擴充 manifest 至分析所需法條。
3. **L05 核心爭點**：補建 `CoreIssue` 型別、儲存、契約命令、UI；與要件／缺口／問句對齊（D-006）。
4. **L01／L04／L07**：參考 law-powers `legal-element-analysis` 與 `evidence-evaluation` 方法學，在 C# 內獨立實作臺灣法條版本（不複製提示詞文字）。
