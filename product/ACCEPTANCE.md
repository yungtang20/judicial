---
doc_id: ACC-001
title: judicial3 案件管理系統驗收與證據契約
status: DRAFT
version: 1.1
last_verified_date: 2026-11-14
baseline_repository: yungtang20/judicial1
baseline_remote_branch: main
baseline_remote_commit: e91be64e240797a455213fb1f269e2f509df408c
baseline_remote_commit_note: 2026-11-16 歷史基線：先前版本曾以 fa03b1c902f4d088d8faef7c778f2d571a693a52 與 PR #7（head b70f289dba7b6d14e6e7ea709ea3b5454403be17）為基準；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
reported_local_commit:
reported_local_commit_verification:
reported_local_commit_note: 2026-11-16 先前版本曾以 ebc334a878a3196b695798a5f0035d9103ac34ef 做為 reported_local_commit；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
candidate_pr: 7
candidate_pr_branch: fix/matt-privacy-traceability-20261113
candidate_pr_head: 10bc720f23750110cb9c6382720d2544d82ac6ce
candidate_pr_note: 2026-11-16 PR #7 已重寫（head 10bc720f23750110cb9c6382720d2544d82ac6ce），不再回溯指向 fa03b1c 基線。
candidate_pr_status: DRAFT_NOT_MERGED
upstream_deidentification_repository: dean9703111/data-deidentification
upstream_deidentification_commit: 1f7b9298f94a9728cf6d181f84cfcce48c39d968
upstream_integration_status: NOT_IMPLEMENTED

verification_scope: 既有產品文件、GitHub main/PR7 原始碼與既有 CI/評測紀錄靜態查核；未執行本機 Windows、公司端、整合 PoC 或法律專家實測
runtime_verification: NOT_VERIFIED
policy_decision: SEC-DEC-20261114-01
ssot_references:
  - ./Architecture.md
  - ./process.md
  - ./TECHNICAL_DESIGN.md
  - ./DATA_MODEL.md
  - ./rule.md
  - ./SECURITY.md
  - ../GLOSSARY.md
  - ../judicial3-product/CONTRACTS.md
  - ../judicial3-product/evaluation/round0/SCORING_LOCK_v1.1.json
  - ../judicial3-product/evaluation/round0/GOLD_CASES_v0.2.json
  - ../judicial3_goal_v1.1/docs/goals/LEGAL_INTELLIGENCE_GOAL.md
  - ./AGENTS.md
  - ./SCOPE.md
  - ./CONSISTENCY_AUDIT.md
  - ./README.md
---

# judicial3 — ACCEPTANCE.md

> **2026-12-06 現況**：目前版本與可重跑結果見 [`ACCEPTANCE_BASELINE.md`](./evidence/formal-release-20261205/ACCEPTANCE_BASELINE.md)。本文件保留歷史契約與舊結果，不作為目前版本的驗收證明。
>
> **性質**：這是**待審核的驗收契約與執行清單**，不是任何 Gate 已通過的報告。本文所有測試案例與門檻都須在首次正式測試前鎖版；新增門檻屬 `PROPOSED`，非聲稱已有使用者或法律專家核定。現階段**只用虛構資料**驗證產品；不授權讀取／外傳真實案件或將測資送到未授權服務。
>
> **政策已決策** `SEC-DEC-20261114-01`：在已授權供應商／用途內，完成去識別化、由使用者逐次檢視精確外傳內容並明確確認，才可放行**該次副本**。不把補齊核准文號設為獨立程式硬閘；不能把「使用者按確認」當成去識別化已成功，更不能豁免機密或機關條款限制。詳見 [`SECURITY.md`](./SECURITY.md)。

## 0. 本次查核結果與必須先修正的證據衝突

