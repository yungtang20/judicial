# 03: AI 可用情境 E2E（Gateway 出站全鏈）

**What to build:** 解除 `--phase3-e2e` 的 `ai-available` 情境 NOT_RUNNABLE：業務所有者提供 API Key（環境變數 `JUDICIAL3_E2E_AI_KEY`），E2E 以真實 UI 走完 AI 生成草稿→人工確認→出站經 Privacy Gateway（假名化預覽、政策判定、精確還原）→草稿入庫。全程僅虛構案情（GC-01 factText），出站端點限白名單（generativelanguage.googleapis.com / integrate.api.nvidia.com，均非 CN）。

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] `ai-available` 情境全鏈路 PASS：UI 存 Key→測試連線→AI 生成→人工確認→草稿入庫
- [ ] 出站內容經假名化：人名以 [P-XXX] 記號送出、還原後回 UI；預覽記錄落證據
- [ ] analysis 與 questions 兩條 AI 路徑都實測（若 questions UI 入口存在）
- [ ] 無 Key／錯 Key 情境仍 fail-closed（既有 R-20 行為不被破壞）
- [ ] 證據落 .audit/phase3-exit-e2e-20261111/（evidence-ai-available.json 更新為實測）
- [ ] Key 不入日誌、不入 DB、不入證據檔（僅存在於環境變數）
