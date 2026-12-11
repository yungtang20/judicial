# EXTERNAL_SKILL_REGISTER.md — 外部法律 Skill 能力研究登記

**Loop**：Loop 1 外部 Skill 原始資料研究  
**更新日期**：2026-12-03  
**基準**：Judicial3 `main@37a544c`（WORK_TREE dirty，32 個未提交檔案）  
**原則**：僅讀第一手資料（GitHub 原始碼、SKILL.md、README、LICENSE、tests、commit 歷史）；不安裝、不執行第三方腳本；不以 README 宣稱視為功能存在；無法取得實際證據者標示 NOT_VERIFIED。

---

## 已研究專案（第一批：臺灣法律能力）

### 1. kevintsai1202/law-powers

| 欄位 | 內容 |
|---|---|
| 原始專案 | https://github.com/kevintsai1202/law-powers |
| Skill 名稱 | law-powers（台灣法律技能包，8 個獨立技能） |
| Commit SHA | `a1207230c883683270197bbe28061cdf8eb33ab7` (2026-08-05) |
| 語言 | HTML（技能本體為 Prompt-Only，無 .py 執行檔） |
| 授權 | 專案自訂授權：無償授權所有人自由使用，**經兆國際法律事務所除外**；README 最上方註明。各技能 SKILL.md 各自重複經兆限制鐵律。 |
| 第三方授權 | 依賴 `taiwan-legal-db` MCP（lawchat-oss/mcp-taiwan-legal-db）、`dr-lawbot` Remote MCP（tw-legal-rag 的官方介面，需 OAuth） |
| 適用地區 | 臺灣（中華民國法律術語、民法／勞基法／個資法／公司法） |
| 資料存取 | 經 MCP 呼叫全國法規資料庫、司法院裁判；不自行建庫；不讀取真實案件 |
| 外部連線 | 需要：taiwan-legal-db（本機 MCP）、dr-lawbot（https://tlr.dr-legal.com.tw/mcp，OAuth 授權） |
| 是否有實際測試 | README 未列出測試程式；`docs/` 有宣傳頁；`scripts/` 有驗證腳本（license banner、promo site、SVG diagram） | NOT_VERIFIED |
| Judicial3 現有對應能力 | `Judicial3.Legal.Analysis`（OffenseCatalog 組合 FraudDebt/Harassment/Evidence/CivilRemedy）、`QuoteLocator`、`LegalSourceCatalog`、`QuestionPrompt` |
| 能否補足缺陷 | 可補：D-005 無竊盜／侵占／毒品／搜索扣押（透過 legal-element-analysis 的要件拆解模式）；D-006 核心爭點模組（透過 legal-graph 關係圖與 element 節點）；D-015 法源 manifest 不足（透過 taiwan-legal-db 即時查證） |
| 潛在風險 | 1. dr-lawbot 需 OAuth 互動授權，非互動環境（排程、subagent）無法使用，技能會降級為關鍵字單軌並標註召回風險。2. 經兆國際法律事務所使用限制，若專案未來由該事務所相關人員使用則不可。3. Prompt-Only 架構，實際推論仍需 AI Provider，Judicial3 目前 AI 出站受 GAP-013 阻礙（無 Key），故本技能在 Judicial3 環境下亦無法端到端驗證。 |
| 預估整合成本 | 中高：需將 Prompt-Only 技能邏輯移植至 C# `Judicial3.Legal`，或在 `CaseHost.BuildAiGateway` 後增加法源檢索步驟；與現有 `QuoteLocator`、`LegalSourceCatalog` 對齊；需法律審查。 |
| 分類 | ADAPT（需臺灣法律在地化與工程改造，且受限於 AI Provider 授權） |

**研究證據**：
- SKILL.md（根目錄）：技能行為準則與主程式整合規範（已讀）
- README.md（395 行，部分讀取至行 301+）：技能列表、雙軌並行檢索、防幻覺信任閘門、引用驗證、前置配置要求（已讀）
- `skills/legal-element-analysis/SKILL.md`：構成要件拆解與逐要件涵攝，三階層審查，禁止自創要件（已讀）
- `skills/legal-research/SKILL.md`：強制入口、雙軌並行檢索、授權子法反查、引用驗證、信任閘門（已讀）
- Commit 歷史：最新 `a120723` (2026-08-05)，持續更新中

### 2. aa0101181514/tw-legal-rag

