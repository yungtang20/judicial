# 案件管理系統｜專案減法重整審計（SIMPLIFICATION_AUDIT）

- 日期：2026-11-19
- 盤點對象：`yungtang20/judicial1`
- 盤點 HEAD：`cd76100`（本機 `main`，已推送 `origin/main`）
- UI 需求基準：《案件管理系統_UI全面改版_ask-matt本地AI施工交接_20261118.md》（使用者 Downloads 提供，未入版控）
- 性質：唯讀盤點；本檔只記錄事實、判斷與施工順序，不含新架構提案

## 0. 盤點事實

### 0.1 Git 工作樹與分支

`git worktree list` 共 7 個工作樹，只有主工作樹在 `main`：

| 路徑 | HEAD | 分支 | 判定 |
| --- | --- | --- | --- |
| `D:/工作用/judicial` | `cd76100` | `main` | 主線，乾淨 |
| `C:/Users/.../judicial-citations` | `5567553` | `feat/citation-normalizer` | 既有工作樹，不動 |
| `C:/.../judicial3-handoff-.../restore-fix` | `925a779` | `fix/matt-fix02-restore-verifier-20261118` | 既有工作樹，不動 |
| `C:/.../judicial3-handoff-.../restore-lf` | `c1d7d02` | `fix/matt-restore-verification-20261118` | 既有工作樹，不動 |
| `C:/.../judicial3-handoff-.../worktree` | `925a779` | detached | 既有工作樹，不動 |
| `D:/工作用/judicial-six-stage-20261116` | `221a272` | detached（locked） | 不動 |
| `D:/工作用/judicial-six-stage-v13-fixture` | `521a884` | detached（locked） | 不動 |

主工作樹盤點前 `git status --short` 為空；本輪只在主工作樹新增本審計檔。

### 0.2 PR 現況（`gh pr list` 實查）

| PR | 狀態 | 標題 | 判定 |
| --- | --- | --- | --- |
| #62 | MERGED | 正式定名「案件管理系統」 | 已落地；main 已含 |
| #61 | OPEN Draft | 修復合成資料備份還原驗證 | 驗證工具修正，疊在 #59 上 |
| #59 | OPEN Draft | 有匯入憑證但工作區缺失 | 疊在 #58 上，GitHub Actions 帳務阻擋 |
| #58 | OPEN Draft | 舊案件資料搬遷保護檢查 | 疊在 #57 上 |
| #57 | OPEN Draft | 條陳預覽依來源版本 | 疊在 #56 上 |
| #56 | OPEN Draft | Windows 11 免安裝可攜版 | 疊在 #55 上 |
| #55 | OPEN Draft | WebView2 對話框與頁籤無障礙 | 疊在 #54 上（分支鏈實際為 native-inquiry） |
| #54 | OPEN Draft | SQLite schema v16 工作區 | 疊在 #53 上 |
| #53 | OPEN Draft | 案件管理介面與 SQLite 核心整合 | 疊在 main，`mergeable=UNKNOWN` |
| #52 | MERGED | WinForms 工作流程測試版 | 已落地 `case-manager-preview/` |
| #7 | OPEN Draft | 舊 AI 資安／引文追溯票 | 歷史分支，非本輪 |

`gh issue view 60`：GitHub Actions 因帳務／支出額度被拒分配 Runner（annotations 明載 payments failed 或 spending limit），**不是測試 failure**。因此任何 GitHub CI 結果都只能是 `BLOCKED`，不得記為 PASS 或 FAIL。

### 0.3 本機可驗證能力（實查）

| 工具 | 版本 | 用途 |
| --- | --- | --- |
| .NET SDK | `10.0.403`（win-x64） | `dotnet build` / `dotnet test` / `dotnet run` |
| Node | `v24.17.0` | `node --check` / `node --test` |
| PowerShell | `7.6.9` | 既有驗證腳本 |
| WebView2 Runtime | `C:/Program Files (x86)/Microsoft/EdgeWebView/Application` 存在 | 桌面 UI 啟動前提 |

`judicial3-product/Directory.Build.props` 設定 `RestorePackagesWithLockFile=true`，各專案均有 `packages.lock.json`；`judicial3-ci.yml` 使用 `dotnet restore Judicial3.sln --locked-mode`。**上輪把 `--locked-mode` 從根 README 移除是錯誤，本輪還原。**

