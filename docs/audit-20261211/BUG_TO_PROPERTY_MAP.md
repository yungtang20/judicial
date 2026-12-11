# Bug→屬性測試映射（摘要版，2026-12-11）

來源：`docs/audit/root-diagnosis/DEFECT_REGISTER.md`（D-001～D-015 多為未修缺口，不列已修）、
`GAP_REGISTER.json` CLOSED 項、`git log --grep=fix`（HEAD 歷史 160 筆）。
現況：全域零屬性測試框架（本輪前）；以下「屬性」欄皆為待建，本輪僅落地 Privacy 一組（見末）。

## 七類對照（錨點與優先級）

| 類別 | 代表修復 | 現有覆蓋（範例式） | 屬性性質（框架） | 優先 |
|---|---|---|---|---|
| 狀態機 | `b71e268e` 來源推進 supersede；F-03 問句 STALE；GAP-031 證據事件失效；GAP-043 正式入口 STALE；GAP-024 三態分離；GAP-042/044 法源未核驗誤標 VERIFIED；GAP-027 追問停止 | 各有單一情境測試（`SourceStoreTests.cs:71`、`QuestionStaleTests.cs:24`、`PoliceReviewTests.cs:29` 等） | ∀操作序列：推進後舊版 Pending 必 Superseded、已連結問句必 Stale 且歷史不變、未核驗項次必不 VERIFIED、權利/空答後不再追問、輪數≤上限（FsCheck） | P0 |
| 隱私外傳 | `748689d5` fail-closed 矩陣；`7be29bd6` GUID 假名；`de1f2886` 歧義拒絕；`90ee922c` 一次性票據；GAP-038 E2E 金鑰守衛 | `PolicyTests.cs:65-149`、`EgressTicketTests.cs` 含重用/併發範例；GAP-038 **無專屬測試** | ∀baseline 組合不符⇒拒絕且 HTTP=0；∀操作序列每次送出至多一次（FsCheck）；GAP-038：∀(allow,provider,model) 未允許⇒金鑰 null（FsCheck，工具碼 `Phase3E2E.cs:1106`） | P0 |
| 原子性 | AUD-02 第 k 題失敗整批拒絕（`a1f51a33`）；GAP-043 失敗注入；來源寫入失敗回滾 | `QuestionReferencePolicyTests.cs:23`、`OfflineLegalResearchFlowTests.cs:104` | ∀批次與失敗位置：落庫增量恆 0；∀非法字串插入：revision 與狀態與呼叫前相同（FsCheck＋故障注入生成器）；GAP-031 交易中途失敗目前無測試 | P0/P1 |
| Schema 遷移 | `a23aafab` v11 欄位；`90ee922c` v13；行尾雜湊（`36693eba`/`2bc63147`）；GAP-002/004 | `MigrationAndGuardTests.cs:138,151,197` 個別版本範例 | ∀欄位子集：新建必全欄、部分必拒且不變、遷移冪等；∀行尾變體正規化後雜湊一致；∀高版本必 fail-closed（FsCheck） | P0/P1 |
| 法域殘留 | `6db9a66b` CIT-001/002；`37a544cf` JUR/FM/ZH | 僅 golden（`run_evals.py` 對現有技能檔）；無 Python 單測 | ∀植入未查核條號/禁用詞/簡體的文字必報對應規則碼；標待核必不報（Hypothesis） | P1 |
| 問句連結 | GAP-009 焦點對應要件；`f102575e` 三身分不串擾；`a1f51a33` 座標精確；`8af10b36` 離線完整性 | `QuestionFocusPromptTests.cs:9`、`QuoteVerificationTests.cs:15` | ∀要件組合 prompt 焦點恰為輸入集合；∀座標 VerifySourceQuote 恰回原文切片、錯案/錯版必拒（FsCheck）；JS 離線覆蓋率恰為集合（fast-check） | P0/P1 |
| 備份還原 | GAP-037 工具簽章漂移；`511e6934`/`2b8c87a6` ZIP/SHA（preview）；還原政策 | `RestorePolicyTests.cs:97,128`、`SnapshotTests.cs:15` | ∀DB 圖：備份∘還原恆等；∀目標狀態（live/非空/垃圾）必拒或隔離且原檔雜湊不變；∀封存篡改必拒（FsCheck） | P0/P1 |
| UI 接線（附） | GAP-032 巢狀藏頁籤；GAP-033 信任邊界漏契約；GAP-035 egress 元素缺失 | `modern-web-p0.test.cjs:54-89` 靜態集合測試 | GAP-033 已是集合屬性雛形；生成 call/contract 名稱對強化（fast-check）P2；其餘 golden 為主 | P2 |

