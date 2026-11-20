---
name: _regression_ghost_law
description: 回歸測試用 skill：包含不存在的條號（ghost law），必須被 lint 拒絕，不可當作確定候選輸出。
jurisdiction: TW
law_baseline: 2026-11-16
sources: [JURISDICTION, TW-LAW-SOURCES, TERM-MAP]
---

> **法域：臺灣（中華民國）現行法。** 依 [`JURISDICTION.md`](../../JURISDICTION.md)；可直接引用的條號見 [`docs/TW-LAW-SOURCES.md`](../../docs/TW-LAW-SOURCES.md)。未經查核的條號一律標 `條號[待核]`。
>
> **免責**：輸出為供執業人員審閱的**草稿**，**不構成法律意見**，不替代律師；AI 推論可能出錯或過時，最終判斷由執業人員負責。

# 回歸測試：ghost law 必須被拒絕

下列條號不存在於 `docs/TW-LAW-SOURCES.md` 已查核表，也非標記 `[待核]`，lint 必須以 `CIT-001` 拒絕：

- 民法第9999條（ghost law，不存在）

此 skill 故意為 lint 失敗之預期對象，用於鎖定「法律引用判定一致性」的回歸。
