# CHANGELOG

## v0.1.0 — 2026-11-16（臺灣化初版）

法域基線日：2026-11-16。上游：`Legal-Skills-Chinese-main`（38 技能，CC BY-NC-ND 4.0）。

| 票 | 內容 | 驗證 |
|:--|:--|:--|
| #36 | 治理骨架：`AGENTS.md`、`JURISDICTION.md`、`NOTICE.md`、`README.md`、38 檔複本 | 上游零改動（`git status`） |
| #37 | 轉換契約與門檻：`docs/TERM-MAP.md`、`docs/TW-LAW-SOURCES.md`、`docs/CONVERSION-CONTRACT.md`、`tools/lint_tw.py`、`tools/convert_zh_tw.py`、`tools/tw_prepare.py`、`tools/tw_cleanup.py` | 未轉換檔 38/38 紅 |
| #38 | 檢索層四技能＋`MCP-TWLAW.md`＋三份技能 README | lint 4/4 |
| #39 | 事實與要素層五技能（證據能力／證明力架構、勞動示例改臺灣） | lint 5/5 |
| #40 | 法律解釋層五技能（含憲法訴訟法語境、強盜罪「藥劑」示例） | lint 5/5 |
| #41 | 法律推理層七技能（**刪除量刑起點／基準刑百分比方法論**，改刑法第57條科刑審酌） | lint 7/7 |
| #42 | 論證與風險層九技能（臺灣主管機關、法遵清單、判決預測架構） | lint 9/9 |
| #43 | 文書與事務層八技能（裁判書體例、上訴期間 20 日、公文與計費語境） | lint 8/8 |
| #45 | 評測語料：`evals/cases/` 覆蓋 38 技能＋`tools/run_evals.py` | lint 38/38；evals 36/36 |
| #46 | 發布文件與雙軸驗收（本檔、README、`docs/CONVERSION-LOG.md`、`docs/REVIEW.md`） | 見 `docs/REVIEW.md` |
| #47 | 散布授權路徑（**待使用者裁定**） | — |

### 已查核法源（可直接引用）

憲法訴訟法施行日（2022-01-04）、法院組織法第57條之1（判例效力）、刑事訴訟法第349條（上訴 20 日）、第406條（抗告 10 日）、民事訴訟法第440條（上訴 20 日）、第487條（抗告 10 日）、第516條（支付命令異議 20 日）、民法第197條（侵權時效 2／10 年）、第127條（2 年時效）、行政罰法第27條（裁處權 3 年）、行政程序法第7條（比例原則）、個人資料保護法第6／8／15／19條、營業秘密法第2條。其餘一律 `條號[待核]`。

### 已知限制

1. **形式門檻 ≠ 法律正確**：`lint_tw.py` 只檢查法域形式契約；未查核條號仍待逐條查核（見 `docs/TW-LAW-SOURCES.md` 第三節 20 類待核清單）。
2. **條號待核**：技能中大量條號為 `條號[待核]`，需回填後方可作為引用依據。
3. **不得散布**：CC BY-NC-ND 衍生改作，local-only（ADR 0002）；散布須先完成 #47。
## [未發布] 2026-11-16 — 條號回填與大陸條號殘留清除（票 #48）

### 修正（正確性）
- **大陸法規名殘留**：106 處（《建設工程法規命令及函釋》《民事證據規定》《網絡資料安全管理條例》《大氣污染防治法》《行政強制法》《稅收徵收管理法》《電子商務法》《立法法》…）改為臺灣對應法規或刪除。
- **自造混成法規名**：如《最高法院關於適用〈臺灣民法〉契約編通則若干問題的解釋》→ 民法債編通則及最高法院裁判。
- **大陸條號套在臺灣法規名下**：民法侵權／產品／動產擔保、民訴證據、刑訴證據、行訴證據、刑法加減、勞基法資遣、消保法懲罰性賠償等共 64 處區間引用重寫為臺灣條號。
- **文書範例**：`legal-document-formatting` 之民事判決範例由大陸體例（有限責任公司、案涉、15 日上訴、二審法院）全面改寫為臺灣體例（主文／事實及理由、民國年、新臺幣、民法第252條酌減、民法第205條利率上限、民訴第385條一造辯論、20 日上訴、臺灣高等法院）。
- **用語**：侵權責任編→侵權行為、過錯→過失、下遊→下游、畸高→過高、LPR→民法第205條；`雇主`（臺灣勞動法規用字）不再轉為「僱主」。

### 新增（工具與規則）
- `tools/tw_range_fix.py`：條號區間稽核與臺灣對應（含核定對應表、待核標記）。
- `tools/tw_strip_pending.py`：已查核條號自動移除 `條號[待核]`。
- `tools/tw_audit_unchanged.py`：以「與上游同技能條號相同」偵測沿襲之大陸條號（`docs/CITATION-AUDIT.md`）。
- lint 新規則：`JUR-002`（大陸法規名／司法解釋殘留）、`CIT-002`（未查核條號區間未標待核）。
- `docs/RANGE-BACKLOG.md`、`docs/CITATION-AUDIT.md` 兩份自動產生之稽核清單。

### 已查核法源
- `docs/TW-LAW-SOURCES.md` 第一節由 16 筆增至 **194 筆**（逐條核對，含 54 個條號區間）。

### 待處理（票 #50）
- `docs/CITATION-AUDIT.md`：**217 處**具名引用的條號與上游大陸版完全相同（占 64%），須逐條複核內容是否對應臺灣法。

## [未發布] 2026-11-20 — 引用檢查修正與回歸測試（票 #49）

### 修正（正確性）
- `tools/lint_tw.py`：`cite_ok` 不再對同行出現任一 `[待核]` 給整行免檢；改為條號緊接 `[待核]`/`條號[待核]` 才豁免，否則必須出現在 `docs/TW-LAW-SOURCES.md` 已查核表內；移除表格行免檢；預設掃描排除 `_` 開頭的私有/測試 skill 目錄。
- 新增 `skills/_regression_ghost_law/SKILL.md` 與 `evals/cases/ghost-law-rejection.yaml`：故意寫入 `民法第9999條` ghost law，預期 lint 以 `CIT-001` 拒絕。
- 新增 `skills/_regression_criminal_theft/SKILL.md` 與 `evals/cases/criminal-theft-rejection.yaml`：已查核條號 `刑法第320條` 通過，ghost law `刑法第9999條` 被拒。
- 新增 `docs/LEGAL-REVIEW-CHECKLIST.md`：法律專責人員待核條號回填核對清單（約 110 項，含出現 skill 與核對決定欄位）。
- 新增 `.github/workflows/tw-lint.yml`：GitHub Actions CI，Windows 上跑 `lint_tw.py` 與 `run_evals.py`。

### 驗證
- `python tools/lint_tw.py`：**38/38 通過，exit 0**
- 指定 `skills/_regression_ghost_law/SKILL.md`：**CIT-001 FAIL（ghost law 被抓），exit 1**
- `python tools/run_evals.py`：**38/38 案例通過**（含新增 criminal-theft-rejection）


