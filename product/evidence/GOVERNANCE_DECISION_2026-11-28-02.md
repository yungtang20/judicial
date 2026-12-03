# GOVERNANCE_DECISION_2026-11-28-02

- 文件性質：專案治理裁示紀錄，不是法律審查、不是正式勤務核准、也不構成安全風險接受。
- 裁示者：專案負責人／治理者（使用者於 2026-11-28 指令裁示）。
- 適用範圍：`D:/工作用/judicial` 工作樹，HEAD `37a544cf17e61362bbdb7b05ca8a4b7e4699775d` + 未提交變更。
- 本輪性質：法律 Agent 尚未回報；本輪只處理治理決策、非法律缺口與工程驗收。

## 1. GAP-028：統一 P0 驗收標準

裁示：**正式驗收前所有 P0 必須關閉；P0 不得以具名接受替代關閉。**

- 影響條文：`ACCEPTANCE_CRITERIA.json` GATE-08 `pass_when` 第 4 點由「P0 風險全關閉或有具權者接受」改為「P0 風險全關閉（不得以具名接受替代）」。
- GATE-12 既有「所有 P0 缺口關閉」維持不變，兩關卡自此一致。
- 本裁示不改變任何 GATE 現況；GATE-08 仍為 `PARTIAL`，GATE-12 仍為 `NOT_RUN`。
- 適用於後續所有驗收；已存在的 P0（GAP-013、GAP-022、GAP-024、GAP-028 本身）必須實際關閉，不能以風險接受結案。

## 2. HR-18：既有證據雜湊不符，採 B 方案

裁示：**保留原始登錄、註記失效、調查原因並重建證據。**

### 2.1 原始登錄（不修改）

`PROGRESS.json` 原登錄值保留如下，不改成現檔雜湊：

| 證據檔 | 原登錄 SHA-256 |
|:--|:--|
| `product/evidence/legal-skill-goal-baseline-20261128.dotnet-test.log` | `65cc9394313007be90cba9d5b5355fe473090d9833f6de25e654405d6f0343f3` |
| `product/evidence/20261128-p0-reconcile.build.log` | `e18d9e6015a406709b729aa2252a150248828df35ae67e4bea22a5035b090a72` |
| `product/evidence/20261128-p0-reconcile.dotnet-test.log` | `65cc9394313007be90cba9d5b5355fe473090d9833f6de25e654405d6f0343f3` |

### 2.2 現檔狀態（已失效，不再作為驗收證據）

| 證據檔 | 現檔 SHA-256 | mtime（+08:00） |
|:--|:--|:--|
| `product/evidence/legal-skill-goal-baseline-20261128.dotnet-test.log` | `a692cde69557bcf57da67d2a129fcec0ff6163233c7d773d4986fb137fe91395` | 2026-11-28 02:55:11 |
| `product/evidence/20261128-p0-reconcile.build.log` | `8c8904944ff21af4bb7ce1b9731c33e580fc18bcfa0a481978c29e526351bf4e` | 2026-11-28 03:32:43 |
| `product/evidence/20261128-p0-reconcile.dotnet-test.log` | `eeebe736d8a84fd8303f052652ec4f393de0862e68c3620f2f6d142e0bc51233` | 2026-11-28 03:33:01 |

判定：三筆現檔與原登錄不符，且現檔內容不是當時宣稱的完整回合輸出（例如 p0-reconcile.dotnet-test.log 僅 2,537 bytes，缺少方案彙總）。mtime 僅為線索，不能單獨證明變動原因或責任。

### 2.3 原因調查（B3）

- 三筆檔案皆為未追蹤檔（`git ls-files` 無紀錄），無 Git 歷史可還原。
- 全 repo 搜尋同名檔僅找到目前位置，無備份或 `_archive` 副本。
- 結論：原始位元組無法自 Git 或備份復原；不推測責任，不補造內容。

### 2.4 封存與重建（B2、B4）

