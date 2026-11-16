---
doc_id: SCOPE-001
title: judicial3 產品範圍與版本交付邊界
status: DRAFT
version: 1.0
last_verified_date: 2026-11-14
baseline_repository: yungtang20/judicial1
baseline_remote_branch: main
baseline_remote_commit: e91be64e240797a455213fb1f269e2f509df408c
baseline_remote_commit_note: 2026-11-16 歷史基線：先前版本曾以 fa03b1c902f4d088d8faef7c778f2d571a693a52 與 PR #7（head b70f289dba7b6d14e6e7ea709ea3b5454403be17）為基準；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
reported_local_commit:
reported_local_commit_verification:
reported_local_commit_note: 2026-11-16 先前版本曾以 ebc334a878a3196b695798a5f0035d9103ac34ef 做為 reported_local_commit；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
candidate_pr: 7
candidate_pr_head: b70f289dba7b6d14e6e7ea709ea3b5454403be17
candidate_pr_note: 2026-11-16 PR #7 已重寫（head 10bc720f23750110cb9c6382720d2544d82ac6ce），不再回溯指向 fa03b1c 基線。
runtime_verification: NOT_VERIFIED
policy_decision: SEC-DEC-20261114-01

ssot_references:
  - ./README.md
  - ./Architecture.md
  - ./process.md
  - ./TECHNICAL_DESIGN.md
  - ./DATA_MODEL.md
  - ./rule.md
  - ./SECURITY.md
  - ./ACCEPTANCE.md
  - ./todo.md
  - ./AGENTS.md
  - ./CONSISTENCY_AUDIT.md
  - ../judicial3_goal_v1.1/docs/goals/LEGAL_INTELLIGENCE_GOAL.md
  - ../judicial3-product/CONTRACTS.md
---

# judicial3 — SCOPE.md

> **此檔回答**：「司法3要做到哪裡、第一條能展示且可驗證的產品流程包含什麼、什麼不在本版範圍」。它是範圍與優先順序 SSOT，不是功能完成清單；「目前有程式」請查 `Architecture.md` 與 `DATA_MODEL.md`，「能否宣稱 PASS」請查 `ACCEPTANCE.md`。
>
> **範圍決定的狀態**：使用者已核定 AI 去識別化＋每次預覽確認後於授權範圍內放行，及條陳純文字交付、不需 Word。第一個罪名、第一版正式公文書、型別級資料模型仍有 GitHub 決策議題未結；下文標為 `PROPOSED` 者，不自行升格為使用者已核定。

## 1. 產品定位

**產品**：單人本機執行的臺灣司法案件管理與智慧偵查輔助系統。Windows/.NET 桌面 App 維持案件來源、人物、事實、問句、回答、條陳等可回溯資料，於合規條件下借助 AI 產生**待審草稿**；由合法職權的人員做實際詢問、判斷、告知、確認與交付。

**成功標準**（依 Goal v1.1）：法律分析與智慧問句在人工核定的虛構案例上**正確、可追溯、可驗證**，且沒有新的重大事實捏造、法條引用錯誤、誘導式問句、程序風險或機敏外傳。文書與 UI 便利性是必要產品能力，但不能代替法律品質提升的證據。

**主要使用者**：案件承辦人；本版不是多人協作平台，也不是對民眾提供無人工覆核之法律結論的系統。

## 2. 四個不同層級，不得用 MVP 一詞混淆

