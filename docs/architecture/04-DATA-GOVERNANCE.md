# 04 資料治理

狀態：ACCEPTED
適用：`legal-skills/`（provider）、`Judicial3.Legal`、`Judicial3.Ai`、`Judicial3.Privacy`

## 1. 資料分級

| 等級 | 定義 | 存放位置 | Git | 外送 |
|:--|:--|:--|:--|:--|
| PUBLIC | 官方公開法規、公開裁判理由、公開函釋 | `legal-skills/legal-skills-taiwan/knowledge/public` | 可 | 可（只送抽象關鍵詞） |
| INTERNAL | 專案文件、規格、虛構測試案例 | repo 文件、`evaluation/` | 可 | 需政策允許 |
| PRIVATE_RESEARCH | 私有研究快取、判決全文副本、MCP 快取 | 外部 `LST_PRIVATE_KNOWLEDGE` | **禁止** | **禁止** |
| REAL_CASE | 真實案件、筆錄、個資、未公開偵查資料 | 不得進入本專案 | **禁止** | **禁止** |
| SECRET | API Key、憑證、金鑰 | DPAPI/環境變數/秘密存放 | **禁止** | 只作為 Provider 認證 |

## 2. 公開法源（PUBLIC）

1. 每筆來源至少必須有：`id = pcode:條號`、`kind`、`name`、`url`、`text`、`provenance`、`text_sha256`、`event_date_applicability`。`GOAL.md` §6 的 `source_type`、`issuing_authority`、日期、`verification_status`、關聯流程／要件與 `supersedes` 採 additive 補齊；未知值標 `NOT_VERIFIED` 或空陣列。現況缺口見 `GAP_REGISTER.json` GAP-002。
2. `text_sha256` 由 `SHA256(UTF8(text))` 計算；`Judicial3.Legal` 載入時逐筆重算，任一不符即拒絕整檔。
3. `event_date_applicability` 一律 `NOT_VERIFIED`，除非具資格人員完成行為時法審查。
4. `PROVENANCE.json` 記錄：來源路徑、快照日期、每個檔案的 SHA256 與筆數、權威位置（自 2026-12-11 起為 `legal-skills/legal-skills-taiwan/knowledge/public`，ADR-0013；舊 judicial 內嵌副本已刪除）。
5. 每次修改公開檔，必須同步更新 `PROVENANCE.json`；Reviewer 以雜湊核對。

## 3. 私有研究快取（PRIVATE_RESEARCH）

來源：`D:\工作用\_refs\Legal-Skills-Taiwan-Private\private_knowledge`（v0.39.0）。
限制（節錄自其 README）：不得公開發布、不得推送程式碼倉庫、不得外送；使用前重查司法院撤下情形；官方原始 HTTP 法條、歷史施行日、裁判原件與人工法律審查均未驗證；只可在內部待審研究區執行，不得寫入正式筆錄。

本專案的接口：

- 私有快取不在任何 repo 內（舊 `legal-skill/knowledge/private` descriptor 已隨目錄刪除）；實際資料只以 `LST_PRIVATE_KNOWLEDGE` 外部路徑接入。
- 實際資料路徑由 `LST_PRIVATE_KNOWLEDGE` 指定；未設定時研究功能停用。
- `Judicial3.Legal` 不得在一般案件流程自動載入私有資料。
- 不得把私有資料複製到 `legal-skills`、`evaluation`、測試 fixture 或任何 Git 追蹤路徑。
- 使用紀錄只記日期、用途、撤下重查結果，不記內容。

執行順序：

1. 確認操作者為授權人員。
2. 確認 `LST_PRIVATE_KNOWLEDGE` 指向授權本機路徑。
3. 重查司法院是否撤下相關裁判。
4. 只在研究模式使用；不得進入正式外送或正式筆錄。
5. 使用後在回報記錄 LEGAL-004 的日期與檢查結果，由程式 agent 同步 provider 的 `docs/AGENT_TASKS.json`。

## 4. 真實案件（REAL_CASE）

- 禁止輸入、禁止上傳、禁止作為測試資料、禁止寫入 SQLite。
- 若使用者提供真實案件內容：停止蒐集與外送，改請提供抽象問題。
- AI 外傳前，Privacy Gateway 必須完成分類、假名化、預覽、政策判定；真實案件無核准基線一律 BLOCK。
- 每次外傳都重新確認，不因同案同類別曾核准而放行。

## 5. AI 外送邊界

唯一路徑：`Application → Judicial3.Privacy → Judicial3.Ai → Provider`。

| 檢查 | 失敗行為 |
|:--|:--|
| 資料分類 | 未分類 → 阻擋 |
| 假名化 | 無法假名化 → 阻擋 |
| 人工預覽 | 未預覽 → 阻擋 |
| 政策與核准 | 缺核准 → 阻擋 |
| 跨案件還原 | 一律拒絕 |
| 還原後落地 | 只在本機，入庫由 Application 命令層負責 |

`Judicial3.Legal` 不得直接呼叫 Provider 或持有 API Key。

## 6. Agent 行為限制

1. 不得把真實案件或私有資料貼進 prompt、issue、commit、PR、日誌。
2. 不得為了測試而複製私有資料；需要時用合成資料或公開資料。
3. 不得建立含個資的 fixture；測試資料一律虛構。
4. 發現敏感資料進入 Git：停止、回報、移除追蹤、評估歷史清理；不得只刪檔後宣稱完成。
5. 不得把 `legal-skills/legal-skills-taiwan/vendor/modern-web-guidance` 用於法律推論；它只處理網頁/UI。

## 7. 保留與銷毀

| 資料 | 保留 | 銷毀 |
|:--|:--|:--|
| 公開快照 | 版本化保留；舊版可封存 | 需 Reviewer 核對後 |
| 私有快取 | 依授權人員政策 | 不在本專案處理 |
| 虛構測試案例 | 保留 | 可刪，但不得刪測試程式 |
| 外送稽核（雜湊） | 依產品政策 | 不在此文件放寬 |
| 日誌 | 不含原文與個資 | 依產品政策 |