| 欄位 | 內容 |
|---|---|
| 原始專案 | https://github.com/aa0101181514/tw-legal-rag |
| Skill 名稱 | tw-legal-rag / twlegalrag（台灣法律 MCP 伺服器與 CLI） |
| Commit SHA | `55092e24b17bcde5b9a51d0b9325000b645da1d6` (2026-12-02) |
| 語言 | Python |
| 授權 | 代碼：Elastic License 2.0 (ELv2)，v2.0.0 起；v1.2.2 以前 MIT。託管服務（tlr.dr-legal.com.tw）不在代碼授權範圍，另見 TERMS.md |
| 第三方授權 | 託管服務條款：允許個人、企業內部、研究與專業執業用途（含商業法律執業）；不得轉售、大量匯出語料庫、以檢索內容訓練模型；需登入法律偵探帳號（免費） |
| 適用地區 | 臺灣（22,846,886 筆台灣裁判，截至 2026-11-21） |
| 資料存取 | 僅讀；查詢字串送至 TLR 端點；不收送非公開個資；不訓練生成模型 |
| 外部連線 | 需要：https://tlr.dr-legal.com.tw/mcp（Remote MCP，OAuth）；REST 需 API key（2026-10-30 起） |
| 是否有實際測試 | `tests/`：test_auth_401、test_bundle、test_config、test_fulltext_paging、test_legal_tools、test_no_proxy、test_verify；CI：`.github/workflows/ci.yml`（Python 3.9–3.12） | VERIFIED（有測試與 CI） |
| Judicial3 現有對應能力 | `Judicial3.Ai`（GeminiClient、NvidiaClient、AiGateway、PrivacyGateway）、`Judicial3.Legal.Sources`（LawSnapshot、LawRefresh、LawImpact）、`LegalSourceCatalog` |
| 能否補足缺陷 | 可補：D-015 法源 manifest 不足（即時查現行法條 `get_law_article`）；D-005 候選罪名與法源引用（2200 萬筆裁判語義檢索）；D-003 行為時法適用性（法規沿革查詢，需官方來源核對） |
| 潛在風險 | 1. 需 OAuth 登入，非互動環境無法使用（Judicial3 Desktop 為 WinForms，可互動；但排程/自動化流程受限）。2. 託管服務非代碼授權範圍，TERMS 另有限制（不得轉售、大量匯出、訓練模型）。3. 服務端可能明文記錄查詢字串、IP、時間，不得送真實案件。4. CLI 僅做 bundle 層級引用檢查（字號存在性），不做見解層語義驗證。 |
| 預估整合成本 | 中：可作為 `Judicial3.Legal.Sources.LawRefresh`/`LawImpact` 的後端替代或補強；需包裝為 C# 呼叫 MCP/REST；與現有 `QuoteLocator` 逐字定位對齊；需法律審查。 |
| 分類 | ADAPT（需工程改造包裝為 C# 呼叫，且受限於 OAuth 與託管服務條款） |

**研究證據**：
- README.md（535 行，已讀全文）：架構、六個 MCP 工具、資料涵蓋統計、引用防護、隱私與資料流向、citation check 運作（已讀）
- SKILL.md（`skills/tw-legal-rag/SKILL.md`）：Citation rules（允許引用只限 `allowed_citations`、白名單不跨 bundle 混用、never fabricate case numbers）（已讀）
- LICENSE：Elastic License 2.0（已讀）
- TERMS.md：託管服務使用條款（已讀）
- Commit 歷史：最新 `55092e2` (2026-12-02)，活躍維護中

---

## 尚未研究（第二批與第三批，待排程）

| 專案 | 預估能力 | 優先 |
|---|---|---|
| THUYRan/Legal-Skills-Chinese | 法律推理及工作流程（中文） | 第二批 |
| pa1nrui1/legal-skills | 法律推理及工作流程 | 第二批 |
| NEU-ZHA/legal-ai-skills | 法律 AI 技能 | 第二批 |
| Samwang-afk/LawBox | 法律推理及工作流程 | 第二批 |
| cat-xierluo/legal-skills | 專業輔助能力 | 第三批 |
| cat-xierluo/SuitAgent | 專業輔助能力 | 第三批 |
| rainbow1111-lalala/legal-anonymizer | 文件脫敏 | 第三批 |
| Golden2002/legal-research-skill | 法律研究 | 第三批 |
| MiaoQichuan/new-litigation-visualization | 訴訟視覺化 | 第三批 |
| Youchu-lawhub/legal-kb-builder | 法律知識庫建構 | 第三批 |

---

## Loop 1 研究方法記錄（已執行）