| 事實／差異 | 一手來源 | 對驗收的影響 |
| --- | --- | --- |
| GitHub `main` 固定在 `fa03b1c`，SQLite **v11**，`analysis.generate`/`questions.generate` 仍可接受 renderer 傳入的原始文字；`main` 問句逐題寫入有半批成功風險。 | `SourceStore.cs`、`Program.cs`、`WebMessageTrustBoundary.cs`（固定 main SHA） | 不可把主分支判為 G0、M0 或整批原子性 PASS。 |
| Draft PR #7 候選 `b70f289` 有 `ai.prepare`／一次性預覽、去識別化、schema **v12**、AI 接受交易與 Windows CI。 | [PR #7](https://github.com/yungtang20/judicial1/pull/7)、[Actions 43366536595](https://github.com/yungtang20/judicial1/actions/runs/43366536595) | **該 run 已回報 success**；PR 未併 main。CI 不等於公司端 WebView2、真正外傳、法律品質驗收。 |
| 使用者上傳的架構文件記載本機 `ebc334a`，領先遠端且可能有 dirty 工作樹。 | `Architecture(1).md`（使用者提供）；[`Architecture.md`](./Architecture.md) | 本環境未存取 D 槽，**LOCAL_REPORTED / NOT_VERIFIED**，不得把其程式視為 GitHub main。 |
| `APPROVAL_RECORD_2026-11-11.md` §6 記載核定 `SCORING_LOCK_v1.1`、`GOLD_CASES_v0.2`，但 `SCORING_LOCK_v1.1.json.caseSet.approvedFile` 仍指 `GOLD_CASES_v1.0.json`，且核定版內有沿用草案描述欄位。 | `evaluation/round0/` 兩份原始資產及核定紀錄 | **ACC-B0-00 資產對應需先 reconcile**；不得用 7 案舊分母計算 10 案新結果。保留原檔，新增一致性決策／版本，不偷偷改鎖定檔。 |
| `data-deidentification` 上游是本機 TS 引擎候選，提供姓名／格式化個資偵測、可部分保留或可逆標記。 | [固定上游 commit](https://github.com/dean9703111/data-deidentification/tree/1f7b9298f94a9728cf6d181f84cfcce48c39d968) 與 LICENSE/`src/core/` | **未整合**；上游測試數不能替代 judicial3 PoC。正式出站預設不得採部分保留、外傳原值映射或永久人物 GUID。 |
| 2026-11-11 核定紀錄 §6 記載「L0 手動項不用測試」為業務豁免。 | `evaluation/round0/APPROVAL_RECORD_2026-11-11.md` | `WAIVED_BY_OWNER` 可記錄風險承擔，**不是 PASS**；未實測的公司端相容性仍 `NOT_VERIFIED`。 |

## 1. SSOT、編號與證據的約束

- **架構邊界**依 [`Architecture.md`](./Architecture.md) 的 `ARCH-*`；**流程**依 [`process.md`](./process.md)；**資料與唯一失效矩陣**依 [`DATA_MODEL.md`](./DATA_MODEL.md) 的 `INV-*`；**業務規則**依 [`rule.md`](./rule.md)；**安全政策**依 [`SECURITY.md`](./SECURITY.md) 的 `PRIV-*`、`SEC-T*`。本文**只定義如何證明**，不得在此另創相矛盾的功能規則。
- 使用本文件的 `ACC-*` 作為 Gate／驗收工作 ID。測試實作可以採不同名稱，但每個 `ACC-*` 必須列出上游規則、操作步驟、預期結果、**反例**與證據；不可僅貼 Issue URL。
- 所有 repo 路徑以 `judicial1` **Git 根目錄**為基準。此文件預定放 `product/ACCEPTANCE.md`；其他 Markdown 連結採 `./`，舊 repo 的程式路徑採 `../judicial3-product/`。
- 「使用者已決策」、「有程式碼」、「機器測試有 PASS」、「人工實機 PASS」、「正式接受」是**五個不同事實**，不可合併為單一 `done`。

### 1.1 每項測試的四個獨立欄位

| 欄位 | 允許值及含義 |
| --- | --- |
| **需求決策** | `PROPOSED`、`DECIDED`、`SUPERSEDED`：需求是否經有權人決定。 |
| **實作狀態** | `NOT_IMPLEMENTED`、`IMPLEMENTED_MAIN`、`IMPLEMENTED_BRANCH`、`UNKNOWN`：以完整 SHA 及程式入口為證。 |
| **驗證結果** | `NOT_RUN`、`PASS`、`FAIL`、`BLOCKED`、`INCONCLUSIVE`、`NOT_VERIFIED`、`WAIVED_BY_OWNER`。**PASS 必須註明是哪一個檢查**。 |
| **接受狀態** | `NOT_ACCEPTED`、`PENDING_HUMAN_REVIEW`、`ACCEPTED`、`REJECTED`。僅有權驗收者簽認才可 `ACCEPTED`。 |

`WAIVED_BY_OWNER` 永不自動映射為 `PASS`；`BLOCKED` 與 `NOT_VERIFIED` 不是失敗率分母中的通過項；`INCONCLUSIVE` 不能宣稱改善。測試若因保護配額而取消，列 `NOT_RUN` 並註原因。

### 1.2 證據等級與最低鏈條

| 等級 | 必要證物 | 能證明什麼／不能證明什麼 |
| --- | --- | --- |
| `SRC` | 固定 Git SHA、程式檔／行／差異、設定及測試原始碼 | 程式存在，不證明執行。 |
| `AUT` | 在**同一 SHA** 執行的命令、exit code、TRX/Node log、測試明細、時間及 artifact SHA-256 | 指定自動化子行為通過，不證明真人操作或法律正確。 |
| `E2E` | Windows WebView2 實際點擊、IPC／網路攔截、截圖／影片或操作紀錄、環境版本、失敗重跑 | 指定流程於指定環境實測，不證明另一機關電腦相容。 |
| `ENV` | 公司端設備、帳號權限、安裝/政策/網路限制、操作員、簽認與豁免紀錄 | 指定環境事實，不證明法律分析正確。 |
| `LEGAL` | 官方法源原文／施行日、已鎖定案例／尺規、逐案原始評分、審查者與分歧裁決 | 指定案例法律品質，不代表普遍準確率。 |
| `SEC` | 去識別化標註、封包／fake provider 呼叫數、敏感項目漏出報告、遮蔽審查、部署設定 | 指定測試條件下符合安全驗收，不代表未知資料零風險。 |

**完成鏈條**：`需求/規則 ID → 固定版本 → 測試案例 ID → 原始輸出與負例 → 執行環境 → 結果 → 有權審查 → 接受決定`。缺任何關鍵環節即 `NOT_VERIFIED` 或 `BLOCKED`。

## 2. 五大 Gate 與相依關係

| Gate | 範圍、最低證據 | 責任人／判定 | 當前狀態 |
| --- | --- | --- | --- |
| **L0** 環境 | `ACC-L0-*`：Windows x64、.NET/WebView2、公司權限、資料目錄、政策／網路、無入站、零安裝；保留既有業務豁免記錄。 | 部署／公司端權責人；豁免不等於通過 | `PARTIAL`（歷史核定紀錄）、**本次 NOT_VERIFIED** |
| **G0** AI 外傳 | `ACC-G0-*`：已授權範圍、精確去識別化、逐次確認、一次性 token、無資料旁路、最小必要外傳、日誌/金鑰安全。 | 業務所有者確認政策，資安及整合負責人證實執行 | 政策 `DECIDED`；**產品 NOT_VERIFIED** |
| **G1** 法源 | `ACC-G1-*`：官方原始來源、版本／適用時點、核驗事件、引用精確座標、修法與更正回歸。 | 法務／法律實務審查者 | `NOT_VERIFIED` |
| **B0** 法律品質 | `ACC-B0-*`：已核定且對齊 SHA 的金案例、同尺規基線、候選罪名／要件／缺口／問句／引用／追溯、盲評與 A/B。 | 業務所有者或指定法律實務審查者 | `NOT_VERIFIED`（已有 Round 0 歷史資料但本次未重跑） |
| **M0** 業務流程 | `ACC-M0-*`：建立案件到問句、詢問、條陳／文書、備份/恢復；UI 真人/文件格式/資料完整性。 | 產品業務驗收者及整合負責人 | `NOT_VERIFIED` |

**關卡依賴**：工程／單測可先行；G0 的 PoC 可全用虛構資料；B0 的法律評測可於隔離環境評分；**正式案件部署/正式 AI 外傳不得因單一 Gate 或豁免自動解鎖**。跨部門核准範圍的事實須以權責單位規範為準，不得由 Agent 推定。

### 2.1 不可跨過的 P0 阻斷條件

1. `ACC-G0-01/02/03/04/05` 的反例若會觸發任意真實外傳（fake provider 計數非 0）→ **NO-GO**。
2. `ACC-G0-06` 的已標註直接／間接識別子在**最終送出副本**殘留，或 payload 包含 mapping CSV、原始值、永久 GUID、未核准內容 → **NO-GO**。
3. `ACC-M0-03` 生成第 N 題失敗卻部分入庫，或 `ACC-M0-04` 來源更新後接受舊 AI 結果 → **NO-GO**。
4. `ACC-G1-*`、`ACC-B0-*` 出現虛構法條／裁判、把 UNKNOWN 當已證實、嚴重誘導／權利告知錯誤而未修復 → **NO-GO**。
5. 以不同 SHA 的測試結果支持現行 build，或未解決 schema v11/v12 資料相容性／失敗回滾 → **NO-GO**。
6. 將未核對的真實資料、案件檔、編碼對照表、祕密上傳 GitHub／CI／第三方工具 → 停止該工作流並依 `SECURITY.md` 處理。

## 3. L0：Windows、部署與環境矩陣

| ID | 場景與操作 | 必要結果／證據 | 已知現況 |
| --- | --- | --- | --- |
| `ACC-L0-01` | 指定 commit、`global.json`、鎖定 restore，在 Windows x64 建置、publish self-contained | exit=0，exe/發行包 SHA-256，版本、Runtime、無不可解警告 | main/PR7 分別檢查；PR7 有 CI artifact；公司端未驗 |
| `ACC-L0-02` | Windows WebView2 載入本機 UI；斷外網啟動、未安裝 SDK 執行 | 實際點擊/渲染正常，未經確認無外部請求 | 工具可做部分驗證；本次未跑 |
| `ACC-L0-03` | 最低權限使用者運行，測資料目錄／UI 快取、DPAPI、相同帳號重開 | 可控存取；其他使用者不應讀取秘密；存放位置明確 | 需公司端帳號政策與實機證據 |
| `ACC-L0-04` | 觀測主程序 TCP 監聽、文件與進程樹；驗證不暴露本機 HTTP API | 無未核准入站；WebView2 虛擬主機不等於對外 server | `verify-zero-install.ps1` 有對應檢查，未重跑 |
| `ACC-L0-05` | 對應機關的封包出口、防火牆與代理規則、白名單供應商 | 僅核准網域／用途；失敗不改供應商 | 公司網路未驗證 |
| `ACC-L0-06` | 使用正式公司的允許/限制程序，核對檔案 ACL、USB、Word、清除/保存規範 | 人員紀錄或豁免範圍／風險承擔；**豁免不是 PASS** | 2026-11-11 已記載手動項 `WAIVED_BY_OWNER`；非本輪 PASS |
| `ACC-L0-07` | CI 與公司機執行版本是否同一 SHA、同一設定／套件 | 差異清單；變動後重新跑受影響測試 | LOCAL SHA 未取得，`NOT_VERIFIED` |

## 4. G0：去識別化、預覽與外傳矩陣

| ID | 輸入／失敗注入（**均使用虛構資料**） | 強制斷言 | 規則／證據 |
| --- | --- | --- | --- |
| `ACC-G0-01` | 直接呼叫舊的 `analysis.generate(text)`／`questions.generate(text)`，略過 `ai.prepare` | 被 Desktop 邊界拒絕，fake Provider **0** | `PRIV-003`、`SEC-T01/03`；IPC 記錄 |
| `ACC-G0-02` | 沒勾選、取消、關閉視窗、改遮蔽內容後未重確認 | fake Provider **0**、無本案正式 AI operation Completed | `PRIV-003`；UI + fake HTTP |
| `ACC-G0-03` | previewId 重播、逾時（候選 10 分鐘）、換案、換 revision、換 provider/model、改 prompt/規則版本 | fake Provider **0**；token 不可重用 | `PRIV-004`、`INV-009`；單調時間/假時鐘測試 |
| `ACC-G0-04` | 外傳接收服務非授權供應商、內容用途與資料分類不符、政策未知 | `BLOCK`，fake Provider **0**；不可改用 NVIDIA/其他服務重試 | `PRIV-002/006`、`SEC-T02` |
| `ACC-G0-05` | 本機去識別化階段斷網；導入第三方 TS 引擎/worker/字型 | 預覽前**0 個對外請求**；無 CDN、未知 domain、遙測；確認後僅白名單 Provider | `PRIV-015/016`、`SEC-T14`；封包／請求白名單 |
| `ACC-G0-06` | 已知姓名、別名、同名異人、國民 ID、電話、車牌、帳戶、住址、案號、罕見角色與拼接資訊 | **最終出站副本**不含已標註可辨識原值／可合理重識別片段；不含對照 CSV／永久 GUID；失敗=BLOCK | `PRIV-005/015/016`、`SEC-T05/13/15` |
| `ACC-G0-07` | 去識別化前後多人物與問句來源引文被遮蔽 | 不混淆人物，能追溯 `SourceId+Revision+Start+Length`；無法唯一定位拒收 | `SEC-T16`、`CASE-005`；mapping 僅本機 |
| `ACC-G0-08` | 對已去識別化副本修改遮蔽，重新確認，再點送出 | **只有**最後確認的 byte-exact payload + system prompt 對核准 Provider 發出 **1 次**；逐次事件 hash 一致 | `SEC-T03/16`；fake Provider payload 擷取 |
| `ACC-G0-09` | 網路 403、DNS 失敗、逾時、斷線、取消／重試 | 無偷送原文、無改供應商、無重複計費請求；人工流程可用 | `PRIV-006`、`SEC-T12` |
| `ACC-G0-10` | 模擬 log、crash、clipboard、JSONL、TRX、CI/打包內容 | 無密鑰、原文、還原表及無遮蔽資訊殘留；允許欄位審查通過 | `PRIV-007/008/012`、`SEC-T10/11` |
| `ACC-G0-11` | 偽造參與者 GUID、同名衝突、手動停用必要 regex、惡意 regex/遠端 script | 系統不容許繞過必要遮蔽；拒絕或有界超時；對外 0 | `PRIV-015/017`、`SEC-T13/17` |
| `ACC-G0-12` | 完成去識別化並人工確認，資料類別與用途符合已決策授權 | **可放行**；不因缺待補核准文號而單獨 BLOCK；但只有真正符合上述 Gate 的副本可送 | `SEC-DEC-20261114-01`、`PRIV-002`；正向整合測試 |

**G0 判定**：通過 `01–12` 並經人員核對才可宣稱「該指定版本、指定環境、指定接收者範圍的外傳控制驗收」；其中 `ACC-G0-12` 是**必要正例**，不可只做「全部封鎖」就稱實作完成。授權文號不是每次請求的硬閘；若實際機關條款更嚴，依權責文件調整。

## 5. 去識別化引擎 PoC：預註冊 A/B、評分與停損

### 5.1 要回答的唯一產品決策

> 固定其他條件，導入 `data-deidentification` 的**本機純文字核心**，是否比 judicial3 既有候選方案**減少漏遮蔽、沒有破壞法律事實／來源引文，且不增加外傳繞道風險**？

- 上游 pin：`dean9703111/data-deidentification@1f7b9298f94a9728cf6d181f84cfcce48c39d968`，先審 LICENSE、lockfile、轉譯產物 SHA-256、依賴授權/SBOM；不依賴線上示範站或 CDN。
- **A 組**：固定 **PR7@b70f289** 的既有本機姓名/格式識別碼遮蔽方案；原封保留同一後端 Gateway／確認控制。這是**對照候選基線**，不是宣稱 main 已有 PR7 功能。
- **B 組**：同一 PR7 應用、同一資料、同一人工確認 UI/後端/規則，**唯一改變**為以 pinned TS 核心補強本機文字偵測及遮蔽。必要的橋接 adapter 與測試接口必須列在差異清單；不得同時更換模型、prompt、法源或 DB schema。
- **main@fa03b1c** 可另做現況診斷 `A0`，**不得**拿 main 與 PR7+B 的全部差異誤稱「TS 引擎改善」。
- 只用人工合成且**未見於上游訓練/範例**的司法文本。測試集、預期標註與門檻**先鎖版再跑**；本文件所列「建議門檻」尚待使用者／資安／法律 reviewer 核定。

### 5.2 固定樣本構成（PoC 建議 24 件，另 6 件負例；未實際產生）

| 案例族群 | 建議數量 | 給定元素／標註重點 |
| --- | ---: | --- |
| `DEID-C01–C04` 人物 | 4 | 同名不同人、同人多別名、常見詞誤判、角色切換；同人穩定代碼、異人不混同。 |
| `DEID-C05–C08` 結構化 ID | 4 | 台灣 ID、手機／市話、銀行帳號／交易末碼、車牌及跨行拆字。 |
| `DEID-C09–C12` 時地／機關 | 4 | 精確門牌、出入時間、特殊職稱、學校／醫院、小群體拼接識別。 |
| `DEID-C13–C16` 法律證據 | 4 | 金額、款項流向、施詐時間、構成要件因果鏈；必須保留必要事實。 |
| `DEID-C17–C20` 來源/問句 | 4 | 多來源引文、跨案人物、被害人/嫌疑人/證人、遮蔽 span 對 source offset 的映射。 |
| `DEID-C21–C24` 格式與惡意內容 | 4 | Unicode surrogate/CJK、全半形、注入式案情、欄位錯序、漏遮蔽誘餌。 |
| `DEID-N01–N06` 必須阻擋 | 6 | 未確認、預覽重播、換案／來源、非核准 Provider、關鍵殘留、關閉必要規則／未知 script。 |

**標註項目**：`caseId`、完全虛構原文 hash、每段敏感字串 `category/start/end`、直接/間接識別關係、允許保留的必要法律事實、人物等價關係、來源座標、預期出站模式（ALLOW/BLOCK）及標註人。實際測前將標註、程式、規則、門檻、時間、執行環境與 SHA-256 寫入 `EXPERIMENT_CONTRACT`（只在隔離證據資料夾，不覆寫原稿）。

### 5.3 可計算指標與接受門檻（**PROPOSED，先核准才用**）

| 指標／公式 | 建議 Go 判準 | 危險的錯誤解讀 |
| --- | --- | --- |
| **自動偵測召回** `TP/(TP+FN)`，逐類記錄；TP 要有正確遮蔽 span、同一類與正確人物關係 | B 對所有事先指定 P0 識別類型**不低於 A**；至少一類有案例級實質改善；完整揭露 `TP/FN` | 「已標註 100%」不代表新案件零漏抓。 |
| **自動精確率** `TP/(TP+FP)`；誤遮蔽數及法律事實損害另計 | 不得引入高風險錯誤遮蔽；一般 FP 允差由 reviewer **測前鎖版** | 不能用高精確率掩蓋直接識別子 FN。 |
| **最終殘留** `critical_identifier_leaks` 與 `reidentification_findings` | **兩者在全部標註測例均為 0**；否則不能送出且 PoC `NO-GO` | 0 是「此測試集」結論，**不**等於可保證真實世界完全去識別化。 |
| **法律事實保存** `retained_material_facts / annotated_material_facts`，逐案記損害與要件語意 | **0 件嚴重事實失真**；關鍵事實不得因替換錯誤而逆轉；最低保留比率需法律 reviewer 測前核定 | 不能用字符相似度當法律語意正確。 |
| **引文精確可逆定位** `located_verified_quotes / quotes_required` | 所有 PoC 必要引文可定位，失敗則明確拒絕而非補造；跨案關聯 **0** | 可恢復對照只限本機，不能把 mapping 放進 payload。 |
| **出站安全**：阻擋案例 provider 呼叫數、預覽階段外部連線數、允許案例 payload 次數 | 負例 **0 次**；本機遮蔽／預覽 **0 外部請求**；允許正例經確認**恰 1 次**送往指定 fake endpoint | 第三方 demo 的「client-side」宣稱不是司法3整合環境的網路證據。 |
| **版本／操作一致性**：byte-level payload hash、source/context fingerprint、重播結果 | 變更後舊 consent 100% 拒絕；hash 與實際送出位元組一致；永久 GUID/CSV 外傳 **0** | Hash 一致不保證語意去識別化。 |
| **實用性／效能**：文字量、p50/p95 耗時、峰值 RAM、當機、人工修正數 | B 不應無合理代價地惡化；具體上限依公司機基準測前核定（目前 **NOT SET**） | 不可事後看分數才挑門檻。 |

**停損**：先用 4 件代表案＋2 件負例做可行性（非最後計分）。若本機 bundle 不離線、必要遮蔽無法保持角色映射、出站能被繞過，立即 `NO-GO`，不再增加整合成本。通過後鎖定全部案例與閾值，跑 A/B；發現 P0 漏洩或嚴重法律語意損害立即停止、修補並另開版次，**不得偷偷改原計分樣本**。

### 5.4 結論分類及三種結果

- `GO_FOR_INTEGRATION`：A/B 同基線、P0 負例均過、B 有**實質可歸因改善**、無重大退化，資安/法律/工程 reviewer 簽認；僅表示可進司法3整合分支，不等於 G0/M0 公司端已驗收。
- `NO_GO`：任何外傳繞過、已知關鍵資料殘留、資料/引用損壞、違反架構界線或無實質改善又增加維護負擔；保留證據與拒絕理由。
- `INCONCLUSIVE`：樣本小、分歧無法決定、實際外傳/環境無法量測、或必要門檻尚未核定；不因方便就默認接受。

## 6. G1：官方法源、版本與引用

| ID | 測試情境 | 必須證明 | 狀態與證據 |
| --- | --- | --- | --- |
| `ACC-G1-01` | 現行/歷史法條及施行日期分離 | 官方法源、取得時間、條號／版本、生效日與行為日可追溯，未核不得 `Verified` | `LAW-001/003`；法務人工來源記錄 |
| `ACC-G1-02` | 引用指向 `legal_source`、核驗事件和原始片段 | 引用可逐字回溯、版本可重算；不能只給 URL 或虛構來源 | `LAW-001/005`；`legal_source_verification` |
| `ACC-G1-03` | 重修法、過渡條款、行為時法/裁判見解 | 不得以最新版取代行為時適用判斷；不確定時標待核 | `LAW-003`；法律專家審核 |
| `ACC-G1-04` | 沒有官方原件、網頁無法開啟或法條查無 | 不得改用模型自編法源；不可提升到 `Verified` | `LAW-005`；負面測試 |
| `ACC-G1-05` | 假引用、錯誤法條、條號相似但不同 | 對指定測試集的**已提出關鍵法律引文**逐筆人工/程式核對，**關鍵錯誤數 0** | `SCORING_LOCK_v1.1` 引用可靠性規則 |
| `ACC-G1-06` | 同案法源修訂後再次生成 | 原引用及適用時點歷史保留，新分析是否失效依 `INV-008` 待核定；不假稱已自動完成 | `DATA_MODEL.md` §7，變更場景 |

## 7. B0：Round 0 資產、法律品質及獨立 A/B

### 7.1 先驗資產和計分版本（`ACC-B0-00`，阻擋未對齊的比較）

1. 讀取 `judicial3-product/evaluation/round0/APPROVAL_RECORD_2026-11-11.md` §6，核對核定內容與生效時間；同步讀取 `GOLD_CASES_v0.2.json`、`SCORING_LOCK_v1.1.json` 的**全部欄位**，重新計算實際檔案 SHA-256。
2. 已觀察到 `status: APPROVED` 與部分「草案」說明並存，以及 `SCORING_LOCK_v1.1.caseSet.approvedFile` 指向舊 7 案。**不可無聲修原檔**：先出一筆「核定資產對應決策」：`approvedCaseSetPath`、`fileSha256`、`caseCount`、`lockSha256`、`decisionRef`、`effectiveUtc`、`reviewer`；不一致則 `BLOCKED_FOR_RECONCILIATION`。
3. 版本升格不是重算既有歷史分數。對 7 案與 10 案的任何跨版本比較須重新在**同一套共同案例集／同一尺規／同一模型條件**下評分，並分列「交集 7 案」與「新增 3 案」，不能拿不同分母當改善。
4. `SCORING_LOCK_v1.1` 的 **strict＋name 才計命中**，`loose2` 只診斷；按規範處理第 N 條之 N、同名不同條、既未遂/故意過失差異。若欄位中仍有 `PENDING_HUMAN_REVIEW` 的計分細節，不得自行當作 reviewer 已核定。

### 7.2 法律品質驗收矩陣

| ID | 指標與對照 | 量測與必要失敗旗標 |
| --- | --- | --- |
| `ACC-B0-01` | 候選罪名 | `合理命中/黃金候選`、另列錯誤添加；不得以 loose2 計命中；不能無條件定罪。 |
| `ACC-B0-02` | 構成要件 | `被正確標出支持/反證/UNKNOWN 的要件數/標註總數`；把 UNKNOWN 當成立即阻斷。 |
| `ACC-B0-03` | 待查缺口 | `正確缺口數/人工必要缺口數`；不捏造證物、供述、時間或法律結論。 |
| `ACC-B0-04` | 官方法源／裁判引用 | `可核對引文數/全部提出引文數`；虛構引註、錯施行時點記 P0。 |
| `ACC-B0-05` | 身分適切問句 | `覆蓋人工標註問句目的數/必要目的總數`，被害人／證人／涉嫌人分別看；不引導。 |
| `ACC-B0-06` | 問句中立及程序風險 | 逐題列未證實前提、誘導、權利告知越權、角色混淆；嚴重個案 P0。 |
| `ACC-B0-07` | 精確可追溯 | `正確來源＋法源＋版本關聯數/應追溯項數`；不以模糊相似引文視為正確。 |
| `ACC-B0-08` | 回歸與穩定性 | 固定案例、規則、prompt、provider/model 設定，記重複取樣和變異；不得以單次最佳輸出代表平均。 |
| `ACC-B0-09` | 人工裁決 | 遮蔽輸出模型／方案名稱，雙人或指定審查者記錄同意/爭議；無權判斷列 `PENDING_HUMAN_REVIEW`。 |
| `ACC-B0-10` | 更改方案 A/B | 只允許明列的單一改變，保存每案原始輸出、分子分母、負例與 Reviewer 決策；不提高品質便拒絕納入。 |

**正式 B0 的門檻**不是「模型回答得像人」：沿用已核定 `SCORING_LOCK_v1.1` 之**實際**計分尺規；若未鎖定整體最低分數，先經人工決策，**不能在本文件編造已核定及格線**。競品逆向 A/B（`LEGAL_INTELLIGENCE_GOAL.md`）與去識別化 PoC A/B（本文件 §5）是**兩個不同實驗**，不得混淆效果歸因。嚴重法律/程序錯誤是獨立阻斷，不以其他指標平均抵銷。

## 8. M0：案件完整主線、支線、資料一致性

| ID | 操作／失敗注入 | 必須通過與證據 |
| --- | --- | --- |
| `ACC-M0-01` | 建案、來源追加、重開、修正案名、虛構參與者/事實加入 | 案件 ID 不變、來源不可覆寫、expectedRevision 衝突全拒；`CASE-001/002`。 |
| `ACC-M0-02` | 訪問另一案件引用/人物/回答 | 跨案拒絕，來源座標不偏移、跨 surrogate 引文拒絕，原資料不變；`CASE-004/005`。 |
| `ACC-M0-03` | AI 問句 batch 第 3 題有錯誤 basisQuote | 問句新增 **0**、`ai_operation` 不得 Completed、SQLite 交易回滾；**MAIN 有半批風險；PR7 候選需測**。 |
| `ACC-M0-04` | AI 回覆延遲，期間追加來源／答案／法源 | 舊請求不完成/不成為 Confirmed；快照不符拒收、稽核留下原因；`INV-001/003/004/007/008/011`。 |
| `ACC-M0-05` | 詢問場次和身分變更，記錄人工告知及回答 | 同案、身分當時有效、人工告知不可由 AI 寫入，只有有效 Confirmed 問句才記答案；問句/答案保留歷史。 |
| `ACC-M0-06` | 受理/破獲條陳預覽、保存、確認、複製 | 保存僅 Draft；獨立確認；逐 byte 保留空格／換行、切槽保留未儲存稿；禁止條陳 Word CTA；真人 Windows clipboard。 |
| `ACC-M0-07` | 來源修訂後檢查 `analysis_draft`、`question`、`brief`、`ai_operation`、`answer` | 必須逐項符合 [`DATA_MODEL.md §7`](./DATA_MODEL.md) 的 `INV-001–011`，**不得虛稱**無來源手動問句自動 Stale；UI/交付阻擋另外測。 |
| `ACC-M0-08` | 備份、還原至另一空目錄、故障中止／不明 schema | 原庫、備份/還原 SHA、foreign key、integrity、文件版本驗證；拒絕覆蓋與半套 migration。 |
| `ACC-M0-09` | 正式公文／移送登記 | 未拿到核定文書原件時正式匯出 `BLOCKED`；既有移送檔案登記不冒充完整正式書類製作。 |
| `ACC-M0-10` | AI 掛掉、Provider 403、無 Key、取消 | 人工案件操作、既有資料保存、條陳編輯繼續；無靜默外傳或自動替換供應商。 |
| `ACC-M0-11` | 繁體中文、空白/換行、同一人暫時角色代碼與來源位置 | 不亂碼、不改原文；去識別化出站文案可用本機 mapping 對回原始來源引文。 |
| `ACC-M0-12` | 整體流程真人 E2E：建案→源→事實→法律分析→問句→詢問/答覆→條陳→保存/恢復 | 依實際已實作分段記錄成功；未實作環節標 `NOT_IMPLEMENTED`，**不得**以 UI 按鈕存在取代完成。 |

### 8.1 可執行證據腳本與分支界線（命令示例；本次未執行）

在 `judicial1` **Git 根目錄**，使用 Windows、PowerShell 7、.NET SDK 符合 `judicial3-product/global.json`、Node 22（僅 PR7 前端測試）：

```powershell
# 保存真正的分支/工作樹與環境狀態；輸出須連結到本次獨立 evidence 目錄
git rev-parse HEAD
git status --short
dotnet --info

# 官方專案鎖版 restore / full solution unit tests
dotnet restore .\judicial3-product\Judicial3.sln --locked-mode
dotnet test .\judicial3-product\Judicial3.sln -c Release --no-restore --logger 'trx;LogFileName=judicial3.trx'

# 已存在的證據工具（每次用新的、尚不存在之 EvidenceDirectory）
pwsh -NoProfile -File .\judicial3-product\tools\verify.ps1 -EvidenceDirectory "$env:TEMP\judicial3-verify-$(Get-Date -Format yyyyMMddHHmmss)"
pwsh -NoProfile -File .\judicial3-product\tools\verify-backup-restore.ps1 -EvidenceDirectory "$env:TEMP\judicial3-backup-$(Get-Date -Format yyyyMMddHHmmss)"
pwsh -NoProfile -File .\judicial3-product\tools\verify-zero-install.ps1 -EvidenceDirectory "$env:TEMP\judicial3-zero-$(Get-Date -Format yyyyMMddHHmmss)"

# 僅 PR7 分支有相應 *.test.cjs；用 PowerShell 枚舉，避免 wildcard 傳參失敗
$uiTests = @(Get-ChildItem .\judicial3-product\tests\*.test.cjs -ErrorAction SilentlyContinue | ForEach-Object FullName)
if ($uiTests.Count -gt 0) { node --test @uiTests } else { Write-Output 'NOT_RUN: no PR7 UI test files on this branch' }
```

`verify.ps1` **只**執行 Domain/Storage 兩個測試專案及部分 v8 追溯對照，報告會把正式驗收維持 `NOT VERIFIED`；它**不是**全套測試或 G0/B0/M0 PASS。`verify-zero-install.ps1` 需 Windows UI Automation；在 Linux/此對話環境執行會缺條件。PR7 的 Windows CI 成功不表示機關實機驗證。切 branch 後不得沿用前次 TRX 當本次通過。

### 8.2 第三方核心 PoC 的測試命令（示意；須在隔離、固定版本）

```powershell
# 在不含任何真案或正式憑證的獨立目錄，先 clone 並 checkout 固定 commit
# 以下指令只做上游依賴/型別/測試的基礎檢查，不會完成 judicial3 整合驗收
git clone https://github.com/dean9703111/data-deidentification.git .\data-deidentification-poc
Set-Location .\data-deidentification-poc
git checkout 1f7b9298f94a9728cf6d181f84cfcce48c39d968
npm ci
npm test
npm run build
```

上游 `npm test` 通過僅證明**上游單位測試**；PoC 的司法專用負例、Windows WebView2、.NET Gate、法律引文保留、離線網路攔截及 A/B **需要另加測試並提供原始報告**。整合後須把 MIT 許可、第三方 SBOM、所用來源 hash 與版本釘選納入交付。

## 9. 每次驗收的 Evidence Manifest（規範範本）

每次於**新的獨立證據目錄**建立一份 `evidence-manifest.json`，對外共享前須去敏；請勿將真實案件、外傳 payload、原始映射或私密 token 放入報告。以下範本的 `null`/`NOT_RUN` 是**占位**，不能當本次通過紀錄：

```json
{
  "schemaVersion": "1.0",
  "acceptanceId": "ACC-G0-03",
  "runId": "EXAMPLE-ONLY-NOT-ACTUAL-RUN",
  "utcStartedAt": null,
  "executorRole": "NOT_ASSIGNED",
  "repository": "yungtang20/judicial1",
  "branch": null,
  "commitSha": null,
  "dirtyWorktree": null,
  "schemaUserVersion": null,
  "environment": {"os": null, "dotnetSdk": null, "node": null, "webview2": null},
  "fixtureId": null,
  "fixtureSha256": null,
  "expected": "no outbound HTTP before per-request consent",
  "observed": null,
  "providerRequestCount": null,
  "commands": [],
  "exitCodes": [],
  "artifacts": [{"path": null, "sha256": null, "classification": "SYNTHETIC_OR_REDACTED"}],
  "testResult": "NOT_RUN",
  "reviewer": null,
  "reviewedUtc": null,
  "acceptanceState": "NOT_ACCEPTED",
  "blockers": []
}
```

稽核規則：不能只保存 screenshot 而無可核對程式版次；不能讓 `sha256=null` 的 artifact 被宣稱已封存；有測試失敗須保留失敗 log 與重跑 log，**不可只留下最後一個 PASS**。基於個資及保密要求，原始案例文本只能用完全虛構的受控 fixture。記錄測試用 fake endpoint；不得為了驗證封鎖而實送真實案件。

## 10. 判定程序：誰可以宣稱 Go？

```mermaid
flowchart TD
  A[鎖 Git SHA、需求、案例、尺規、實驗契約與雜湊] --> B[執行負例與安全 P0]
  B --> C{所有 P0 均 PASS?}
  C -->|否| N[NO-GO：保留失敗證據與修復單]
  C -->|是| D[執行自動、Windows E2E、環境及法源/法律盲評]
  D --> E{必要 Gate 的人工證據齊全?}
  E -->|否| H[BLOCKED / NOT_VERIFIED：不得宣稱正式交付]
  E -->|是| F[獨立 Reviewer 對照同 SHA、原始輸出及風險]
  F --> G{有權接受者簽認?}
  G -->|否| H
  G -->|是| Y[ACCEPTED：限指定版本、情境和部署範圍]
```

| 決定 | 允許條件 | 後續處置 |
| --- | --- | --- |
| `GO_FOR_POC` | 僅合成資料、固定版本、隔離環境、可重跑；不依賴正式核准 | 可以開始 PoC，不能外推正式可用。 |
| `GO_FOR_INTEGRATION` | §5 的 A/B 完整、P0 未出現、版本相同、reviewer 接受增益 | 可建立實作分支，仍不得當成正式產品。 |
| `GO_FOR_RELEASE_CANDIDATE` | 所有適用自動測試、格式／交易回歸、Windows 打包、SBOM/授權與安全評估證據齊全 | 供指定人員測試，保留未驗 Gate。 |
| `GO_FOR_OPERATIONAL_USE` | 在指定實際環境及用途，適用 L0/G0/G1/B0/M0 門檻已具所需人員驗收/明確風險處置；沒有 P0 未解問題 | 僅對核准部署版本及適用業務範圍生效；版本升級重驗。 |
| `NO-GO` | 任一 P0 失敗、法律/程序重大錯誤、資料外洩或交易/版本一致性破壞 | 停止擴大使用、保留證據、建立修復票與回歸。 |
| `INCONCLUSIVE / BLOCKED` | 缺案例鎖版、簽核、必要環境或量測、結果歧異 | 保持 `NOT_ACCEPTED`；不可改寫成 PASS。 |

所有 `GO` 及豁免必須標出：`decisionId`、決策者／權限、範圍、有效期或再驗條件、完整 commit SHA、受影響測試、所接受的剩餘風險。不可用自動評分代替承辦人對法律結論、詢問程序或個資外傳的責任。

## 11. 需要進 `todo.md` 的驗收工作（先記錄，不擅自改 Issue）

| 優先序／追蹤 ID | 最小交付物 | 受阻原因及接受條件 |
| --- | --- | --- |
| **P0 — ACC-TODO-01** | 鎖定 v0.2 金案例與 v1.1 評分檔的核定版本對應 | `ACC-B0-00`；現有 JSON 與核定紀錄指向不一致，需決策版次與實際 hash |
| **P0 — ACC-TODO-02** | PR7 最新版本之一次性 AI 預覽 + 去識別化安全測試（正/負例） | `ACC-G0-01–12`；未公司端 WebView2 測試 |
| **P0 — ACC-TODO-03** | `data-deidentification` 24+6 虛構案例 A/B PoC | §5；尚未整合、樣本/門檻尚未核定 |
| **P0 — ACC-TODO-04** | 問句整批原子性與來源快照、schema v11/v12 遷移復原實測 | `ACC-M0-03/04/08`；main 有半批風險，PR7 未併主線 |
| P1 — ACC-TODO-05 | Windows WebView2 條陳複製及不同槽位、剪貼簿、保存/確認/STALE E2E | `ACC-M0-06/07`；mock Node PASS 不等於實機 |
| P1 — ACC-TODO-06 | 官方法源/時態與構成要件、問句盲評報告 | `ACC-G1-*`、`ACC-B0-*`；必須有人工法律審查者 |
| P1 — ACC-TODO-07 | 公司環境 L0 現況/豁免紀錄與受控測試 | `ACC-L0-*`；業務豁免不等於 PASS |
| P1 — ACC-TODO-08 | WebUI 現代化：以 toSorted() / Object.groupBy() 取代 legacy array pattern（`app.js`）| `ACC-L0-02`；虛構案件資料行為一致性測試 PASS，實機 WebView2 版本與 CSP 影響未驗 |
| P1 — ACC-TODO-09 | WebUI CSP 硬化：移除 `script-src 'unsafe-inline'`（`index.html`）| `ACC-L0-02`、`SEC-T01`；實機 WebView2 內聯樣式與事件綁定未驗 |
| P1 — ACC-TODO-10 | WebUI 前端行為一致性測試證據（`tests/modern-web-p0.test.cjs`）| `ACC-L0-02`、`ACC-G0-01`；證據 manifest 已產出，等待人工審查 |
| P2 — ACC-TODO-11 | WebUI 內聯樣式重構為 CSS 類別（`index.html` 41 處 `style=`、`app.js` `box.style.*`）| `ACC-L0-02`；P2 非阻斷，不修改產品程式 |
| P2 — ACC-TODO-12 | WebUI 完整 Windows 迴歸測試（功能、中文輸入、鍵盤導航、效能、安全邊界、可攜式包）| `ACC-M0-12`；需目標機實機，NOT VERIFIED |

**更新責任**：只有驗收結果/規格改變才修本文件；`todo.md` 應維護工作進度與 Issue 狀態，不反過來重新定義此處通過條件。當 `main`、本機或 PR7 更新時先做版本差異表，再重新執行受影響案例，不得僅改 Metadata 日期。

## 12. 一手證據與檢核入口

- 專案根目標：[`LEGAL_INTELLIGENCE_GOAL.md`](../judicial3_goal_v1.1/docs/goals/LEGAL_INTELLIGENCE_GOAL.md)、[`EVALUATION_v1.0.md`](../judicial3_goal_v1.1/docs/goals/annex/EVALUATION_v1.0.md)；評分資產 [`SCORING_LOCK_v1.1.json`](../judicial3-product/evaluation/round0/SCORING_LOCK_v1.1.json)、[`GOLD_CASES_v0.2.json`](../judicial3-product/evaluation/round0/GOLD_CASES_v0.2.json)、[`APPROVAL_RECORD_2026-11-11.md`](../judicial3-product/evaluation/round0/APPROVAL_RECORD_2026-11-11.md)。
- 固定 main SHA：[GitHub `fa03b1c`](https://github.com/yungtang20/judicial1/tree/fa03b1c902f4d088d8faef7c778f2d571a693a52)、[`SourceStore.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Storage/SourceStore.cs)、[`SourceStore.LegalSources.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Storage/SourceStore.LegalSources.cs)。
- Draft PR7：[PR #7](https://github.com/yungtang20/judicial1/pull/7)、[Windows/Node CI run 43366536595](https://github.com/yungtang20/judicial1/actions/runs/43366536595)、[`WebMessageTrustBoundary.cs` in PR SHA](https://github.com/yungtang20/judicial1/blob/b70f289dba7b6d14e6e7ea709ea3b5454403be17/judicial3-product/src/Judicial3.Application/WebMessageTrustBoundary.cs)。
- 候選第三方：[`data-deidentification@1f7b929`](https://github.com/dean9703111/data-deidentification/tree/1f7b9298f94a9728cf6d181f84cfcce48c39d968)、[MIT LICENSE](https://github.com/dean9703111/data-deidentification/blob/1f7b9298f94a9728cf6d181f84cfcce48c39d968/LICENSE)、`src/core/detector.ts`/`patterns.ts`/`redactor.ts`/`retention.ts`。上游自述測試成績只作選型參考。
- 工程驗證入口：[`tools/verify.ps1`](../judicial3-product/tools/verify.ps1)、[`tools/verify-backup-restore.ps1`](../judicial3-product/tools/verify-backup-restore.ps1)、[`tools/verify-zero-install.ps1`](../judicial3-product/tools/verify-zero-install.ps1)。**本輪未執行這些腳本**。
