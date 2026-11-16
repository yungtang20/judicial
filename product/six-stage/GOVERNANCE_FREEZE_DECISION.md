# GOVERNANCE_FREEZE_DECISION｜評測資產凍結決議（T00）

- 狀態：**凍結草案（DRAFT_FROZEN）**，2026-11-16
- 性質：**本輪驗收的「用哪一檔、哪一雜湊、適用到哪裡」決議**。本檔**不改寫**任何已核定資產；衝突以 `OPEN` 保留，不以文件編輯假裝解決。
- 決策者：使用者（業務所有者）於六階段計畫啟動時授權「先凍結、後實作」；法務專業審閱仍為 `NOT VERIFIED`。

## 1. 衝突現況（只讀核對，2026-11-16）

| # | 資產 | 觀察到的事實 | 衝突 |
|---|---|---|---|
| C-1 | `judicial3-product/evaluation/round0/GOLD_CASES_v0.2.json` | `status = APPROVED`、`humanReviewStatus = APPROVED`、`approvedAtUTC = 2026-11-11T09:00:00Z`；但 `documentKind` 仍寫「DRAFT（送核定草案；核定前 v1.0 仍為生效黃金案例）」 | 檔內自我描述與 `status` 不一致 |
| C-2 | `judicial3-product/evaluation/round0/SCORING_LOCK_v1.1.json` | `caseSet.approvedFile = GOLD_CASES_v1.0.json`；`caseSet.pendingFile = GOLD_CASES_v0.2.DRAFT.json`、`pendingStatus = PENDING_HUMAN_REVIEW` | 尺規已 `APPROVED`，但其 caseSet 仍把 v0.2 視為待核定 |
| C-3 | `SCORING_LOCK_v1.1.json` | `openDecision` 仍列 AQ-7（v0.2 新案法律欄位逐項核定）、AQ-9（案數 7→10 之抽樣與統計效力）未決 | 未決項存在，不得宣稱「全案鎖版已完成」 |

## 2. 凍結決議（本輪驗收適用）

| 用途 | 採用檔案 | SHA-256（實測） | 適用範圍 | 不適用 |
|---|---|---|---|---|
| **計分基線（唯一）** | `GOLD_CASES_v1.0.json`（GC-01～07） | `72c52591a581b5d747ec42f0199f65aac2decb912d591a167fb72472bd432a03` | 回歸命中率、候選罪名／要件比對、`lock-check.mjs` 的判分 | 不得拿來當「法律品質正確」的證明 |
| **計分尺規（唯一）** | `SCORING_LOCK_v1.1.json` | `c4fc4b8aa311ce95893336f8e6ade441982f8279e5064dcf2b9a7e02d22a15c5` | 依其 `caseSet.usageRule`：只以 v1.0 的 7 案計分 | 不得對「v0.2 新案 vs v1.0 舊案」作跨版本命中率比較 |
| **結構參考（唯讀）** | `GOLD_CASES_v0.2.json`（GC-01～10） | `1635887e9e916d45586cd13ededc1dc3b31c7920c62b1241fc7e0ff33d71d28b` | 六階段新增欄位（候選罪名、要件、爭點、缺口）的**結構與案例多樣性**參考；可作 smoke 輸入 | 不作計分、不作全案鎖版比較、不得改寫 |
| **法源登記** | `evaluation/legal-sources/manifest.json` | `0eb063cafac0c6c7190c09702d5178afb03cba24f6212439477785ea936340a3` | 見 `LEGAL_BASELINE_REGISTER.md` | 不得改寫歷史；新增條文以新版本處理 |
| **機械基線** | `ROUND_8_BASELINE.md` | （文件，隨 commit） | 缺陷樣本參考（46%、非罪 0／5、9／10 不穩） | 不得作準確率、不得作統計推論 |

### 決議條文

1. **計分只用 v1.0＋v1.1**；`ROUND_8` 與任何 `runs/**` 只作缺陷樣本。
2. `GOLD_CASES_v0.2.json` 的 `documentKind`／`status` 衝突（C-1）登錄為 **`OPEN`**；本輪**不改檔**、**不改 `status`**、**不改 `documentKind`**。待業務所有者另立版本處理。
3. `SCORING_LOCK_v1.1.caseSet`（C-2）不改寫；本輪以「操作凍結」方式遵守其既有 `usageRule`，即：**只以 v1.0 計分**，直到 AQ-7／AQ-9 由人員結案。
4. 六階段新增測資（`evaluation/round0/six-stage/`）一律標 `DRAFT_NOT_HUMAN_REVIEWED`，不得進 `SCORING_LOCK` 的 `caseSet`，不得影響 v1.0 計分。
5. 任何文件引用 v0.2 時，必須同時註明「結構參考、非計分基線；`documentKind` 衝突未解」。

## 3. 對六階段各票的約束

| 票 | 約束 |
|---|---|
| T01／T02 | 候選罪名與要件的「正確性」不得以 v0.2 的法律欄位當標準；只驗結構、關聯、可追溯性 |
| T03／T04 | 六階段新增測資不得稱為黃金案例 |
| T05 | 重評範圍（選擇性）以**結構正確**判定，不以法律結論正確判定 |
| T06 | 工程結論（測試／E2E）與法律品質結論**分開陳述**；法律品質固定 `NOT VERIFIED`，除非有法務人員簽認 |

## 4. 回退方式

本檔純文件、無資料變更；刪除本檔即回到「未凍結」狀態。已核定資產未被觸碰，回退不需資料庫或檔案還原。
