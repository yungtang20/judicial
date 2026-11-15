# 01｜P0｜盤點本地現況、保全資料並建立 Round 0 基線

**What to build:** 承辦人能從現有 Windows 開發版啟動**一個獨立的虛構案件**，查看本地已有功能／缺口與可重跑基準測試；不需要改掉原有檔案。先檢視 dirty working tree、HEAD、remote、DB schema、migration、UI 命令、AI 出站及已存在的測試。

**Blocked by:** None（可立即開始）

**Status:** DRAFT（Matt `to-tickets`；正式發佈後才標記 `ready-for-agent`）

## Acceptance criteria

- [ ] 輸出有真實路徑與證據的「已有／部分／缺漏／衝突／未知」最小差距表，對照 Plan LOCKED 決策。
- [ ] 以不破壞原 working tree 的方式建立可回退點；未提交修改、使用者資料及既有備份完整保留。
- [ ] 實際執行原有 build/test/verify（環境不支援則逐項列 NOT_RUN），保存命令、輸出、commit 與 dirty state。
- [ ] 建立至少 G01–G07 虛構待審案例及評分規則草案，人工核准與 SHA-256 鎖版前不得宣稱黃金案例通過。

## Demo / evidence

展示既有 UI 虛構案（若不可啟動則展示完整失敗 log）；提供差距表、SHA-256、測試原文、回退方法。

## Implementation constraints

- 用現有 repo 的實際模組、應用層、資料結構與測試 seam 做最小修改；不可認定此 Ticket 內容尚未實作，先核實，已完成就提供證據。
- 只用虛構案例；重要法條、手冊、機關規範尚未核對的一律 `NOT VERIFIED`，不能憑 AI 自評 PASS。
- 完成後交付操作路徑、變更範圍、測試命令與原始輸出、PASS/FAIL/NOT_RUN、回退說明。
- 不改動使用者的 dirty working tree、正式案件、已問答、外送授權設定；不可為了本票順手改整個架構。

**Source:** `PLAN.md` §§0–9；`Handoff v1.0`、使用者第58–77題最終修正；相應 repo 原始碼與手冊。

**v0.2 補充：** 本票不得等待獨立逆向研究 Agent 完成；任何網站研究成果只以有來源、有證據且不違反保密／授權規則的輸出作為可選輸入。