## 目前根本沒有測試的 P0（優先補）

1. GAP-038 `GuardExternalAiKey`（僅工具碼，無單元測試）。
2. GAP-010 Python `disclosed_to` ↔ C# `TraceQuestion` 差分對照（契約未對齊：無 person_id/disclosed_to 欄，
   未揭露證據會被標已揭露）——先對齊契約再加差分屬性（FsCheck＋Hypothesis）。
3. GAP-031 交易中途失敗注入（現僅成功路徑 `EvidenceEventTests.cs:21`）。

## 只適合 golden／範例（不適合屬性化）

GAP-001/018/020/021/022 法源存在性與主體語義、行為時法（temporal_rule 未定義）、
GAP-026「全部 WITHHELD」假陽性（需正反例基準）、GAP-028 治理規則文字、D-001/007/013 人工審查與實機；
GAP-034/039 一次性 UI 未定義函式（E2E 冒煙比屬性經濟）。

## 本輪落地（PoC）

- 引入 FsCheck 3.6.0（`Directory.Packages.props` 中央版本＋Privacy.Tests lock 檔同步）。
- 新增 `PseudonymizerPropertyTests` 3 條：往返恆等＋原文不外洩＋token 不共用（對應 `7be29bd6`）；
  同實體異原文必拒（`de1f2886`）；跨案還原必拒。Privacy.Tests 15→18 全通過。
- 推行順序（下一階段）：PolicyEngine 矩陣（純函數、輸入域小）→ FollowUp 停止序列 →
  QuoteLocator 座標 → 遷移冪等/保全 → lint_tw Hypothesis 變異 → fast-check JS 離線覆蓋。
  每條屬性須先以舊範例測試證明「能抓原 Bug」（red on revert），再入主線。

## 第二階段落地（2026-12-11 續）

已入主線（本分支）的屬性，由單一 PoC 擴為六組：

| 組 | 性質 | 對應 Bug/缺口 | 驗證 |
|---|---|---|---|
| Privacy（第一階段） | 往返恆等/不外洩、歧義拒絕、跨案拒絕 ×3 | `7be29bd6`、`de1f2886` | Privacy.Tests 18/18 |
| Policy 矩陣 | 全組合 oracle（含 I-03 新守衛）×1 | `748689d5`、GAP-024 | Ai.Tests 149/149 |
| QuoteLocator | 首現＋逐字相等 ×1 | `a1f51a33` | 同上 |
| SourceReference | 邊界提取/越界/切 pair ×3（並抓出末尾代理項真 bug 已修） | `a1f51a33` | Domain.Tests 15/15 |
| FollowUp 分類 | 可移除字元變形不變、權利不隱藏、純移除字元恆 Empty ×3 | GAP-008/027 | Legal.Tests 158/158 |
| lint_tw Hypothesis | 未查核必 CIT-001、標待核必豁免（cite_ok＋端到端）×4 | `6db9a66b` | pytest 4 passed（本地，`tools/test_lint_tw_property.py`） |
| JS fast-check | 覆蓋完整性＋排序 ×1（300 runs） | `8af10b36` | `node 02_評測/property_test.js` PASS（`package.json` 新增 fast-check@3） |

仍缺：GAP-038 單元屬性、GAP-010 Python↔C# 差分（契約未對齊）、GAP-031 故障注入、
EgressTicket 序列狀態機屬性（現有範例覆蓋重播/併發，序列生成器待建）、JS 側 FollowUp 引擎高階狀態機屬性。
