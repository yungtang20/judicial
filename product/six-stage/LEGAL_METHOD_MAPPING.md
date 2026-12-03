# LEGAL_METHOD_MAPPING｜法律方法對照與法域隔離（T00）

- 狀態：**凍結草案（DRAFT_FROZEN）**，2026-11-16
- 目的：把六階段流程的每一步，對照到 `Legal-Skills-Chinese-main/` 的**方法論技能**，證明流程不是憑空設計；同時把「只借方法、不借法域」寫成可檢查的規則。
- 適用範圍：T00–T06 全計畫。

## 0. 法域隔離（硬規則，先於任何方法對照）

`Legal-Skills-Chinese-main/` 是**中國大陸成文法**法域的技能庫（其 README 自述「本库默认面向中国大陆成文法体系」）。judicial3 是臺灣（中華民國）法域的產品。因此：

| 允許 | 禁止 |
|---|---|
| 閱讀其**方法論步驟**（如何拆要件、如何排爭點、如何評證據），並在 judicial3 內**獨立重寫**為 C#／契約／UI 規則 | 把中國大陸法條、司法解釋、指導性案例、量刑指導意見、罪名體系（如《刑法》分則章節、民法典條文）寫進 judicial3 的程式、契約欄位、測試資料、prompt 或 UI 文案 |
| 在文件中**引用技能名稱與其方法概念**並註明來源 | 複製其 SKILL.md 全文或大段文字進產品（上游為 CC BY-NC-ND 4.0，見 §4） |
| 使用其方法名稱作為內部設計詞彙（例如「要素清單」「爭點層級」） | 依其法域前提推導臺灣法結論；任何法條、條號、裁判字號仍只以 `LEGAL_BASELINE_REGISTER.md` 為準 |
| 以 `Legal-Skills-Taiwan/`（本地衍生改作，local-only）作臺灣化參考 | 把 `Legal-Skills-Taiwan/` 推上 remote 或散布（見 `docs/adr/0002`） |

**可檢查的落地方式（T02 起）**

1. `Rules/analysis-prompt.txt` 與 `Rules/question-prompt.txt` 不得出現中國大陸法規名稱、簡稱或條號格式（例如「民法典」「刑法第X条」、以「条」結尾的條號）。
2. `LegalCitationResolver` 只解析 `legal_source` 快照（臺灣全國法規資料庫）；解析不到即 `LEGAL_SOURCE_UNVERIFIED`，不 fallback 到任何外部法域知識。
3. 測試資料只使用臺灣法規與虛構事實；新增測試不得引入中國大陸法條。
4. 新增 `ArchitectureTests` 事實：掃描 `Rules/`、`src/Judicial3.Ai/`、`evaluation/round0/six-stage/` 不含中國大陸法規標記（白名單：本目錄的對照文件本身）。

## 1. 八項方法對照

