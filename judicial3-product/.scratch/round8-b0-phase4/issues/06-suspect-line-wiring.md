# 06: 破獲主線 UI 接線盤點與恢復

**What to build:** Phase 4 的前置：以 round7 票 06 同方法盤點破獲主線的 UI 接線缺口並恢復。已知風險：涉嫌人問句 UI、破獲條陳（Solved 槽位存在於 brief-slot-select）、案件更名流程（case.rename handler 存在但入口待驗）、破獲後 STALE 重評估提示。先以 CDP/UIA 盤點「從建案到涉嫌人問句到破獲條陳」哪些按鈕/handler 缺失或失配（同 11-09 integration 宣稱與實際的落差模式），再以最小 diff 恢復接線（不新建後端邏輯、不動 TrustBoundary 契約）。

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] 盤點報告：破獲主線每一步（新增涉嫌人→涉嫌人問句→回答→破獲條陳→更名→匯出）的 UI 入口現況（存在/缺失/失配），落 .audit
- [ ] 缺失接線以最小 diff 恢復；每處恢復附前後對照與授權理由（沿 round7 票 06 模式，主線逐項核定）
- [ ] 涉嫌人問句中立性：UI 產生的涉嫌人問句不預設犯罪成立（對照 PROCEDURAL_RULES_v1.0）
- [ ] 回歸：183+ 測試全綠；UiHarness 預設流程 3 次 PASS
- [ ] 若需行為變更或新契約，單獨記錄待主線核定，不靜默擴權
