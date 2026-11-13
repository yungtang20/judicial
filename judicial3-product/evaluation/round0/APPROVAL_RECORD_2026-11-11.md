# APPROVAL_RECORD_2026-11-11.md

**核定行為**：使用者（業務所有者）於 2026-11-11 對話確認「**Gemini／AI 外傳已獲機關正式核准**」，並確認「完成授權」範圍＝AI 外傳正式核准。無紙本文件隨附；本紀錄為稽核依據（沿用 2026-11-10 紀錄之形式）。
**前版**：`APPROVAL_RECORD_2026-11-10.md`（保留未動）。本紀錄**取代**其中兩項狀態陳述：(a)「補齊前 ApprovalBaseline 標記 `PROVISIONAL`」→ 改為程式碼內的 `ApprovalBaselineStatus.FormalPendingFields`；(b)「機關核准文件 → ApprovalBaseline」由「未取得、真實案件維持 BLOCK」→ 改為「核准已確認、真實案件可通行、僅文件欄位待補」。
**對應票**：`.scratch/surgical-refactor/issues/10-stoploss-archive-baseline.md`

## 1. 核定效果

1. **ApprovalBaseline 由 PROVISIONAL 轉正式骨架**：核准本身已確認，baseline 即刻具效力；僅「核准文號、核准條件、條款版本、條款雜湊」四欄待補，並在程式碼中明確可列舉（`MissingFields`）。
2. **真實案件路徑解 BLOCK**：`PolicyEngine.Decide` 於 baseline 非 null 且未過期時回 `AllowApproved`（行為與既有實作一致，未放寬）。
3. **出站控制不變**：真實文字仍全數經 Privacy Gateway（假名化 → 預覽 → 政策判定 → 精確還原）；provider 白名單仍為 `generativelanguage.googleapis.com` 與 `integrate.api.nvidia.com`；CN 域名／服務禁令不變。
4. **條件從嚴原則沿用**：取得正式核准文件後，若文件條件較本次確認嚴格，**以文件為準**。

## 2. 程式碼變更（本次建立之骨架）

檔案：`src/Judicial3.Ai/ApprovalBaseline.cs`（唯一變更檔；`PolicyEngine` 判定邏輯未改）

| 項目 | 內容 |
| --- | --- |
| `ApprovalBaselineStatus` | 新增列舉 `{ FormalPendingFields, Formal }`；`FormalPendingFields` 承接原文件標記 `PROVISIONAL` 的角色 |
| `PendingPlaceholder` | `"PENDING"` 常數：待補欄位的哨兵值（空字串亦視為待補） |
| `PendingFieldNames` | 待補欄位清單：`DocumentNumber`、`ApprovalConditions`、`TermsVersion`、`TermsSha256` |
| `MissingFields` / `Status` | 依欄位值動態計算；`MissingFields.Count == 0` ⇔ `Status == Formal` |
| `AgencyApprovedSkeleton(DateOnly expiresOn, IReadOnlySet<string>? allowedDataClasses = null)` | 2026-11-11 正式骨架工廠：approver 記為「機關正式核准（業務所有者 2026-11-11 確認，文號待補）」，其餘待補欄位寫入 `PENDING` |
| `ApprovalConditions` | record 新增**選用**參數（置於末位，預設 `""`）；既有呼叫端（含 `PolicyTests`）不受影響 |
| `IsPendingValue` | 空白或 `PENDING` 皆視為待補的判定helper |

## 3. 待補欄位（**使用者待辦**）

| # | 欄位（程式碼名） | 意義 | 現值 | 補齊來源 |
| --- | --- | --- | --- | --- |
| 1 | `DocumentNumber` | 核准文號（機關正式文號） | `PENDING` | 機關核准文件 |
| 2 | `ApprovalConditions` | 核准條件：人工覆核要求、日誌範圍、保存期限等 | `PENDING` | 核准文件條款 |
| 3 | `TermsVersion` | 條款版本（服務條款／資料處理條款版次） | `PENDING` | 核准文件所引條款文本 |
| 4 | `TermsSha256` | 條款雜湊（條款文本 SHA-256） | `PENDING` | 文件到手後計算並登錄 |

- `ExpiresOn`（有效期限）**不列為 `PENDING` 欄位**：`AgencyApprovedSkeleton` 由呼叫端傳入；文件到手後以文件所載有效期間校正，並另開版次（不覆寫本紀錄）。
- 補齊方式：以核准文件摘要更新 baseline 並將 `Status` 轉為 `Formal`；`MissingFields` 空清單即完成。
- 補齊前後 `PolicyEngine` 行為**相同**（核准已確認，故真實案件可通行）；`Status` 僅供治理與稽核呈現，不作為阻擋條件。

## 4. 同次確認事項

| 事項 | 內容 | 證據 |
| --- | --- | --- |
| 公司機 EXE 已實際運行正常 | 使用者陳述「有在公司運行過 exe，一切正常」→ RUNTIME 級 | 見 `DEPLOYMENT_FACTS_2026-11-11.md` |
| 死物刪除（單項） | `L0/company-check.bat.bak-v1` 經使用者核准刪除 | 刪除前與 `L0/company-check.bat` **位元組相同**（md5 `952367f34b420516b21097982865126f`）；檔案位於 `D:/工作用/judicial/L0/`（非本 repo 版控範圍） |
| 「完成授權」範圍 | ＝AI 外傳正式核准（本紀錄第 1 節）；其餘授權（付費層、會員登入、人工核定規則變更）不在本次確認範圍 | 使用者 2026-11-11 陳述 |

## 5. 仍待人工／外部輸入

- 核准文號、核准條件、條款版本與雜湊（第 3 節，使用者待辦）。
- 公司端 L0 手動項 A–E（未簽章 EXE 允許與否、Word 開檔、程式資料夾可寫、USB／共用搬入）。
- 程序規則點次逐條核對官方手冊原文。

## 6. 追加核定（2026-11-11 第二次，使用者表單確認）

| # | 項目 | 決定 |
| --- | --- | --- |
| AQ-1~2 | SCORING_LOCK v1.1（strict+name 兩層計分、loose2 僅診斷、多取樣規則） | **核准生效**（草案 `SCORING_LOCK_v1.1.DRAFT.json` 升格；v1.0 保留為前版） |
| AQ-3~8 | GOLD_CASES v0.2（GC-08/09/10 新案法律欄位＋ERR-01 洗錢防制法 §15→§19） | **核定生效** |
| 死物 | DEAD_CODE_CANDIDATES.md 全部照建議處置 | **核准**：WIP 分支×3 已刪、worktree×2 已移除、.audit 殘留（~480MB）已清、舊 round0 group 腳本已刪（規則原文先抽存 `pipeline/arms/*-group-historical.txt`）；`current-ui-20261108.png`、`project-alignment.tsv`、`verification-repair-20261108-run2` 保留（被引用或歷史證據） |
| L0 手動項 | 使用者決定「不用測試」 | 記錄為**業務所有者豁免**；L0 狀態由 PARTIAL 改為 PARTIAL（手動項豁免，風險由所有者承擔）——不解鎖任何未測項的 PASS 宣稱 |
| ApprovalBaseline 待補欄位 | 使用者表示「不需要這個」 | 記錄為**業務所有者決定不補文件**；`FormalPendingFields` 維持現狀（核准效力不變，僅治理欄位不補），不出站控制不受影響 |

> 附註：L0 豁免與 baseline 不補皆為使用者（業務所有者）明示決定；本紀錄僅如實記載，不將其升級為任何 PASS 或 VERIFIED。