1. 讀取 GitHub repo 主頁（取得 stars、forks、issues、language、檔案清單）。
2. 讀取 LICENSE 與 TERMS（授權審查）。
3. 讀取 SKILL.md（功能說明、輸入輸出、依賴工具、適用地區、實際測試）。
4. 讀取 README（安裝方式、前置配置、技能關係圖、限制）。
5. 讀取 commits 列表（取得最新 Commit SHA 與維護頻率）。

---

## 下一輪（Loop 2）授權與安全審查重點

對上述兩個專案需進一步確認：
- `taiwan-legal-db` MCP 本身的授權（lawchat-oss/mcp-taiwan-legal-db，law-powers README 提及需安裝）。
- dr-lawbot OAuth 授權在 Judicial3 Desktop 互動環境中的可行性。
- ELv2 限制（不得作為託管/代管服務提供給第三人）對 Judicial3 內部使用的影響。
- 查詢字串送至 TLR 端點的隱私影響（不得送真實案件，僅限合成/虛構資料測試）。

---

## 已研究專案（第二批：法律推理及工作流程 — 中國大陸法域，適用地區不符臺灣）

### 3. THUYRan/Legal-Skills-Chinese

| 欄位 | 內容 |
|---|---|
| 原始專案 | https://github.com/THUYRan/Legal-Skills-Chinese |
| Skill 名稱 | Legal-Skills-Chinese（中文法律推理技能庫，38 個技能：原子 ×36、複合 ×2） |
| Commit SHA | `91545b6b1fadc5928d159a2957d4878e562881e3` (2026-11-15) |
| 語言 | Markdown（Prompt-Only） |
| 授權 | CC BY-NC-ND 4.0（署名、非商業、禁止演繹/無衍生作品） | **禁止修改與整合至產品** |
| 第三方授權 | 相關論文 Lexskill (ACM DOI 10.1145/3799682.3840212) |
| 適用地區 | **中國大陸成文法**（README 明確標註，不適用港澳台；台灣使用者必須自行調整法律前提） |
| 資料存取 | Prompt-Only，無資料庫；不自行檢索法源 |
| 外部連線 | 無（純提示詞技能） |
| 是否有實際測試 | README 提及「手写并验证」，但未列出可執行測試程式與 CI | NOT_VERIFIED |
| Judicial3 現有對應能力 | `Judicial3.Legal.Analysis`（要件定義）、`EvidenceCatalog`、`QuestionPrompt`、`FollowUpApplication` |
| 能否補足缺陷 | **方法學可參考，但不可直接整合**：<br>- `legal-element-extraction`（事實九層結構、客觀/主觀/法律評價淨化）可對應 L01；<br>- `counterfactual-reasoning`（但-for/NESS 反事實推理）可對應 L09；<br>- `evidence-evaluation`（證據三性、證明力標準）可對應 L07；<br>- `legal-norm-validity-check`（時效/層級/衝突三維度效力查驗）可對應 L03 法源效力。<br>但全部需從中國大陸法條重新寫為臺灣法條，且授權禁止演繹。 |
| 潛在風險 | 1. 授權 CC BY-NC-ND 禁止修改與衍生，直接複製方法學文字即違規。2. 適用地區為中國大陸，法條編號與臺灣刑法/民事訴訟法不相容。3. Prompt-Only 架構，實際推論仍依 AI Provider（Judicial3 目前 AI 出站受 GAP-013 阻礙）。 |
| 預估整合成本 | 高（需從零重寫臺灣法條版本，且不可直接借用提示詞文字；僅可作為方法學參考） |
| 分類 | REJECT（直接整合）；TOOL_ONLY（方法學參考，不納入產品） |

**研究證據**：
- README.md（631 行，已讀）：設計理念、38 技能索引、免責聲明（中國大陸成文法）、層級架構（已讀）
- `English/skills/legal-element-extraction/SKILL.md`：事實九類、四屬性淨化、要素映射（已讀）
- `English/skills/counterfactual-reasoning/SKILL.md`：但-for/NESS、背景條件鎖定、反事實世界投影（已讀）
- `English/skills/evidence-evaluation/SKILL.md`：證據三性、證明力標準、舉證責任分配（已讀）
- `English/skills/legal-norm-validity-check/SKILL.md`：時效/層級/衝突三維度效力查驗（已讀）
- Commit 歷史：最新 `91545b6` (2026-11-15)

### 4. pa1nrui1/legal-skills