| 層級 | 意義 | 此次狀態 | 適用範圍 |
| --- | --- | --- | --- |
| `R0` 工程基線 | 可讀 `main`、Issue/PR、合成測試與資料 schema | 遠端原始碼已查；本機與產品正式環境 **NOT_VERIFIED** | 僅描述已有的工程證據。 |
| `V0` 第一條垂直切片 | 以最小案件類型貫穿輸入→分析→問句→回答→追問→品質提示 | **PROPOSED / NOT_IMPLEMENTED_FULL** | 由 #18/#19/#20/#21/#22/#23/#24 核定後才可視為鎖定範圍。 |
| `V1` 本機可交付產品 | 完整的案件保存、授權外傳閉環、必要程序、條陳、備份與五關卡驗收 | **TARGET / NOT_ACCEPTED** | 不因 V0 演示完成就宣稱 V1 可處理真案。 |
| `V2+` 後續擴充 | 多罪名大規模覆蓋、正式樣板庫、複雜證據類型、擴展司法知識 | **OUT_OF_CURRENT_RELEASE** | 必須另有需求與品質證據才能排期。 |

`R0` 的工程測試、`V0` 的虛構案例 demo、`V1` 的機關使用核准是**不同檢查點**。已關閉 Issue 只表示該 Issue 的追蹤狀態，不能取代任何一層。

## 3. V0 第一條垂直切片（明確標記為待核定方案）

### 3.1 建議範圍（`PROPOSED`，尚待 #18 業務所有者核定）

| 面向 | V0 建議 | 可測的最小輸出 | 必要限制 |
| --- | --- | --- | --- |
| 罪名／題型 | 先以**刑法詐欺類型中的一個已核對適用規定**為主要切片；複合罪名暫列探索 | 候選罪名、可能/不明要件、相反假設 | 不等於預先推定犯罪成立。 |
| 案例集 | 新編 3 件互相對照的**完全虛構案件**，再與已核定 Gold 案件可用的 2 件交叉比對 | 法律審閱者簽名/角色、案例 SHA-256、法源版次 | 已核 Gold 不得為配合模型隨意改寫；Gold v0.2 與 scoring pointer 先核對。 |
| 輸入 | 案情純文字＋可選的人物、金額、時間及證據來源欄位 | 原文持久化、版本號、重開讀回 | AI 自動擷取的結構化欄位只能作**待確認**建議。 |
| 分析 | 對可能法條的構成要件逐項給「有支持、反對、未知」與引文 | 每項可回追至來源片段或 `UNKNOWN` | 不可混同「沒提供」與「確定沒有」。 |
| 問句 | 依被害人／證人／涉嫌人身分及待查缺口生成中立草稿 | 問句、目的、對應要件/缺口、確切引文 | 引文不合法整批拒收；問句先人工確認。 |
| 回答與追問 | 承辦人紀錄回答；依缺口未消失、事實矛盾、新待查事件建議下一題 | 有因果來源的追問清單、可停止/略過 | 不由 AI 代替權利告知或擅改筆錄。 |
| 品質提示 | 提示漏查要件、反證、事實矛盾、可能程序風險 | 警示依據、適用/不適用、人工否決理由 | `rule.md` / 官方原文不支持時只能顯示「需核對」。 |
| 保存 | WinForms/WebView2 可操作、Sqlite 保存、關閉重開不遺失 | SourceCheck + UI E2E + 同案 DB 約束 | 無資料庫原子性即不能聲稱完整切片。 |

此切片的一個「演示通過」必須至少包含：**一件要件具相當支持、一件民事/犯罪界線不明、一件證據不足**，並逐案檢驗未知與對被詢問人有利事實是否被保留。樣本規劃與門檻須在評分前鎖定。**不得拿上表替代 #18 的正式決策。**

### 3.2 V0 的嚴格退出條件

1. 產品於離線/受控合成測試下可完成整條流程，且原始內容、來源引用及已確認操作均可重開核對；批次 DB 寫入全成全敗。
2. 每個 AI/規則衍生的分析主張和問句有可核對來源；出現無法支持者必須標 `UNKNOWN` / `PENDING_HUMAN_REVIEW`，不能強行給成立結論。
3. 鎖定案例/尺規/法源/模型/種子或取樣條件、SHA256 與原始輸出；B0 的方法詳見 `ACCEPTANCE.md`，不以純字串相似度評估。
4. 外傳安全只能使用合成測試資料。去識別化 PoC、使用者確認、失效條件與 HTTP 0 呼叫負例各自留下證據。
5. Windows UI 與剪貼簿測試為實機證據；Node Mock 僅可證明特定 UI 邏輯，不可代替公司環境驗收。