---

## 1. 保留項目及理由

| 項目 | 檔案／範圍 | 理由 |
| --- | --- | --- |
| 產品核心與 SQLite 權威資料 | `judicial3-product/src/*`，`Storage/SourceStore.cs`（`SchemaVersion=15`） | 目前唯一有 migrations、備份快照、跨案隔離與測試的核心；不得另造第二套持久化 |
| WebView2 案件 UI 與命令邊界 | `Judicial3.Desktop/ui/*`、`Program.cs`、`WebMessageTrustBoundary.cs` | 唯一已接核心的 UI；命令白名單與來源檢查是安全邊界 |
| AI 出站逐次確認（fail-closed） | `modal-egress-preview`、`ai.prepare`/`ai.send`、`PrivacyGateway`、`AiGateway`、`EgressTicket` | 已符合 SEC-DEC-20261114-01；UI 重排不得繞過或刪除 |
| 隱私假名化與還原拒猜 | `Judicial3.Privacy/Pseudonymizer.cs`、`UnknownTokenException` | 已測試的 fail-closed 行為；不得以簡化為名放寬 |
| 備份／還原（不覆蓋現行資料） | `backup.*` 命令、`BackupSqliteToNewFile`、`tools/verify-backup-restore.ps1` | 已驗證 16/16；資料安全不可退 |
| 來源版本與 STALE 標記 | `SourceStore.*`、`analysis.runs`、`ai-preview-ui.test.cjs` | 法律可追溯性的核心；保留 |
| 現有 Node UI 行為測試 | `tests/ai-preview-ui.test.cjs`、`analysis-runs-ui.test.cjs`、`modern-web-p0.test.cjs` | 便宜、可在無瀏覽器環境重跑；作為 UI 重排回歸底線 |
| xUnit 測試與 `tools/verify.ps1` 等驗證工具 | `judicial3-product/tests/*`、`tools/*` | 既有證據鏈；不重寫 |
| `L0/` 可行性工具 | `L0/` | 公司端可行性檢查用途明確，與產品 UI 分離；保留但不擴充 |
| `product/six-stage/SIX_STAGE_SPEC.md` | 規格 | 現行 V0 切片規格；保留為需求來源 |
| `docs/adr/0001`、`0002` | ADR | 決策邊界；ADR 0002 要求 TW 技能包不進 remote，須維持 |
| 機關範本檔（root 與 `docs/reference-forms/1141211附件-下達版/`） | `.doc/.docx/.pdf/.xlsm` | 未來的全域「附件／常用／婦幼」內容來源；不得刪 |
| 正式名稱「案件管理系統」 | 入口文件、UI 標題 | PR #62 已決；舊代號只保留技術識別字 |

---

## 2. 建議停止擴充項目及理由

| 項目 | 現況 | 停止理由 | 後續（需另行核准） |
| --- | --- | --- | --- |
| `case-manager-preview/`（WinForms 第二套應用） | 18 檔、約 2,100 行，已併 main（PR #52）；自帶 `cases.json`、`PrivacyEngine`、`LocalBackup`、`CaseFolderService`、`DraftWordExporter`、`QuestionScaffolder`、`ApprovalGate` 與獨立 CI | 與 `judicial3-product` 重複實作同一業務：兩套儲存、兩套假名化、兩套備份、兩套問句；維護負擔加倍，且兩邊行為已開始分叉（preview 只模擬外傳，product 有真 gateway） | 停止新功能；功能對照後併入 product 或標退役；刪除需使用者另行核准 |
| PR #53～#59 疊床式分支鏈 | 每層 base 是前一 Draft，`#53` 仍 `UNKNOWN`，`#59` 無綠燈 CI | 合併順序一改就全鏈重工；CI 帳務 BLOCKED 期間無法驗證 | 凍結新增層數；先確認 #53 是否仍要落地，其餘待 rebase 決策 |
| `product/*.md Sea 規格全集`（SCOPE/Architecture/TECHNICAL_DESIGN/DATA_MODEL/rule/SECURITY/ACCEPTANCE/todo/CONSISTENCY_AUDIT） | 57 檔，front-matter 仍記 `e91be64`、schema v11/v12、PR #7 | 與程式（schema v15、main `cd76100`）不一致；再擴充只會擴大錯誤權威 | 停止新增；本輪只在審計標記，不批次改寫（避免擴散） |
| `judicial3-product/README.md` 的功能描述 | 仍寫 Gemini／NVIDIA 兩家、schema v13、「尚無完整 Privacy Gateway」 | 程式已有 `LightVelaClient`、`EgressProviders` 三家白名單、`PrivacyGateway`、schema v15 | 停止以其為現況依據；待 UI-01 後最小更正 |
| 根目錄散落範本檔 | 20 餘個 `.doc/.docx/.pdf/.xlsm` 直接放 repo root | 與程式碼混放、難區分「機關參考範本」與「本案證物」；正是需求 11 要分流的兩類 | 停止再把新範本丟 root；待 UI-05 建分類清單（搬移需核准） |
| `Legal-Skills-Taiwan/` 上 remote | 目前依 ADR 0002 僅本機 | 上游 CC BY-NC-ND；散布即違反 | 維持停止，不得打包或推送 |

