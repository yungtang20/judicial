# judicial3 核心產品 Plan v0.2（逆向工程獨立後）

版本日期：2026-11-15

## 本次調整

- 逆向工程正式從核心專案拆除，**不屬於核心產品開發的 blocker、Gate 或完成定義**。
- v0.1 原 Ticket 02（RE-00）及 Ticket 14（RE A/B）移往單獨 Web RE Agent，不出現在本計畫的 Ticket 矩陣。
- 其他 12 張票保留原有驗收意義；為供獨立開發工作，重編為 Core 01–12，對照見 `TICKET_INDEX.md`。
- 核心開發只接受另一 Agent 交付的已驗證結構、問句爭點發現及可查證引用，**不直接依競品畫面改程式**。
- 問句與法律分析獨立依據警察偵查犯罪手冊、適用法條及已核對的虛構黃金案例驗收。網站研究未有成果時也能如期進行。
- 任何本文件與 v0.1 逆向研究條款相衝突處，以本 v0.2 分工為準。

## 目標

在既有 Windows .NET / WebView2 / SQLite 開發版上，實作：原始案情與角色 → 法律候選與爭點 → 開放式問句 → 逐題問答 → 適當追問 → 法律要件及程序完整性 → 人工收尾與筆錄草稿。只使用虛構資料，不更動本地未提交工作，也不自動宣稱法律適用核實。

## 範圍與限制

主 Plan 繼承 `LEGACY_PLAN_v0.1.md` 的已鎖定產品需求、使用者故事、測試框架及安全條款，但**排除其中對網站逆向的工作階段、條款、固定預算和 RE Gate**。正式要更新舊 Markdown 文件時，應以此 v0.2 與獨立 Agent 文件為準，避免恢復 RE blocker。

## 執行路徑

Core 01（現況與基線） → Core 02（安全外送）／03（第一題與問答） → 04（候選法律）→ 05（爭點藍圖）→ 06（問答卡）→ 07（動態追問）→ 08、09（多事件、證據）→ 10、11（完整性、法定程序）→ 12（人工筆錄）。

法規與機關內部規定保留獨立的人工作業 Gate。測試回報必須附原始命令、環境、Git SHA、PASS/FAIL/NOT_RUN，不能把既有程式的功能推測為已驗證。

## 外部研究介面

其他 Agent 可交付 `WEB_RE_PRODUCT_FINDINGS.md`、`SITE_EVIDENCE_INDEX.csv`、`LEGAL_QUESTION_SCHEMA.json`、`AB_COMPARISON.md`。核心開發只評估：可否提升法源正確性、問句適當性、可追溯性、覆蓋率或降低冗餘；否則不採用。

## 發布狀態

本文件是離線草稿；未修改 GitHub Issues、未改動本地 repository、未開啟自動化 Agent。


## v0.3 增補｜法律推理技能方法論（THUYRan/Legal-Skills-Chinese）

**來源**：https://github.com/THUYRan/Legal-Skills-Chinese ，以 GitHub `main` 的中文 `README.md`、`AGENTS.md`、相關 `skills/*/SKILL.md` 為研究材料；每次評估記錄查閱時間、實際 commit 與檔案路徑。此來源原先**未列入** v0.2，現補入。

**定位**：該專案自述 38 個 Agent Skills（36 原子、2 複合），設計「事實要素提取→概念→爭點→法條→案例→演繹→輸出」的方法論。本產品優先參照 `structured-element-extraction`、`legal-element-extraction`、`dispute-issue-identification`、`legal-norm-validity-check`、`evidence-evaluation`、`deductive-reasoning`、`legal-abductive-reasoning`、`conflict-resolution`、`evidence-argument-chain`；不必全裝 38 個，也不把「裝上 Skills」當成產品成果。

**不可直接沿用的部分**：

1. 該庫明確以**中國大陸成文法**為預設法域。不得把其《刑法》《刑訴法》《民法典》、司法解釋、四要件框架、證據位階、案例效力或告訴／自訴程序直接當成臺灣法源／警察實務要求；先逐項列「純方法／須臺灣化／不適用／待核實」。
2. README 標示 **CC BY-NC-ND 4.0**（非商業、不允許分發修改版本）。本 Plan 僅將原 repo 作為研究參考與引用；不得未經相應授權直接複製、修改分發該 repo 技能文本或放入產品發行包。具體商業使用或衍生利用須先核實授權。
3. 推理鏈不能自行產生確定法源；臺灣法源、行為時法、裁判、偵查程序均須以臺灣官方原始資料及使用者提供的警察手冊核對。AI 法律分析只供承辦人內部參考，不得充當對報案人的引導或法律意見。
4. `structured-element-extraction` 所述「全部要素滿足才能推理」及「高置信度」等偏重結論的用法，須按 judicial3 的需求改為**已問／待問／無法確認**區分；問句完整≠已證明罪名；矛盾不會抹除已問答的覆蓋。

**驗證方式**：新增 `Core 13`「臺灣刑事偵查適用性調研及 A/B 評測」。先以已鎖版的虛構黃金案例和現有規則跑 A；以參考的抽象流程（非複製原文）跑 B；比較**法源與要件正確性、實質問答覆蓋、誘導風險、冗餘、程序適用、可追溯性**，保存每項原始輸出及人工評分。B 未改善或引進中國大陸法制假設，即不採用。`Core 13` 可在 `Core 01` 後開始，**不是** Core 04/05/09/10 的前置阻塞。研究得出正向證據才建立狹窄的導入 Ticket，不要直接重寫既有引擎。
