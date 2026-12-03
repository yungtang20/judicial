# CONVERSION-LOG — 逐票轉換紀錄

上游：`../Legal-Skills-Chinese-main/`（38 技能，CC BY-NC-ND 4.0）
本包：`Legal-Skills-Taiwan/`（local-only 衍生改作，見 `NOTICE.md`、`../docs/adr/0002`）

## 工具鏈（可重複執行）

| 工具 | 用途 |
|:--|:--|
| `tools/convert_zh_tw.py` | 簡→繁（zh-hant 字元級） |
| `tools/tw_prepare.py` | 前置機械轉換：frontmatter、法域宣告、機關／法規字面替換、未查核條號標記、刪大陸專有章節（報告：`docs/PREP-REPORT.md`） |
| `tools/tw_cleanup.py` | 語意用語清理（僱用／罰鍰／自白／證據辯論／量刑審酌…） |
| `tools/lint_tw.py` | 門檻：frontmatter、簡體殘留、禁用詞、條號紀律、免責與法域指標 |
| `tools/run_evals.py` | 案例判定（離線） |

執行順序：`convert_zh_tw → tw_prepare → tw_cleanup →（人工／agent 語意複核）→ lint_tw`

## 逐票狀態

| 票 | 範圍 | 狀態 | 驗證 |
|:--|:--|:--|:--|
| #36 T01 治理骨架 | AGENTS／JURISDICTION／NOTICE／README／38 檔複本 | ✅ 完成 | 上游 `git status` 無改動；38 檔存在 |
| #37 T02 契約與 lint | TERM-MAP／TW-LAW-SOURCES／CONVERSION-CONTRACT／lint | ✅ 完成 | lint 對未轉換檔 38/38 紅 |
| #38 T03 檢索層 | legal-article-retrieval、case-retrieval、legal-norm-validity-check、other-legal-retrieval＋MCP-TWLAW.md＋3 README | ✅ 完成 | `lint_tw.py` 4/4 通過（已於票上留言） |
| #39 T04 事實與要素 | legal-element-extraction、structured-element-extraction、dispute-issue-identification、evidence-evaluation、evidence-argument-chain | ✅ 完成 | lint 5/5 通過；大陸法規名殘留 0（已於票上留言更正驗收指令） |
| #40 T05 解釋層 | legal-concept-comprehension、legal-interpretation-argument、systematic、teleological、（norm 由 T02 併入） | ✅ 完成 | lint 5/5；大陸條號殘留 0 |
| #41 T06 推理層 | deductive、inductive、analogical、abductive、counterfactual、formal-legal-consequence、conflict-resolution | ✅ 完成 | lint 7/7；刪除量刑起點／基準刑百分比方法論 |
| #42 T07 論證與風險 | argument-chain、argument-strength、strategic-risk、dispute-and-performance、internal-compliance、legal-risk、judicial-value、administrative-value、legal-judgment-prediction | ✅ 完成（#42 有一則更正留言） | lint 9/9 |
| #43 T08 文書與事務 | legal-document-formatting、judgment-document-generation、legal-document-summarization、multi-document-summarization、legal-terminology、case-lifecycle、trial-scheduling、billing | ✅ 完成 | lint 8/8；上訴期間改 20 日 |
| #45 T09 評測 | evals（36 案例）／run_evals／lint 38/38 | ✅ 完成 | lint 38/38；evals 36/36 |
| #46 T10 發布與雙軸 | README／CHANGELOG／review | ✅ 完成 | 見 `docs/REVIEW.md` |
| #47 T11 授權路徑 | 散布決策（需人審） | ⬜ **待使用者裁定** | — |

## 已知風險與待辦

1. **語意殘留**：機械轉換後仍有 PRC 制度痕跡（例：判決書欄位、刑事量刑段落、風險清單），須依 `CONVERSION-CONTRACT.md` 逐檔語意複核；`lint_tw.py` 只保證形式契約，不保證法律內容正確。
2. **條號待核**：`docs/TW-LAW-SOURCES.md` 第三節的待核清單是法律內容正確性的主要缺口；引用前須逐條查核回填。
3. **子代理限制**：本輪以 subagent 平行改寫時遭遇模型 429（rate limit），多數子代理失敗；已完成的子代理（legal-article-retrieval 等）成果保留。
4. **散布**：本包不得離開本機；要散布須先完成票 #47（取得授權或 clean-room 重寫）。
5. **驗收教訓（已結構化）**：曾以 `grep -E "人民幣|萬元|合同"` 當驗收，把臺灣合法單位「萬元」誤判為違規。修正：錯詞一律寫進 `docs/TERM-MAP.md` 的 `tw-lint-blacklist`（含 合同、勞動民法債編、臺灣刑法、消費者權益保護法、中國裁判書網…），由 `tools/lint_tw.py` 自動擋回歸，不再靠臨時 grep。