- 現檔已原樣複製到 `product/evidence/_invalidated-20261128/` 封存；原檔保留不刪除、不再覆寫。
- 以固定 HEAD、環境與命令重新執行建置與完整測試，產生新證據：
  - Evidence ID：`EV-REBUILD-20261128-01`
  - 目錄：`product/evidence/20261128-evidence-rebuild/`
  - `build.log` SHA-256：`bbeb58211e24d3b81e335f909f2c5eaef92f07aa917400e69d5710f3ed174efd`
  - `full-test.log` SHA-256：`6e651841bac4a5598823e06ca5e4cfc191191f047c8ab6a1fb7792065890291b`
  - 建置 exit 0、0 錯誤；測試 exit 0、492 通過、0 失敗、0 略過。
  - 工作樹狀態雜湊（`git status --porcelain`）：`f9593b59ce67ec879955530345099303b07a5fb2885b88d80038425253f9b81e`。
- 新證據的「取代關係」已登錄；**尚未由非實作者確認（B5）**，因此只算重建完成，不算獨立驗證完成。

## 3. HR-19：CASE_DIVERSION、SPECIAL_CASE_PROCEDURES 維持 PENDING

裁示：**維持 PENDING。**

- `police_coverage_map.json` 兩項維持 `status: PENDING`、`legal_basis: []`，不得改為 PROVIDED。
- 可用範圍：開發與合成資料測試有條件接受；不得用於特別程序自動法律判斷，也不得用於正式勤務。
- `GATE-01` 不得因本裁示標 PASS；仍受 GAP-001、GAP-018、GAP-019、GAP-021 阻擋。
- 程式面現況：`PoliceCoverageMap` 對 `PENDING` 且含 `legal_basis` 的資料直接丟 `InvalidDataException`（fail closed）；`ProcedureReview`／`PolicePowersScreen` 只輸出 `RESEARCH_ONLY`、`NOT_PERMITTED`、`UNKNOWN`、`NOT_VERIFIED` 與 `HUMAN_REVIEW_REQUIRED`，且尚未接入 Desktop／Application 的建議路徑。此為資料與引擎層的 fail closed，不構成法律審查，也不等於已具備特別程序判斷能力。

## 4. GAP-023：黃金案例核定紀錄只查核、不變更

裁示：**僅查核原始核定紀錄、版本及雜湊，不自行變更法律核定狀態。**

查核結果（2026-11-28）：

| 檔案 | SHA-256 | 現況 |
|:--|:--|:--|
| `judicial3-product/evaluation/round0/GOLD_CASES_v0.2.json` | `1635887e9e916d45586cd13ededc1dc3b31c7920c62b1241fc7e0ff33d71d28b` | `status=APPROVED`、`documentKind=DRAFT（送核定草案）`、`legalReviewStatus=PENDING_HUMAN_REVIEW` 並存 |
| `judicial3-product/evaluation/round0/APPROVAL_RECORD_2026-11-11.md` | `526c70d9f74d1b3c02e1577b7244c678484e83b47735d830a10ff5c7ddd1d8f9` | 記載 2026-11-11 表單核定 AQ-3~8（含 GC-08/09/10 法律欄位與 ERR-01） |
| `judicial3-product/evaluation/round0/SCORING_LOCK_v1.1.json` | `c4fc4b8aa311ce95893336f8e6ade441982f8279e5064dcf2b9a7e02d22a15c5` | 計分鎖定檔，另案 |

- 上述雜湊只證明檔案位元組，不證明核定範圍、效力或法律正確性。
- `GAP-023` 維持 `BLOCKED_HUMAN_REVIEW`；不撤銷、不補造、不改寫任何核定欄位。
- 在評測負責人與法律審查者完成範圍核對前，v0.2 不得作為正式法律評分基準；GC-08～GC-10 維持 `BLOCKED_INPUT`。

## 5. 固定聲明

未宣稱法律審查完成；法律結論 WITHHELD。
event_date_applicability 未經官方核對者維持 NOT_VERIFIED。
本紀錄不構成正式勤務核准或安全風險接受。