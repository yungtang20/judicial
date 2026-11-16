# EVIDENCE_DISPOSITION｜競品與舊產出證據處置（T00）

- 狀態：**凍結草案（DRAFT_FROZEN）**，2026-11-16
- 目的：把 A／B／C 三個競品案例、EXP-02、M2／M3 與「本次對話六階段舊產出」逐項登錄，避免日後把「本機查無」誤寫成「客觀不存在」，也避免為了補證據再消耗競品查詢額度。
- 本檔**不改寫任何既有證據檔**；只登記處置與可引用範圍。

## 0. 標記語意

| 標記 | 意義 | 可不可以說「不存在」 |
|---|---|---|
| `EVIDENCE_MISSING_LOCAL` | 在**本倉庫**（`git ls-files` 範圍）與**本機可讀對話歷史**中查無該證據 | **不可以**。只能說「本機查無；使用者若另行提供，登錄為新證據」 |
| `NOT_RUNNABLE` | 因環境（無 API Key、無公司端環境、無競品額度）無法執行 | 不可以說「已驗證失敗」 |
| `NOT_VERIFIED` | 有紀錄但未取得可驗證輸出 | 不可以升格為 PASS |
| `BLOCKED_BY_QUOTA` | 競品當日額度用盡，未取得輸出 | 不可以推定結果 |

> **通則**：`EVIDENCE_MISSING_LOCAL` 是**查證範圍的陳述**，不是本體論主張。任何文件、Issue、UI 都不得把它改寫為「該競品沒有此功能」「該案例從未存在」。

## 1. 三個指定案例（A／B／C）

| 代號 | 案例 | 原始輸入 | 完整輸出 | 判定 | 查證範圍（2026-11-16） | 處置 |
|---|---|---|---|---|---|---|
| A | TaiLexi 冷藏櫃原始案件 | 未保存 | 未保存 | `EVIDENCE_MISSING_LOCAL` | 全庫 `git grep`＋工作樹＋本機對話歷史，皆無「冷藏櫃」相關案例檔 | 不重建、不補跑、不以其他案件替代 |
| B | TaiLexi 冷藏櫃單一事實變因案件 | 未保存 | 未保存 | `EVIDENCE_MISSING_LOCAL` | 同上；亦無變因設計紀錄 | 同上；單一變因改以自建虛構案例驗收（T05／T06） |
| C | LawBank 二手手機案件 | 未保存 | 未保存 | `EVIDENCE_MISSING_LOCAL` | 全庫查無；「二手手機」只出現在本產品自己的 `GOLD_CASES`（GC-01），非競品送出紀錄 | 同上；不得把 GC-01 當成競品輸出 |

**已確認的鄰近事實（可引用，但不得替代 A／B／C）**

- LawBank 唯一實際送出者為 `M3_observations/FICTIONAL_CASES.md` 的 C01 借貸案：送出 1 次、約 45 秒無可見回答、未重送，結果 `NOT_VERIFIED`（`LAW_BANK_C01_OBSERVATION.md`）。此紀錄**不能**用來代表二手手機案。
- 若使用者日後提供 A／B／C 的截圖或匯出檔：只作**離線唯讀分析**，登錄於 `evaluation/round0/six-stage/` 並標 `USER_PROVIDED_OFFLINE_ONLY`；不得成為產品執行期依賴、不得寫入測試期望值、不得據以宣稱競品已驗證本產品設計。

## 2. EXP-02（twlawbot／TaiLexi，合成「代辦貸款手續費」詐欺）

| 項目 | 內容 |
|---|---|
| 契約 | `product/rea/work/EXPERIMENTS/EXP-02-synthetic-contrast/CONTRACT-BASELINE.md` |
| 設計 | BASE ×3（同輸入）＋ VAR ×1（單一變因） |
| 實際執行 | BASE 3 次完成；VAR#1 `BLOCKED_BY_QUOTA`（當日額度實測 3 次／日）→ **單一變因未被觀測** |
| 保存程度 | 只保存欄位結構、長度、雜湊、裁判字號清單與 ≤50 字短引文；契約明訂不回存回覆全文 → 完整輸出 `EVIDENCE_MISSING_LOCAL`（**設計如此，不是遺失**） |
| 可引用範圍 | 三次同輸入下「主要罪名」`REPRODUCED`；其餘 7／9 欄位三次不一致（`OBSERVED`、不穩定）；「行為時法標示」三次皆缺席（陰性結果） |
| 不可引用 | 不得推廣為競品整體能力；不得當正確答案；不得據以宣稱本產品設計已被競品驗證 |

## 3. M2／M3 與其他研究紀錄

| 樣本 | 內容 | 狀態 | 可引用範圍 |
|---|---|---|---|
| M2（`M2_research/M2_RESEARCH_REPORT.md`、`evidence/tailexi-findings.md`） | 公開頁面文字擷取（LawBank／TaiLexi／Dr.Legal／TLR） | `DOCUMENTED`／`UNKNOWN` | 只能說「官方頁面如此描述」；不得當實測行為 |
| M3（`M3_observations/M3_RESEARCH_REPORT.md`、`LEGAL_ANALYSIS_COMPARISON.md`） | 預鎖 C01–C05 虛構案例送三站 | 三站皆 `NOT_VERIFIED` | 只能說「未取得分析輸出」 |
| RE 系列（`product/rea/work/DELIVERY.md`） | 前端行為與產品發現 F-01…F-17 | RE-01／RE-07 `PASS`（黑箱觀察） | 可作**缺陷線索與欄位設計參考**（F-03、F-04、F-13），不得當功能對等證據 |

## 4. 「本次對話六階段舊產出」

| 項目 | 判定 | 依據 |
|---|---|---|
| 六階段分析結果（事實／候選／要件／爭點／缺口／問答的完整產出） | `EVIDENCE_MISSING_LOCAL` | 全庫搜尋「六階段」「核心爭點」「證據缺口」僅命中研究文件與模型輸出文字，無保存的結構化產出 |
| 本計畫的六階段定義 | **自主設計候選方案**（`SELF_DESIGNED`） | `SIX_STAGE_SPEC.md`；未經競品或法務驗證 |

## 5. 凍結處置（本輪不再變動）

1. **不補跑 A／B／C，不再消耗 TaiLexi／LawBank 查詢額度。**
2. **不重建競品原文**；需要對照時，只用 §2 與 §3 已登錄的欄位層觀察。
3. 六階段驗收改以「自主設計＋已核定黃金案例（v1.0／v0.2）＋自建虛構案例」進行；自建案例在人工核定前一律標 `DRAFT_NOT_HUMAN_REVIEWED`（工程樣本），不得稱黃金案例。
4. 任何顯示 A／B／C 的畫面或報表，一律顯示 `EVIDENCE_MISSING_LOCAL`（本機查無），不得顯示「不存在」或「已驗證」。
5. 若日後取得新證據，**新增登錄列並保留本檔原列**，不改寫歷史。

## 6. 驗收對應

| T00 驗收項 | 本檔位置 |
|---|---|
| A／B／C 逐項記 `EVIDENCE_MISSING_LOCAL`、查證範圍、禁止重建 | §1、§5 |
| EXP-02（BASE 3／VAR 0）與 M3（三站 `NOT_VERIFIED`）可引用範圍 | §2、§3 |
| 不把「本機查無」寫成「永久不存在」 | §0、§5.4 |
