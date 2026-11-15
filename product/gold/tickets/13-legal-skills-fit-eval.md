# 13｜R&D｜Legal-Skills-Chinese 臺灣法域適用性與 A/B 評測

**What to deliver:** 承辦人的司法案件分析可受益於可驗證的「事實抽取→構成要件→法律爭點→證據與推理」方法論，而不是僅靠模型直覺；本票只產出評測及可落地提議，不直接安裝或複製第三方 Skills。

**Blocked by:** Core 01（現況與鎖版 Round 0 基線）。其他核心功能不依賴本票完成。

**Status:** DRAFT；可在 Core 01 後與主開發並行。

## 來源及範圍

- Repo：https://github.com/THUYRan/Legal-Skills-Chinese
- 先讀原始 `README.md`、`AGENTS.md` 與目標中文 `skills/<slug>/SKILL.md`，固定 Git commit 並引用到段落。優先比較 `structured-element-extraction`、`legal-element-extraction`、`dispute-issue-identification`、`legal-norm-validity-check`、`evidence-evaluation`、`deductive-reasoning`、`legal-abductive-reasoning`、`conflict-resolution`、`evidence-argument-chain`。
- 全面標記「可借鑑的抽象方法、須臺灣化的法制前提、不得採用或待核實」。**該專案以中國大陸法律為預設**；臺灣法源與程序以官方一手資料和使用者手冊為準，缺乏根據不得虛構。
- 原 README 標示 **CC BY-NC-ND 4.0**；未釐清授權以前不複製、改寫或分發技能原文，不把其大陸法律內容放入產品。

## Acceptance criteria

- [ ] 產出 1 份 `LEGAL_SKILLS_FIT_GAP.md`，記載來源 commit、原始連結、抽象輸入／輸出、法域風險、是否適用與理由；不把大陸法制當臺灣規範。
- [ ] 至少用已人工審閱的虛構詐欺／侵占辨析案件建立同條件 A/B：A=現有 judicial3 藍圖；B=經獨立描述的適合本地的方法。先鎖版輸入、評分規則、SHA-256，再跑實驗。
- [ ] 分開評分候選罪名及要件、法源可核對、事實／傳聞區分、爭點問句覆蓋、冗餘、角色／程序與來源定位；保存原始問答與評分依據。
- [ ] 專測負例：模型產生 PRC 法條或概念、不存在法源、猜測主觀犯意、拿問句覆蓋代替定罪、不確定時過度追問，必須被擋或明確標待核實。
- [ ] `GO/NO-GO` 只依實測差異作成，沒有可靠提升時不導入。要導入時另開最小可驗收垂直 Ticket，不侵入原本事件與真實問答資料。

## Demo / Evidence

`LEGAL_SKILLS_FIT_GAP.md`、`AB_CASES/`（虛構案例、評分表、來源）與 `EVIDENCE_MANIFEST_SHA256.txt`；每項標記 PASS／FAIL／NOT_RUN，並附可重跑方法。