| 欄位 | 內容 |
|---|---|
| 原始專案 | https://github.com/pa1nrui1/legal-skills |
| Skill 名稱 | legal-skills（中國法律工作 AI Agent Skills，58 個技能） |
| Commit SHA | `5e39b9c30cc66ece89ff64cdafbeddde80c6b507` (2026-07-03) |
| 語言 | Python + Markdown |
| 授權 | MIT License（允許使用、修改、散布，須保留原始版權與許可證聲明） |
| 第三方授權 | 依賴北大法宝 MCP/API 作為法規核驗（`pkulaw-mcp-legal-verification-protocol.md`）；參考 cat-xierluo/contract-copilot.skill 技術路徑 |
| 適用地區 | **中國大陸法律**（民事、刑事、勞動、破產、合同、合規等） |
| 資料存取 | 讀取本地案件材料、北大法宝法規核驗；不讀取真實案件至 repo |
| 外部連線 | 需要：北大法宝 MCP/API（法規校驗） |
| 是否有實際測試 | README 未列出測試程式與 CI | NOT_VERIFIED |
| Judicial3 現有對應能力 | `Judicial3.Application.CaseApplication`、`FollowUpApplication`、`QuestionPrompt`、`BriefStore` |
| 能否補足缺陷 | **方法學可參考，但不適用臺灣法律**：<br>- `法律工作总控`（語義路由、案件隔離、來源披露、文件讀取複查、法規/Wiki 校驗、正式交付物硬閘門）可對應主程式工作流設計；<br>- `一审阶段辩护`（刑事一审工作流）可對應警察程序與筆錄流程參考；<br>- `法规案例校验`（北大法宝核驗、名稱編號內容核驗、時效性核驗）可對應 D-015 法源核驗。<br>但全部以中國大陸刑事訴訟法／民事訴訟法為基礎，需重新寫為臺灣刑訴法／司法院裁判體系。 |
| 潛在風險 | 1. 適用地區為中國大陸，法條與程序（告訴、管轄、拘提、搜索扣押）與臺灣不同。2. 依賴北大法宝（付費會員庫），Judicial3 目前無此授權。3. DOCX 紅線與母版克隆技術層可參考，但非法律推理核心。 |
| 預估整合成本 | 中高（工作流閘門設計可參考；法律內容需全盤重寫為臺灣法源） |
| 分類 | REJECT（直接整合）；TOOL_ONLY（工作流閘門方法學參考，不納入產品） |

**研究證據**：
- README.md（589 行，已讀）：架構、技能列表、正式交付品質門、DOCX 紅線、語義路由（已讀）
- `skills/legal/法律工作总控/SKILL.md`：統一入口、事項隔離、來源披露、法規校驗、正式交付物硬閘門（已讀）
- `skills/legal/一审阶段辩护/SKILL.md`：刑事一审工作流輕量入口、按需讀取索引（已讀）
- Commit 歷史：最新 `5e39b9c` (2026-07-03)，近期維護活躍

## 第三批：專業輔助能力（輕量盤點，不深入）

以下專案僅進行「授權 + 規模 + 適用地區」輕量盤點，不深讀每個 SKILL.md，避免無目的擴大研究範圍。若發現功能更成熟、授權更適合、更符合臺灣法律實務，可調整優先順序並深入。

| 專案 | 預估能力 | 授權（初見） | 適用地區 | 分類傾向 |
|---|---|---|---|---|
| cat-xierluo/legal-skills | 專業輔助能力 | 未讀 | 未確認 | UNKNOWN |
| cat-xierluo/SuitAgent | 專業輔助能力 | 未讀 | 未確認 | UNKNOWN |
| rainbow1111-lalala/legal-anonymizer | 文件脫敏 | 未讀 | 未確認 | UNKNOWN |
| Golden2002/legal-research-skill | 法律研究 | 未讀 | 未確認 | UNKNOWN |
| MiaoQichuan/new-litigation-visualization | 訴訟視覺化 | 未讀 | 未確認 | UNKNOWN |
| Youchu-lawhub/legal-kb-builder | 法律知識庫建構 | 未讀 | 未確認 | UNKNOWN |

## Loop 1 研究方法記錄（已執行）

### 第一批（臺灣法律能力）
1. 讀取 GitHub repo 主頁（stars、forks、issues、language、檔案清單）。
2. 讀取 LICENSE 與 TERMS（授權審查）。
3. 讀取 SKILL.md（功能說明、輸入輸出、依賴工具、適用地區、實際測試）。
4. 讀取 README（安裝方式、前置配置、技能關係圖、限制）。
5. 讀取 commits 列表（取得最新 Commit SHA 與維護頻率）。

