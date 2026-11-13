# 05: 回答閘門 — 僅已確認問句可記錄回答

**What to build:** 08-observation #2 的行為變更（業務所有者 2026-11-11 裁決：confirmed-only）。AI 產生的問句草稿（Draft）未經人工審閱確認前，不得記錄回答；`RecordAnswer` 對 Draft 問句拒絕並回可理解訊息（「問句需先人工確認」）。同步更新既有測試（行為固定族）與反例測試。UI 端：回答輸入對 Draft 問句呈現明確狀態而非通用錯誤。

**Blocked by:** 04（同域資料層，遷移順序在 v7 之後）

**Status:** ready-for-agent

- [ ] RecordAnswer：Draft 問句拒絕（InvalidOperationException，訊息「問句需先人工確認」）；Confirmed 可回答；Rejected 維持拒絕
- [ ] 既有行為固定測試更新為新契約（不刪斷言、不降級）
- [ ] 新反例測試：Draft 問句回答被拒、確認後可回答
- [ ] UI：Draft 問句的回答按鈕呈現「待確認」狀態或明確訊息，非通用錯誤
- [ ] STALE 連動：問句來源修訂後，已記錄回答的 STALE 語意不因本變更破壞（既有測試保持）
- [ ] 全測試綠