---

## 3. 待整合功能與資料安全風險

### 3.1 待整合（已有程式、尚未進入正式 UI）

| 功能 | 已有實作 | 正式 UI 現況 | 風險 |
| --- | --- | --- | --- |
| 案件清單／搜尋 | `case.list`（回傳 `caseId/name/stage/updatedAt`） | 只有頂部 `<select id="case-selector">`；無左側清單、無可收合 | 案件多時難操作；與需求 4 不符 |
| 人物管理 | `participant.list/add`、UI 區塊在「詢問與筆錄」內 | 無獨立「人物」頁籤 | 承辦人需先進詢問頁才看到人物；與需求 3 不符 |
| 文件／證據來源 | `document.list`、`document.register_transfer`、`case.scan_files`、`case.open_folder`、`photo.scan`/`photo.export` | 分散在「來源與事實」「條陳匯出」「相片紀錄表」三頁籤 | 同一案件文件四處入口；與需求 3、13 不符 |
| 附件（機關範本） | repo 已有 `docs/reference-forms/1141211附件-下達版/` 與 root 範本 | **完全沒有 UI 入口**；無 command 可列出／開啟 | 需求 11 未實作；承辦人只能離開程式找檔 |
| 案件來源／案號／簡要案情 | 無 schema 欄位；`CaseFieldKeys` 只有 `accept_date, offense, handler, archived, photos` | 建案 modal 只有「案件名稱」 | UI-02 直接 BLOCKED；現在無法記錄需求 5 的最少必要資料 |
| 案件流程動態呈現 | `stage` 由卷證掃描推導（Created/Accepted/Solved/Transferred） | 以固定四節點 stepper 呈現，視覺上像 Gate | 與需求 6 衝突；會誤導承辦人「必須照順序」 |
| 法律分析頁的精簡整合 | `analysis.*`、`candidate.*`、法源 manifest、`review-items` | 功能存在但頁面仍是長表單＋多容器；法源引用未集中在同一頁籤 | 需求 9、10 的「候選罪名→法條→要件→缺口→待查」動線不完整；UI-04 待做 |
| 條陳版本／正式文件分流 | `BriefStore`（Draft/Confirmed）、`document_version`、ADR 0001 | 條陳在「條陳匯出」頁籤、照片另頁；無「文件」單一頁籤 | 需求 13 的分流在 UI 上不可見；易把草稿當正式 |
| 第二次筆錄／新來源版本 | PR #57（未併）、`BriefStore` 已支援版本 | main 尚無「新來源→待確認草稿」的 UI 提示 | 承辦人可能沿用舊確認版；法律內容過期風險 |

### 3.2 資料安全風險（依嚴重度）