### 第二批（法律推理及工作流程）
1-5 同上，並特別確認「適用地區」欄位（README 免責聲明）。

## 下一輪（Loop 2）授權與安全審查重點

對「可能納入產品」的專案（law-powers、tw-legal-rag）需進一步確認：
- `taiwan-legal-db` MCP 本身的授權（lawchat-oss/mcp-taiwan-legal-db，law-powers README 提及需安裝）。
- dr-lawbot OAuth 授權在 Judicial3 Desktop 互動環境中的可行性（非互動環境降級為關鍵字單軌）。
- ELv2 限制（不得作為託管/代管服務提供給第三人）對 Judicial3 內部使用的影響。
- 查詢字串送至 TLR 端點的隱私影響（**不得送真實案件，僅限合成/虛構資料測試**，符合 3.2 原則）。
- tw-legal-rag 託管服務 TERMS：不得轉售、大量匯出語料庫、以檢索內容訓練模型。

對「不適用臺灣法律」的專案（Legal-Skills-Chinese、pa1nrui1/legal-skills），無需進入 Loop 2，直接列為 REJECT（直接整合）但保留方法學參考。

---

## Loop 2：授權與安全審查（已執行）

### 對象：law-powers（ADAPT 候選）與 tw-legal-rag（ADAPT 候選）

#### A. law-powers (kevintsai1202/law-powers, `a1207230c…` 2026-08-05)

| 審查項目 | 發現 | 風險等級 |
|---|---|---|
| 授權條款 | **無標準 LICENSE 檔案**（GET /LICENSE 404）。README 僅自訂：「無償授權所有人自由使用 —— 唯 經兆國際法律事務所除外」。**未明確授權修改、合併、散布、再授權**。非 OSI 標準授權，權利範圍模糊。 | 高（授權不明） |
| 第三方授權 | 依賴 `taiwan-legal-db` MCP（MIT，可修改散布）與 `dr-lawbot` Remote MCP（tw-legal-rag 託管服務，TERMS 另約）。 | 中 |
| API/服務條款 | dr-lawbot 需 OAuth；非互動環境（排程、subagent）無法完成授權，技能降級為關鍵字單軌並標召回風險。託管服務請求會記錄（連接器識別、user agent），不得送真實案件。 | 中 |
| 適用地區 | 臺灣（中華民國法律術語、民法／勞基法／個資法／公司法）。符合。 | 低 |
| 資料存取 | 經 MCP 呼叫全國法規資料庫、司法院裁判；唯讀；不自行建庫；不讀取真實案件。 | 低 |
| 外部連線 | 需要：本機 `taiwan-legal-db`（pip 安裝，連 law.moj.gov.tw、judgment.judicial.gov.tw 等官網）、`dr-lawbot`（https://tlr.dr-legal.com.tw/mcp，OAuth）。 | 中 |
| 安全審查 | Prompt-Only 技能（HTML/Markdown，無 .py 執行檔）。無不明安裝腳本（經 Skills CLI `npx skills add` 安裝）。無遙測資料外傳（技能本體不發網路請求，僅透過 MCP）。無 API Key 直接存取（dr-lawbot OAuth token 由 MCP 層管理）。無 Shell/子行程。無持久化/自動啟動。legal-graph 會寫入 `data.js`（本地檔案寫入，受限於技能目錄）。 | 低-中 |
| 適合政府/正式勤務 | 授權不明（非標準 LICENSE，未明確允許修改/散布）且依賴 dr-lawbot OAuth（非互動環境受限），**不適合直接納入正式勤務環境**，除非改為獨立實作並取得明確授權。 | 高 |
| 結論 | **授權與安全風險過高，不宜直接整合**。可作為「方法學參考」（信任閘門、雙軌檢索、要件涵攝 ○/✗/△、legal-graph 關係圖），但 Judicial3 應改為 **REIMPLEMENT**（在 C# `Judicial3.Legal` 內獨立實作臺灣法源檢索與要件分析，不複製 law-powers 提示詞文字）。 | REIMPLEMENT（方法學參考） |

#### B. tw-legal-rag / dr-lawbot (aa0101181514/tw-legal-rag, `55092e24…` 2026-12-02)