| # | 六階段步驟 | 上游技能（`Legal-Skills-Chinese-main/skills/…`） | 上游方法要點（摘要，非逐字） | judicial3 對應實體／票 | 本輪只採用 | 明確不採用 |
|---|---|---|---|---|---|---|
| M-1 | **事實抽取**（第 1 階段） | `legal-element-extraction`、`structured-element-extraction` | 把生活敘事轉為可推理的事實結構；先列完整要素清單再進推理；區分客觀事實／主觀判斷／法律評價 | `fact.kind`（`KnownFact`／`PartyStatement`／`AiInference`／`Unknown`）＋`fact_source` 逐字座標；T01 | 「四類事實」「每筆必附來源座標」「AI 不得新增已知事實」 | 其法域下「法律事實」的分類用語與舉例；不引入其條文 |
| M-2 | **要件分解**（第 3 階段） | `legal-element-extraction`、`structured-element-extraction` | 將規範拆成可逐項檢驗的構成要件，逐項標狀態，避免整體印象式判斷 | `analysis_element`＋`analysis_element_law`（`article_key`／`law_version_id`／`verification_status`）＋`analysis_element_fact`；T02 | 「一罪名→多要件→逐項狀態（滿足／不滿足／不明／爭執）」「要件必須可回指法條與事實」 | 中國大陸罪名下的要件清單；要件內容一律由臺灣法源快照與模型草稿提供，人工確認 |
| M-3 | **涵攝／演繹**（第 3→4 階段） | `deductive-reasoning` | 以 P-F-C（規範前提－事實前提－結論）檢查推理鏈是否有效、可重現 | `analysis_run`（規則版本、模型版本、輸入摘要、法源摘要）＋要件狀態；T02／T03 | 「結論必須能回溯到前提」「同一輸入重跑應得相同結構」 | 其形式邏輯範例中的大陸法條；不把「演繹有效」等同「結論正確」 |
| M-4 | **爭點識別**（第 4 階段） | `dispute-issue-identification` | 從事實與要素中抽爭點；區分**事實爭點**與**法律爭點**；排除無爭議事項；區分核心／次級／背景爭點 | `core_issue(kind, status)`＋`core_issue_element`／`core_issue_offense`；T03 | 「事實／法律二分」「爭點必須連要件」「跨罪名共用爭點只出一次」「爭點需人工確認才生效」 | 其訴訟程序下的爭點整理程序；不引入其程序規定 |
| M-5 | **證據評價**（第 5 階段） | `evidence-evaluation` | 就證據之真實性、合法性、關聯性與證明力評估；辨識證據鏈薄弱環節；對待證事實判斷是否達證明標準 | `analysis_gap`（`Open`／`Obtained`／`Unavailable`＋`gap_status_history`）＋缺口↔爭點／要件；T04 | 「缺口＝證據鏈薄弱環節」「缺口需有狀態與依據」「缺口關閉不等於犯罪成立」 | 其「三性」用語下的舉證責任分配規則與證明標準門檻（臺灣仍以本地法與實務為準） |
| M-6 | **證據論證鏈**（第 5→6 階段） | `evidence-argument-chain` | 建立「主張→要件→證據→證明力」的完整映射，確保每項主張有證據、每項證據有證明目的 | `question_gap`＋`question`（`gap_refs`／`parent_question_id`／`role_snapshot`）；T04 | 「每個缺口要能產生具體提問」「問句必須回指缺口與爭點」「覆蓋率可計算」 | 其文書格式與證據目錄範本 |
| M-7 | **矛盾處理**（跨階段） | `conflict-resolution` | 處理法條競合、證據矛盾、爭點優先順序、法源衝突；衝突需明示而非掩蓋 | 候選罪名多軌並存（`candidate_offense` 決策歷史）＋`core_issue.status = Conflicting`＋缺口 `Unavailable` 需理由；T01／T03／T04 | 「矛盾要留下、不得靜默覆寫」「多罪名並存不互相覆寫」「衝突需人工排序」 | 其法域下的法條競合規則（臺灣競合仍由本地法與實務決定） |
| M-8 | **法律論證驗證**（第 6 階段回饋） | `argument-strength-evaluation`、`legal-norm-validity-check` | 對論證強度自我評估並標示薄弱環節；引用法條前先驗證其現行有效性與版本 | `verification_status`（`VERIFIED`／`LEGAL_SOURCE_UNVERIFIED`）＋`analysis_run.legal_source_digest`＋回答後選擇性重評（`reevaluation_scope`）；T02／T05 | 「未核驗不得顯示為已核驗」「回饋只重評受影響項目」「論證強度需可追溯」 | 其「效力驗證」所依據的大陸法規位階體系；臺灣以 `LEGAL_BASELINE_REGISTER` 為準 |

## 2. 與「回答不得升格為已證事實」的關係

M-1（事實抽取）與 M-5（證據評價）都要求區分「陳述」與「已證事實」。judicial3 據此規定：

- 保存一則 `answer_record` **只**產生「當事人陳述」層級的資料，`fact.kind` 只能是 `PartyStatement`，不得自動變 `KnownFact`。
- 要成為 `KnownFact`，必須由承辦人**明示**追加一筆 `AppendSource(kind=Statement)` 並建立對應事實；此動作本身留痕（`answer_ref`）。
- 拒絕回答（`Refused`）不得使任何缺口自動 `Obtained`，也不得推論任何事實。

（此規則同時是 T05 的核心驗收：回答→重評只改「需重評」標記與新版本，不改事實等級。）

## 3. 與選擇性重評（T05）的關係

M-8 要求「論證弱點要能被指出並回饋」。若一則回答只影響某一要件，就不該讓全部分析過期。因此 T05 只沿 **問句→缺口→爭點→要件→候選** 這條尾鏈標記需重評；尾鏈外的分析維持有效。這不是抄襲上游技能，而是把「論證弱點回饋」縮小到可證明的範圍。

## 4. 授權與引用紀律

- `Legal-Skills-Chinese-main/`：**唯讀參照**，CC BY-NC-ND 4.0。本檔只引用技能名稱與方法概念摘要，**未複製其 SKILL.md 全文**，也不作商業散布。
- `Legal-Skills-Taiwan/`：上游之臺灣化衍生改作，**local-only**，不得推 remote（`docs/adr/0002`）。
- 任何文件引用上游時，須保留「中國大陸法域、僅方法論參考」之標註；不得寫成「本產品之法源依據」。

## 5. 驗收對應

| 要求 | 本檔位置 | 可檢查方式 |
|---|---|---|
| 八項方法均有對照 | §1（M-1…M-8） | 逐列檢查 skills 名稱存在 |
| 借方法不借法域 | §0、§4 | 新增 `ArchitectureTests` 掃描（T02 起） |
| 回答不升格為事實 | §2 | T05 測試 `AnswerDoesNotPromoteToFact` |
| 選擇性重評 | §3 | T05 測試 `AnswerTriggersScopedReevaluation` |