**不屬 V0**：正式案件上線、多罪名競合一般化、自動製作正式移送書、完整警用表單庫、付費第三方平台逆向或使用真實會員查詢配額。

## 4. V1 目標：業務流程的最小可交付組件

下表說明 V1 應能交付的**行為**，不代表已實作完成。所有功能均以 `ACCEPTANCE.md` 的 Gate 證據完成與否決定發行。

| 功能 | V1 必要目標 | 已知程式基礎 / 限制 | 關聯 |
| --- | --- | --- | --- |
| 案件與來源 | 建案、追加原始來源、不覆寫、可重開、跨案隔離 | `main` SQLite v11 有基本模型/約束；實機與現有 DB 未本輪重跑 | `ARCH-*`, `ACC-M0-01/02` |
| 人物／事實／證據 | 可編輯草稿、連來源片段、分辨當事人與未知 | `main` 部分已寫；要件關聯等新型別未定 | #20 |
| AI 法律分析 | 列可能罪名、要件、缺口、反證與來源，人工確認 | `main` 有 Prompt/輸出草稿；未具完整法律法源逐案驗收 | #19/#24 |
| 智慧問句 | 依身分/缺口生成、人工審查、逐字引文與原子寫入 | `main` 部分入庫風險；PR7 候選有交易實作，待故障測試 | #21/#29 |
| 詢問/回答/追問 | 當時角色、權利告知人工填寫、問題與答案、逐步補缺口 | `inquiry_session` 等已有資料結構，完整 UI 與追問未驗 | #22/#23 |
| 本機 AI 去識別化 | 遮蔽直間接識別、最終 payload/prompt 預覽、每次確認 | PR7 有候選預覽；第三方 TS 引擎仍未整合 | `SEC-DEC-20261114-01`、`ACC-G0-*` |
| 法源與適用時點 | 官方內容、取用與驗證紀錄、有效施行日期、引用核對 | `main` 有 `legal_source` 及驗證事件；法源資產覆蓋不足 | #26、`ACC-G1-*` |
| 受理/破獲條陳 | **純文字**編輯、預覽、保存 Draft、獨立確認、複製保真 | `main`/本機/PR7 差異需核對；不另生成條陳 Word | #4/#17/#34 |
| 正式文書 | 使用**真正核定**範本、預覽與確認、合法交付 | 範本/各類用途多處未核定；不可把詢問紀錄誤標條陳 | #17、`ACC-M0-07` |
| 備份/恢復 | 安全建立備份、空目錄還原、SQLite/檔案 hash 完整比對 | 既有工具可作工程證據；正式案的復原與操作仍未驗 | `ACC-M0-*` |
| Windows 單機部署 | win-x64 self-contained、WebView2、本機密鑰保護、受限機相容 | PR7 CI 成功；非公司端真人 UI 驗收 | `ACC-L0-*` |

上述「V1」是預期產品能力；因尚有開放決策與不可驗證項，**不得把它標為 ready-to-ship**。是否在第一版包含某項正式公文書，需等 #17 決定使用的官方核定範本、欄位與覆核程序。

## 5. 已核定的範圍決策（不重複 SSOT 本文）