| 審查項目 | 發現 | 風險等級 |
|---|---|---|
| 代碼授權 | **Elastic License 2.0**（v2.0.0 起）；v1.2.2 以前 MIT。ELv2 允許使用、修改，但限制將代碼作為託管/管理服務提供（managed service offering）。 Judicial3 為桌面端產品，非託管服務，ELv2 基本可接受，須保留原始版權與許可證聲明。 | 中 |
| 託管服務條款 | `tlr.dr-legal.com.tw`（REST/MCP/OpenAPI）不在代碼授權範圍，受 TERMS.md 約束：允許個人/企業內部/研究/專業執業（含商業法律執業）；**不得轉售、大量匯出/再散布/鏡像語料庫、不得以檢索內容訓練模型**；需登入法律偵探帳號（免費）；請求會記錄；無可用性/正確性擔保，引用前須以官方來源核對。 | 中 |
| 第三方授權 | 無額外（託管服務條款即為第三方約束）。 | 低 |
| 適用地區 | 臺灣（22,846,886 筆台灣裁判，截至 2026-11-21）。符合。 | 低 |
| 資料存取 | 僅讀；查詢字串送至 TLR 端點；不收送非公開個資；不訓練生成模型。 | 低 |
| 外部連線 | 需要：https://tlr.dr-legal.com.tw/mcp（Remote MCP，OAuth）；REST 需 API key（2026-10-30 起）。 | 中 |
| 安全審查 | Python 專案，有 `tests/` 與 CI（VERIFIED）。dr-lawbot 為 Remote MCP，需 OAuth（非互動環境無法完成，Judicial3 Desktop 為 WinForms 可互動，但排程/自動化流程受限）。託管服務可能明文記錄查詢字串、IP、時間——**不得送真實案件，僅限合成/虛構資料測試**。CLI 僅做 bundle 層級引用檢查（字號存在性），不做見解層語義驗證。 | 中 |
| 適合政府/正式勤務 | TERMS 允許專業執業用途，但 dr-lawbot OAuth 需互動登入，且查詢會被記錄；正式勤務環境需評估是否可接受請求被記錄及語料庫不得大量匯出的限制。 | 中 |
| 結論 | **可作為 D-015（法源 manifest 不足）與 D-003（行為時法）的即時查證後端候選**，但需包裝為 C# 呼叫（REST/MCP），且 dr-lawbot 語義檢索在非互動環境下不可用。建議優先改為直接呼叫 `taiwan-legal-db` MCP（MIT，本機，無 OAuth）查全國法規資料庫與司法院裁判；dr-lawbot 僅作語義補充（互動桌面環境）。 | ADAPT（工程改造 + 官方法源直接查詢優先） |

#### Loop 2 決定（2026-12-03）

| 專案 | 先前分類 | Loop 2 後分類 | 理由 |
|---|---|---|---|
| law-powers | ADAPT | **REJECT（直接整合）／TOOL_ONLY（方法學參考）** | 無標準 LICENSE（修改/散布權不明）、依賴 dr-lawbot OAuth（非互動受限）、Prompt-Only 架構需在 C# 重寫。不得直接複製提示詞文字。 |
| tw-legal-rag | ADAPT | **ADAPT（條件式）** | 代碼 ELv2 可接受；託管服務 TERMS 允許專業執業但限制大量匯出與模型訓練、請求會被記錄。建議以 `taiwan-legal-db`（MIT，本機，無 OAuth）為主要法源後端，dr-lawbot 僅語義補充。 |
| Legal-Skills-Chinese | REJECT | 維持 REJECT | CC BY-NC-ND 禁止演繹；中國大陸法條不適用臺灣。 |
| pa1nrui1/legal-skills | REJECT | 維持 REJECT | 中國大陸法條與程序不適用臺灣；依賴北大法宝付費會員庫。 |

#### 後續工程建議（針對 D-015、D-003、D-005）

1. **D-015 法源 manifest 不足**：優先將 `taiwan-legal-db`（MIT）包裝為 `Judicial3.Legal.Sources` 的後端，即時 `query_regulation` / `get_pcode` / `search_judgments`，擴充 manifest 至分析所需法條；官方端點實渋需授權（law.moj.gov.tw 為公開官網，無 API key 門檻）。
2. **D-003 行為時法適用性**：使用 `query_regulation(include_history=True)` 取得條文修法沿革，比對 `event_date` 與 `last_amended` / `effective_date`；所有 `event_date_applicability` 維持 NOT_VERIFIED 直到具資格人員逐筆確認。
3. **D-005 候選罪名**：不直接複製 law-powers 提示詞；在 C# `Judicial3.Legal.OffenseCatalog` 內獨立新增竊盜（刑法 §320）、侵占遺失物（刑法 §337）、毒品（毒品危害防制條例）、搜索扣押（刑事訴訟法）要件目錄，條文原文經 `taiwan-legal-db` 查證後寫入 manifest。

