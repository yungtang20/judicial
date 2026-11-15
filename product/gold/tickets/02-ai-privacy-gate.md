# 02｜P0｜安全 AI 出站：每次預覽與核准、未授權阻擋

**What to build:** 在既有分析／問句生成 UI 中，以虛構案件展示安全外送流程：本機最小必要假名化、逐次真實 payload 預覽與承辦人確認；核准不合法的情況阻擋。沿用既有 Gateway/Provider 能力，不重造。

**Blocked by:** Ticket 01

**Status:** DRAFT（Matt `to-tickets`；正式發佈後才標記 `ready-for-agent`）

## Acceptance criteria

- [ ] 未經核准或禁止外送時**沒有任何 provider 網路呼叫**；測試含取消、逾時、已撤銷核准情境。
- [ ] 每次可見真正將送出的 payload，對照表／原始個資不在外送內容、日誌與錯誤。
- [ ] 一案一映射，跨案還原與資料混用被拒絕；AI 回應須 schema 驗證並能回報錯誤。
- [ ] 每項以虛構案例、mock provider 和客觀呼叫計數／網路驗證留存 PASS/FAIL；不可宣稱已獲機關外送核准。

## Demo / evidence

螢幕預覽→同意／取消→呼叫／拒絕，附測試或封包／mock 驗證證據。

## Implementation constraints

- 用現有 repo 的實際模組、應用層、資料結構與測試 seam 做最小修改；不可認定此 Ticket 內容尚未實作，先核實，已完成就提供證據。
- 只用虛構案例；重要法條、手冊、機關規範尚未核對的一律 `NOT VERIFIED`，不能憑 AI 自評 PASS。
- 完成後交付操作路徑、變更範圍、測試命令與原始輸出、PASS/FAIL/NOT_RUN、回退說明。
- 不改動使用者的 dirty working tree、正式案件、已問答、外送授權設定；不可為了本票順手改整個架構。

**Source:** `PLAN.md` §§0–9；`Handoff v1.0`、使用者第58–77題最終修正；相應 repo 原始碼與手冊。

**v0.2 補充：** 本票不得等待獨立逆向研究 Agent 完成；任何網站研究成果只以有來源、有證據且不違反保密／授權規則的輸出作為可選輸入。