| 決策 | 本版效果 | SSOT／證據 |
| --- | --- | --- |
| `SEC-DEC-20261114-01` | **完成去識別化＋使用者逐次預覽並明確確認**後，在授權供應商/用途範圍內可放行該次請求。缺文號不是獨立硬阻擋；取消/過期/換案須重新確認。 | `SECURITY.md` 是唯一政策文本。 |
| `BRIEF-TEXT` | 受理／破獲條陳為純文字輸出；保存草稿與人工確認分離；不使用「匯出條陳 Word」CTA。 | `rule.md`、`process.md`；Issue #4/#17/#34。 |
| `AI-HUMAN-BOUNDARY` | AI 僅建議分析/問句，不自行確認法律事實、代為筆錄告知或執行偵查程序。 | Goal v1.1 / `rule.md`、Issue #15。 |
| `OFFLINE-LOCAL` | Windows 單人本機資料/操作；獨立 Provider Gateway 才能產生外傳請求。 | `Architecture.md`、`TECHNICAL_DESIGN.md`。 |

**注意**：這些是業務/設計決策，是否已在指定 Git SHA 完整實作，仍以 `Architecture.md`、`SECURITY.md` 和測試為準。

## 6. 不在目前產品交付範圍（明確排除）

- 自動認定犯罪成立、取代法律專家或承辦人的最終判斷、代簽/代蓋章、無人工審查的正式文書寄送或對外申報。
- 雲端案件資料庫、共同編輯、多租戶/多機關權限平台、公開可操作的網頁 SaaS、建立本機 HTTP API 供其他程式任意讀案情。
- 在未經核定的供應商/用途範圍傳送案件內容、直接把原始個資/還原對照表傳給 AI、依「同案曾同意」免除下一次使用者確認。
- 直接運用第三方工具的線上 Demo 作為真實案件處理或安全驗收；上游 TS 核心必須先過 PoC 才能導入。
- 為了取得較像 LawBank/twlawbot 的輸出而繞過會員限制、反爬、保密規則或浪費有限查詢額度；未驗證產品收益的逆向不納入。
- 未核定的正式公文書、38+ 對外正式套表全自動填寫、原件缺失時自造樣板宣稱為官方格式。
- 大範圍法條/裁判抓取、無授權資料爬蟲、自動持續蒐集整個司法網站；離線法源擴充需先解決來源授權與 robots 的實際限制。
- 以影像、OCR 自動轉出難辨識的正式證據直接當作已證實事實；影像型材料的人工覆核應獨立列管。
- 同一輪內引入 Electron、額外 Web Server、向量庫或自主 Agent 執法工作流等新基礎設施，除非有新 ADR 與相對收益證據。

## 7. 必須先完成的決策和其對範圍的影響