1. **高：預覽與正式紀錄混用。** 目前 `case-manager-preview` 的 `cases.json` 未加密、ZIP 未加密，且與 product SQLite 並存於同一 repo/同一臺機器。若承辦人誤開 preview 並輸入非虛構資料，無 fail-closed 防線。→ 停止擴充 preview；啟動時維持「僅虛構」警語；不得把 preview 資料路徑指向正式資料。
2. **高：AI 外傳 gate 只在 product。** preview 的 `PrivacyEngine` 只做本機遮蔽與「模擬傳送」，沒有 `PrivacyGateway` 的逐次票據、provider 白名單、payload SHA-256 比對。若日後把 preview 的「模拟傳送」誤接真 provider，等於繞過 gate。→ 禁止在 preview 接任何真 provider；正式 AI 只能走 product 的 `ai.prepare → 人工確認 → ai.send`。
3. **中：UI 重排可能誤刪安全元件。** PR #55 的原生 `<dialog>`、Esc 取消、roving tabindex、來源過期防送出，是資安／無障礙修正。UI-01 只搬 DOM 與改名，不動 `modal-egress-preview` 的欄位、勾選與停用邏輯，並以既有 `ai-preview-ui.test.cjs` 回歸。
4. **中：案件切換未清空前一案暫存。** `app.js` 以全域陣列保存 `currentSources/currentParticipants/...`；若切案只更新標題而沒重載，會跨案顯示。UI-01 必須在切案時重設為空並重新 `*.list`，且以 A/B 兩虛構案測試「B 畫面無 A 資料」。
5. **中：附件與本案證物混權限。** 需求 11 明定不得混合。UI-01 只建「附件」唯讀入口並標 `NOT_IMPLEMENTED`，不把本案檔案搬進附件頁。
6. **低：設定頁搬為全域後，備份還原作用域。** 備份／還原是全域操作，本來就不綁單案；搬到「設定」頁反而更正確。需保留「還原不覆蓋現行 DB」文案與既有命令。
7. **低：文件頁承載照片與條陳。** 照片寫入 `case.field.set photos`，條陳走 `brief.*`；兩者都按 `caseId` 隔離 toc，已有 storage 測試。UI 只做容器合併，不改資料歸屬。

### 3.3 與程式不一致的文件（只標記，不本輪批次改寫）

| 文件 | 不一致處 | 實際 |
| --- | --- | --- |
| `product/*.md`（11 份）front-matter | `baseline_remote_commit: e91be64` | `main` = `cd76100` |
| `product/DATA_MODEL.md`、`SECURITY.md`、`ACCEPTANCE.md` | schema v11/v12、PR #7 | `SchemaVersion = 15` |
| `judicial3-product/README.md` | 只有 Gemini／NVIDIA；schema v13；尚無 Privacy Gateway | `LightVelaClient`、三家白名單、schema v15、`PrivacyGateway.cs` 已存在 |
| 根 `README.md` | 目錄表未提 `case-manager-preview/` | 已併 main（PR #52） |
| `docs/agents/*` | 未反映 #53～#62 的堆疊狀態 | 以 GitHub 實況為準 |

---

## 4. 最小施工順序及相依關係

只列與「回到已確認產品需求」直接相關的切片；每片先紅後綠，不新增抽象層。

```
UI-01 導覽骨架（本輪）
  ├─ 全域選單：案件 / 附件（常用、婦幼）/ 設定
  ├─ 左側可收合案件清單＋搜尋（取代 case-selector 下拉）
  ├─ 五頁籤：案件資料 / 人物 / 詢問筆錄 / 法律分析 / 文件
  ├─ 移除固定四階段 stepper；保留由卷證推導的 stage 徽章（僅顯示，不當 Gate）
  ├─ 文件頁＝存卷狀態＋條陳（Draft/Confirmed）＋移送書登記＋相片紀錄
  ├─ 設定頁＝機關資料＋AI 設定＋備份/還原＋條陳格式（原 system-settings 全搬）
  ├─ 附件頁＝常用/婦幼 兩清單入口；本輪標 NOT_IMPLEMENTED（無後端清單命令）
  └─ 切案隔離：清空前案暫存→重載本案；預設回首頁籤「案件資料」；記住各案最後頁籤
UI-02 快捷建案（BLOCKED：需 schema 新欄位 source/case_number/summary）
UI-03 人物＋詢問筆錄雙欄（依 UI-01；需確認 participant/場次資料足不足）
UI-04 法律分析精簡頁（依 UI-01、UI-03 的已確認問答接口；先標 NOT_IMPLEMENTED 的段落）
UI-05 文件＋全域範本附件（依 UI-01、UI-03、UI-04；需先把 root 範本分類成 常用/婦幼）
UI-06 Windows 11 實機 E2E（依 UI-01～05；GitHub Actions 帳務解除或本機替代）
```

相依與界線：

