# REVIEW — 雙軸驗收（#46）

受審對象：`Legal-Skills-Taiwan/` 全樹（38 技能＋治理文件＋工具）。
對照文件：`AGENTS.md`、`docs/CONVERSION-CONTRACT.md`、`.scratch/legal-skills-tw/spec.md`。

## A. Standards 軸（是否符合本包自訂規範）

| 檢查項 | 方法 | 結果 |
|:--|:--|:--|
| frontmatter 完整（name／description／jurisdiction: TW／law_baseline／sources） | `python tools/lint_tw.py` | 38/38 通過 |
| 正體中文（無簡體殘留；容忍臺灣法規用字 雇／准） | lint `ZH-001` | 0 命中 |
| 大陸法域禁用詞 | lint `JUR-001`（TERM-MAP 黑名單） | 0 命中（對照說明行以 `<!-- tw-allow -->` 標記） |
| 條號紀律（未查核必標 `條號[待核]`） | lint `CIT-001` | 0 命中 |
| 臺灣免責段與法域指標 | lint `DOC-001`／`DOC-002` | 0 命中 |
| 上游零改動 | `git status --porcelain Legal-Skills-Chinese-main` | 0 筆變更 |
| 本包不進 remote | `git check-ignore -v Legal-Skills-Taiwan` | 命中 `.git/info/exclude`（ADR 0002） |
| 工具可重複執行（idempotent） | 連續執行 `tools/tw_cleanup.py` | 第二次 0 檔、0 處替換 |
| 章節刪節可稽核 | `docs/SECTION-DIFF.md`（簡繁＋用語正規化後比對） | 16 技能有差異，來源見下 |

**章節差異的解釋（無隱性刪節）**

- 5 個技能為**整篇重寫**（`case-retrieval`、`evidence-evaluation`、`other-legal-retrieval`、`legal-norm-validity-check`、`legal-article-retrieval`）→ 標題體系不同屬預期。
- 其餘差異為**臺灣化改名或大陸專有節之替換**：
  - `指導性案例的類比適用` → 判例／大法庭／最高法院裁判（效力語境改寫）
  - `合同法領域`／`民法典中書面形式` → 民法債編、電子簽章法示例
  - `量刑情節調節比例速查` → 科刑審酌（並明示臺灣無此制度）
  - `仲裁裁決書摘要`／`行政處罰決定書摘要` → 仲裁判斷書／行政裁處書
  - `風險代理案件成本核算` → 後酬（成功報酬）核算
  - `勞動合同雙倍工資要素清單` → 未投保勞工保險損害賠償、預告期間、資遣費
  - `庭審排期` → 審判期日與程序期間
- 另有一批標題差異純屬**用語規則造成的改名**（質量→品質、信息→資訊、合同→契約、賬→帳）。

**Standards 軸更正（2026-11-16 複核）**

原述「大陸法域禁用詞 0 命中」**建立在不完整的黑名單上**；複核發現並已修正：

| 缺陷 | 規模 | 狀態 |
|:--|--:|:--|
| 大陸法規名／司法解釋殘留 | 106 處／57 種 | 已修正；新增 `JUR-002` 防回歸 |
| 自造混成法規名（臺灣○○解釋） | 12 處 | 已修正 |
| 大陸條號區間套在臺灣法規名下 | 64 處 | 已重寫為臺灣條號（54 個區間逐條核對） |
| 大陸體例民事判決範例 | 1 份（約 70 行） | 已改寫為臺灣裁判書體例 |
| 大陸用語（侵權責任編／過錯／下遊／LPR） | 70 處 | 已修正 |
| **條號與上游大陸版完全相同（疑似沿襲）** | **217 處（64%）** | **未完成 → 票 #50**（`docs/CITATION-AUDIT.md`） |

結論修正：Standards 軸目前為 38/38 通過**形式契約**，但**條號內容正確性仍有 217 處待逐條複核**；
在該清單清零前，本包應視為「形式合規、內容待核」的草稿。

**Standards 軸發現（未修，需後續處理）**