| GitHub 討論 | 尚須回答的問題 | 影響 |
| --- | --- | --- |
| [#18](https://github.com/yungtang20/judicial1/issues/18) | 第一罪名、虛構案例數、UI/Headless 的完成定義 | V0 必須先鎖定，才能合理評估完成。 |
| [#19](https://github.com/yungtang20/judicial1/issues/19) / [#26](https://github.com/yungtang20/judicial1/issues/26) | 要件權威來源、法條覆蓋、施行日期與合法取得方式 | 影響法源庫、G1 與法律分數可信度。 |
| [#20](https://github.com/yungtang20/judicial1/issues/20) | 構成要件—事實—證據—問句/回答的型別與基數 | 影響 schema 遷移、STALE 和可追溯性。 |
| [#21](https://github.com/yungtang20/judicial1/issues/21) / [#22](https://github.com/yungtang20/judicial1/issues/22) | 問句 I/O、追問觸發、停止條件與身分適切 | 影響 V0 的完整問答閉環。 |
| [#23](https://github.com/yungtang20/judicial1/issues/23) / [#24](https://github.com/yungtang20/judicial1/issues/24) | 程序提示的判定依據與法律品質指標 | 影響 B0 專業可驗證性。 |
| [#17](https://github.com/yungtang20/judicial1/issues/17) / [#34](https://github.com/yungtang20/judicial1/issues/34) | 正式樣板範圍與條陳 Word CTA 收口 | 影響 M0 文書交付。 |
| [#32](https://github.com/yungtang20/judicial1/issues/32) / [#11](https://github.com/yungtang20/judicial1/issues/11) | 排除舊同案授權重用，改每次預覽確認的實測 | 影響 G0 放行。 |
| [#25](https://github.com/yungtang20/judicial1/issues/25) / [#7](https://github.com/yungtang20/judicial1/pull/7) | 候選程式和目前版本差異、舊票收尾 | 影響能否安全合併/避免重工。 |

**決策原則**：把已核定與待核定區分清楚；新提議不可因寫入 `SCOPE.md` 就視同批准。發現新資訊時以單一原始 Issue/ADR 為源，連同相關規格一起做**整包版次更新**。

## 8. 排程與成本界線

初次施工先處理 `TODO-001/002/003/008/010`：保護未提交工作、核對 PR、解除每次確認/半批寫入/Gold 鎖版衝突，再投入第三方去識別化 PoC。若固定輸入、固定條件的 A/B 未顯示足夠改善，**不將 TS 核心正式導入產品**。S3 法律切片以已核定的最小法源/案例為界；不得以「更多研究文件」取代可執行測試。

| 成本/風險 | 限制 |
| --- | --- |
| LawBank、twlawbot 額度 | 嚴格依 `RE_v1.2`，第一輪可能扣次查詢最多 6 次、Gate 逐步准入；沒有新產品假說就不查。 |
| Provider/API | 需要外傳先走 `SECURITY.md`；開發測試僅合成資料，禁止無界線自動耗費 token。 |
| 依賴與授權 | 導入第三方 commit pin、離線掃描、SBOM、MIT 聲明、負例與返工成本；沒有增益就不導入。 |
| 公司端與業務驗收 | 可以記錄業務所有者豁免，但豁免項不得寫成 PASS；未驗的產品能力不進行真案上線。 |
| 法律評分 | 採已核定/新鎖定 Gold 與公式，逐案/取樣回報分子分母；小樣本不宣稱統計普遍性。 |

## 9. 範圍變更、發行標籤及拒收條件

- **變更請求**最低內容：新增/刪除能力、理由、使用者或 owner 來源、對應問題/法源/證據、`TODO-*`、`ACC-*`、可回退方式及不得混淆的版本範圍。
- **發行標籤**：`PROPOSED`（草案）、`DECIDED`（核定規則）、`IMPLEMENTED_AT_SHA`（有程式）、`TESTED_AT_SHA_ENV`（有測試）、`ACCEPTED_FOR_SCOPE`（對應 Gate/人員簽認）。只能逐級附證據更新，不可跳級。
- **拒收**：V0 無法示範回答追問，卻宣稱切片完成；引用無來源定位；匿名確認可重用；AI 寫入半批或把 UNKNOWN 當已證實；核定案例與尺規分母未對齊；未取得要求的 Windows/法律 Gate 卻宣稱正式可用。
- **整包交付**：一項已核定範圍變更只發一版修訂包，連動 `Architecture/process/TECHNICAL_DESIGN/DATA_MODEL/rule/SECURITY/ACCEPTANCE/todo/AGENTS`，並更新 `CONSISTENCY_AUDIT.md`，避免逐份碎片化修訂。

## 10. 原始資料入口

- [產品 Goal v1.1](../judicial3_goal_v1.1/docs/goals/LEGAL_INTELLIGENCE_GOAL.md)、[新專案契約](../judicial3-product/CONTRACTS.md)、[GLOSSARY](../GLOSSARY.md)。
- [GitHub main 固定版](https://github.com/yungtang20/judicial1/tree/fa03b1c902f4d088d8faef7c778f2d571a693a52)、[Draft PR #7](https://github.com/yungtang20/judicial1/pull/7)、[11/14 Issue 狀態快照](./ISSUE_STATUS_SNAPSHOT.csv)。
- [ACCEPTANCE.md](./ACCEPTANCE.md) 中的 L0/G0/G1/B0/M0 五關卡與 [todo.md](./todo.md) 中的 S0–S5 任務是本檔規劃的實際驗收與排程參照。