- **UI-01 不動 schema、不動 C# 命令。** 只重排既有 DOM、加 view 切換、加案件清單渲染；所有既有 `call()` 命令與參數不變。
- **UI-02 被 schema 阻擋。** `CaseFieldKeys` 只有 5 個鍵，`case.create` 只收 `name`；若先做表單，資料會無處可存。必須先加欄位（migration + 測試），才做 UI。
- **UI-03 需先確認場次模型。** 現有 `participant` 有角色，`question/answer` 有 target；若無「場次」實體，需先定義，否則雙欄只能做單場。
- **UI-05 需先做範本分類清單。** root 與 `docs/reference-forms/1141211附件-下達版/` 的檔案未標 常用/婦幼；未分類前不得做「附件」寫入。
- **#53～#61 與 UI-01 的關係：** UI-01 只基於 `main`（`cd76100`），不 merge 任何 Draft PR；避免把未驗證的 SQLite v16／搬遷邏輯混進 UI 切片。若 #53 後續要落地，UI-01 的 DOM 變更需再 rebase 一次。

---

## 5. 已有證據與尚未驗證事項

### 5.1 已有證據（本輪實查）

| 證據 | 內容 |
| --- | --- |
| Git | `main = cd76100`；7 個工作樹；主工作樹乾淨 |
| PR | #62 MERGED；#53～#59、#61 OPEN Draft；#52 MERGED |
| Issue | #60：GitHub Actions 帳務／額度阻擋，非測試失敗 |
| 工具鏈 | .NET SDK 10.0.403、Node 24.17.0、PowerShell 7.6.9、WebView2 Runtime 存在 |
| 原始碼 | `SourceStore.cs:12` `SchemaVersion = 15`；`CaseFieldKeys = [accept_date, offense, handler, archived, photos]`；`case.create` 只讀 `name` |
| UI | `index.html`：6 個 tab key、固定 stepper、`case-selector` 下拉、建案 modal 僅名稱、無附件入口 |
| 重複 | `case-manager-preview/PrivacyEngine.cs` vs `Judicial3.Privacy/Pseudonymizer.cs`；`LocalStore`(cases.json) vs `SourceStore`(SQLite)；獨立 CI workflow |
| 測試 | main 有 3 個 Node UI 測試（vm + stub DOM）與 xUnit 專案；`webview2-ui-behavior.test.cjs` 只在 PR #55 |
| 文件 | `product/*.md` 11 份 front-matter 仍指 `e91be64`；`judicial3-product/README.md` 描述落後程式 |
| 授權 | ADR 0002：TW 技能包僅本機、不得上 remote |

### 5.2 尚未驗證 / 本輪不宣稱

| 項目 | 狀態 | 原因 |
| --- | --- | --- |
| GitHub Actions 綠燈 | **BLOCKED** | Issue #60 帳務阻擋；不得以 0 steps 當 PASS |
| 公司 Windows 11 實機、WebView2、Office 範本 | NOT_VERIFIED | 無機關授權設備與範本 |
| #53～#59 各分支的實際行為 | NOT_VERIFIED | Draft 鏈未合併；本輪不 checkout、不重跑 |
| `case-manager-preview` 功能等價性 | NOT_VERIFIED | 只做靜態比對；未逐項實機對照 |
| 真實案件資料 | 禁止 | 全程僅虛構資料 |
| UI-01 之後的 UI-02～UI-06 | NOT_STARTED | 相依未解除（schema、場次、範本分類） |

### 5.3 本輪 UI-01 驗收標準（依交接文件）

- 全域選單唯一：案件／附件（常用、婦幼）／設定；無左側功能導覽、無法律資源全域選單。
- 左側可收合案件清單＋搜尋；右側當前案件；案件清單與頁籤不重複功能樹。
- 五頁籤：案件資料／人物／詢問筆錄／法律分析／文件；開案預設案件資料。
- 移除固定四階段 stepper 與重複功能入口。
- 切 A/B 兩虛構案：B 不顯示 A 的人物、筆錄、分析、文件；鍵盤可操作。
- 既有安全閘門（外傳預覽、逐次確認、取消、fail-closed）與備份／還原、STALE、Word 版型不退化。
- 證據：本輪 commit SHA、實際程式截圖、逐項對照、切案隔離測試、回歸測試、命令／結果／失敗原因；GitHub Actions 標 BLOCKED。