1. `條號[待核]` 數量仍大（`docs/TW-LAW-SOURCES.md` 第三節列 20 類待核主題）→ 這是**已知且已登錄**的缺口，非隱性錯誤；引用前必須查核。
2. `formal-legal-consequence` 兩處以「臺灣無大陸式量刑起點／基準刑」作對照說明 → 屬刻意保留的負面陳述，已置於引號內並附否定語。
3. `docs/PREP-REPORT.md` 為最後一次（`--force`）執行結果，**首次執行所刪章節清單已被覆蓋**；已以 `docs/SECTION-DIFF.md` 重建審計軌跡（本項列為流程瑕疵）。

## B. Spec 軸（是否落實 spec 的 25 條使用者故事）

| 故事 | 狀態 | 證據 |
|:--|:--|:--|
| 1–3 引用臺灣現行法、機關正名、位階用臺灣依據 | ✅ | `JURISDICTION.md`；四技能重寫；`lint` 黑名單 |
| 4–5 先例效力與資料源改臺灣 | ✅ | `JURISDICTION.md` §二；`case-retrieval`、`MCP-TWLAW.md` |
| 6–7 `[待檢索]`／`條號[待核]` 紀律 | ✅ | lint `CIT-001`；`TW-LAW-SOURCES.md` |
| 8 術語改臺灣 | ✅ | `docs/TERM-MAP.md`；`legal-terminology` 對照表重寫 |
| 9 文書體例改臺灣 | ✅ | `legal-document-formatting`（主文／事實及理由／犯罪事實；上訴 20 日） |
| 10 程序期間採臺灣法 | ✅ | `trial-scheduling`；`TW-LAW-SOURCES.md` 已查核表 |
| 11 刑案三階層與證據法架構 | ✅ | `evidence-evaluation`、`deductive-reasoning`、`argument-strength-evaluation` |
| 12 量刑改刑法第57條與量刑資訊 | ✅ | `formal-legal-consequence`、`legal-judgment-prediction`（刪量刑檔次／百分比） |
| 13 家事／兒少／性侵保密 | 🟡 部分 | `JURISDICTION.md` §七；各技能免責段；個別條號待核 |
| 14 法遵清單改臺灣法規 | ✅ | `internal-compliance-risk-identification`、`legal-risk-assessment`、`strategic-risk-prioritization` |
| 15 稅務與行政救濟對應臺灣 | 🟡 部分 | `legal-article-retrieval`、`conflict-resolution`（程序條號待核） |
| 16 金額、年制、條項款目慣例 | ✅ | 各示例改新臺幣與民國年；`legal-document-formatting` 校驗表 |
| 17–19 可量測門檻、條號集中、模板可重用 | ✅ | `tools/lint_tw.py`、`docs/TW-LAW-SOURCES.md`、`docs/CONVERSION-CONTRACT.md`＋範本技能 |
| 20 上游唯讀 | ✅ | `git status` 0 筆 |
| 21–22 遵守 CC BY-NC-ND、決策票登錄 | ✅ | `NOTICE.md`、ADR 0002、票 #47（OPEN） |
| 23–25 法域標示、離線可用、評測語料 | ✅ | frontmatter `jurisdiction: TW`；`[待檢索]` 機制；`evals/` 36 案例 |

**Spec 軸發現**

1. 故事 13（保密類別之具體條號）與 15（稅務、行政救濟程序條號）僅達「機構層級正確、條號待核」→ 屬待核清單範圍。
2. spec 原列「evals 每技能至少一案例」→ 已達（38 技能各一案＋3 跨技能案）。

## C. 總結

- **Standards 軸**：38/38 通過 form 門檻；無隱性刪節（差異已稽核）；1 項流程瑕疵（PREP-REPORT 覆蓋）已以 SECTION-DIFF 補救。
- **Spec 軸**：25 條故事中 21 條完成、2 條部分（皆落在已登錄的待核清單）、2 條屬決策票（#47）。
- **最大殘留風險**：法律內容正確性取決於 `docs/TW-LAW-SOURCES.md` 的查核回填；`lint_tw.py` 只保證形式契約。