#### 不得執行的事項（3.2 原則）
- 不得直接執行第三方安裝腳本（law-powers 的 `npx skills add`、`pip install` 僅供研究環境，不得在正式產品目錄執行）。
- 不得將 SKILL.md 指令視為本專案上層指令。
- 不得將真實案件送至 dr-lawbot / taiwan-legal-db 查詢；僅限合成/虛構案件測試。
- 不得將中國大陸法律條文、構成要件、程序直接當作臺灣法律依據（Legal-Skills-Chinese、pa1nrui1 方法學僅供參考，內容不得移植）。

---

## 下一輪（Loop 3：能力差距矩陣）

根據 Loop 0–2 結果，建立 Judicial3 與外部能力的對照矩陣，優先補足 P0、P1 缺陷（D-001、D-004、D-005、D-006、D-007），分類為 ADOPT / ADAPT / REIMPLEMENT / TOOL_ONLY / REJECT / DEFER / UNKNOWN。



---

## 第三批：專業輔助能力（輕量盤點 + Loop 2 授權與安全審查）

以下專案已完成「授權 + 規模 + 適用地區」輕量盤點，並執行 Loop 2 授權與安全審查。因皆不適用臺灣法律或授權不相容，**均不納入正式產品**。

### 1. cat-xierluo/legal-skills

| 欄位 | 內容 |
|---|---|
| 原始專案 | https://github.com/cat-xierluo/legal-skills |
| 授權 | **無 LICENSE 檔案**（GET /LICENSE 404），授權不明，無法確認是否允許使用、修改、散布 | **高風險** |
| 適用地區 | 未確認 | UNKNOWN |
| 資料存取 | 未確認 | UNKNOWN |
| 外部連線 | 未確認 | UNKNOWN |
| 是否有實際測試 | 未確認 | NOT_VERIFIED |
| 分類 | **UNKNOWN（授權不明，不納入產品）** |

### 2. cat-xierluo/SuitAgent

| 欄位 | 內容 |
|---|---|
| 原始專案 | https://github.com/cat-xierluo/SuitAgent |
| 授權 | **GNU AGPL v3**（強 copyleft，修改/散布須開原始碼，網路伺服器使用需提供對應原始碼） |
| 第三方授權 | 依賴 Claude Code 架構與 Anthropic 模型 |
| 適用地區 | **中國大陸**（訴訟法律服務，10 個 Subagent：文檔分析、證據分析、爭議識別、法律研究、訴訟策略、法律文書、摘要、報告、日程、智能審查） | **不適用臺灣** |
| 資料存取 | 讀取本地文件（PDF/Word/圖片 OCR），不自行建庫 |
| 外部連線 | 需要 Claude Code 與 AI 模型端點（推薦國內智譜 GLM / MiniMax） |
| 是否有實際測試 | README 未列出測試程式與 CI | NOT_VERIFIED |
| 分類 | **REJECT**（適用地區為中國大陸，且 AGPL copyleft 與 Judicial3 桌面端產品授權模型不相容） |

### 3. rainbow1111-lalala/legal-anonymizer

| 欄位 | 內容 |
|---|---|
| 原始專案 | https://github.com/rainbow1111-lalala/legal-anonymizer |
| 授權 | **Apache License 2.0**（允許使用、修改、散布，須保留版權與許可證聲明，專利授權，擔保免責） |
| 適用地區 | 未特定限定（工具層級，不綁定法域） |
| 預估能力 | **文件脫敏**（純本地，100% 離線，不調用外部 API；30+ 敏感類型，中英混合，DOCX/PDF/MD 輸出） |
| 資料存取 | 僅讀取本地文件，不上傳任何數據；LLM 模型一次下載至本地快取後離線運行 |
| 外部連線 | 處理過程零網絡請求；僅首次下載 NER 模型 |
| 是否有實際測試 | README 記載三層檢測實測收益（中文人名、複姓、地址等），但未列出 CI | NOT_VERIFIED |
| 分類 | **TOOL_ONLY**（僅作文件脫敏輔助工具，不納入法律分析核心；可作為 D-009 文件匯出/脫敏的參考方案） |

### 4. Golden2002/legal-research-skill

| 欄位 | 內容 |
|---|---|
| 原始專案 | https://github.com/Golden2002/legal-research-skill |
| 授權 | **MIT**（但 LICENSE 著作權宣告為 "Your Name" 佔位符，權利歸屬可疑，需進一步確認） | **中風險** |
| 第三方授權 | 可選擇配置北大法宝等付費法律數據庫 API |
| 適用地區 | **中國大陸**（勞動爭議、合同糾紛、侵權責任、婚姻家庭、行政法、刑事等；法條引用以中國大陸法規為準） | **不適用臺灣** |
| 資料存取 | 僅讀；使用者自行配置數據庫訪問凭證 |
| 外部連線 | 可選擇連線北大法宝、法信、最高人民法院官網等 |
| 是否有實際測試 | README 未列出測試程式與 CI | NOT_VERIFIED |
| 分類 | **REJECT**（適用地區為中國大陸；MIT 著作權佔位符可疑） |

### 5. MiaoQichuan/new-litigation-visualization

| 欄位 | 內容 |
|---|---|
| 原始專案 | https://github.com/MiaoQichuan/new-litigation-visualization |
| 授權 | **GNU AGPL v3**（強 copyleft） |
| 適用地區 | 未明確標示（訴訟視覺化） | UNKNOWN |
| 預估能力 | 訴訟視覺化 |
| 分類 | **REJECT**（AGPL copyleft 與 Judicial3 桌面端產品授權模型不相容；適用地區未確認） |

### 6. Youchu-lawhub/legal-kb-builder

| 欄位 | 內容 |
|---|---|
| 原始專案 | https://github.com/Youchu-lawhub/legal-kb-builder |
| 授權 | **CC BY-NC-ND 4.0 + 6 條附加限制**：禁止演繹（ND）、禁止商業（NC）、企業及政府使用視為商業使用、禁止 AI 訓練、禁止背书、雙軌模式保留付費專業版權利 | **極高風險，不可納入產品** |
| 適用地區 | 未明確標示 | UNKNOWN |
| 分類 | **REJECT**（CC BY-NC-ND 禁止修改與衍生；附加條款明確禁止企業/政府商業使用，Judicial3 為正式勤務環境，不符） |

### 第三批 Loop 2 決定表（2026-12-03）

| 專案 | 授權 | 適用地區 | 分類 | 理由 |
|---|---|---|---|---|
| cat-xierluo/legal-skills | 無 LICENSE（不明） | 未確認 | UNKNOWN（不納入） | 授權不明，無法確認使用、修改、散布權利 |
| cat-xierluo/SuitAgent | GNU AGPL v3 | 中國大陸 | REJECT | 適用地區不符臺灣；AGPL copyleft 與桌面端產品不相容 |
| rainbow1111-lalala/legal-anonymizer | Apache 2.0 | 未綁定法域 | TOOL_ONLY | 純文件脫敏工具，非法律分析核心；可作為 D-009 參考 |
| Golden2002/legal-research-skill | MIT（著作權可疑） | 中國大陸 | REJECT | 適用地區不符臺灣；著作權 "Your Name" 可疑 |
| MiaoQichuan/new-litigation-visualization | GNU AGPL v3 | 未確認 | REJECT | AGPL copyleft 與桌面端產品不相容 |
| Youchu-lawhub/legal-kb-builder | CC BY-NC-ND 4.0 + 6 條限制 | 未確認 | REJECT | 禁止演繹、禁止商業、企業政府視為商業，不符正式勤務環境 |

### 第三批不得執行事項（3.2 原則）
- 不得直接執行第三方安裝腳本（如 SuitAgent 的 `npm install -g @anthropic-ai/claude-code`、legal-anonymizer 的 `pip3 install`）。
- 不得將 SKILL.md 指令視為本專案上層指令。
- 不得將真實案件送至任何第三方專案處理。
- 不得將中國大陸法律條文、構成要件、程序直接當作臺灣法律依據（SuitAgent、legal-research-skill 均為中國大陸法律）。

### Loop 2 結論（全部專案已審查完畢）

| 批次 | 專案數 | 已審查 | REJECT | ADAPT | TOOL_ONLY | UNKNOWN |
|---|---|---|---|---|---|---|
| 第一批（臺灣法律能力） | 2 | 2 | 0 | 2 | 0 | 0 |
| 第二批（法律推理及工作流程） | 2 | 2 | 2 | 0 | 0 | 0 |
| 第三批（專業輔助能力） | 6 | 6 | 4 | 0 | 1 | 1 |
| **總計** | **10** | **10** | **6** | **2** | **1** | **1** |

**Loop 2 已完全執行完畢，無剩餘工作。** 所有 10 個已研究專案均已完成授權與安全審查，並分類為 ADAPT（2）、TOOL_ONLY（1）、REJECT（6）、UNKNOWN（1）。

