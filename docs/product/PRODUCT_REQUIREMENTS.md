# judicial3 司法案件工作台產品需求規格（PRD）

**SUPERSEDED 聲明（2026-11-03）**：

> 本文件（PRD v1.3）已於 2026-11-03 經產品負責人正式裁定標記為
> **SUPERSEDED — 已被 Local-first 重構版產品規格取代**。
> 取代依據：`docs/refactor/phase1/` 全套設計（D-00_INDEX.md 及 D-01_PRD ～ D-15_ROADMAP），
> 上位裁定為裁 C-01（Local-first 本機架構）。
> 本文件「線上前端＋遠端 Backend＋遠端 SQLite」之部署描述不再有效；
> 全部原始內容**保留不刪、不覆寫**，僅供歷史決策軌跡與對照查閱。
> 對照新版：新版 PRD 為 `docs/refactor/phase1/D-01_PRD.md`；索引主檔為 `docs/refactor/phase1/D-00_INDEX.md`。

**版本**：1.3（歷史版本；不再作為開發依據）  
**日期**：2026-11-03  
**狀態**：~~Active~~ SUPERSEDED（2026-11-03；取代文件見上方聲明）  
**產品階段**：MVP v1.0（範圍基線已確認；Phase 1.5 遠端部署架構調整中）  
**正式部署狀態**：NOT READY（PRODUCTION_READY=false；待部署準備完成與實際部署驗收後判定）  
**部署架構**：~~線上前端（HTML/CSS/JavaScript）＋ 遠端 Python Backend（HTTPS API）＋ 遠端 SQLite 資料庫。~~（已 SUPERSEDED；現行方向＝Local-first 本機架構，見 D-01_PRD §2）
公司電腦僅需瀏覽器，不需本機 Python 或本機伺服器。

> **範圍基線（2026-11-02 已確認）**  
> MVP = **A–C**；**D–E** = Phase 2。詳見 [PRODUCT_PLAN.md](./PRODUCT_PLAN.md) 與 [MVP_SCOPE.md](./MVP_SCOPE.md)。開發排程與驗收以 A–C 為準。

---

## 1. 產品定位

judicial3 是以案件為中心的司法案件工作台。AI 僅提供輔助草稿；承辦人負責事實認定、法律判斷與正式文件確認。

## 2. 產品目標

1. 以案件為單位管理資料。
2. 原始陳述與整理結果分開、可回查。
3. 建立事實、人物、證據、法律候選關聯。
4. 候選分析保留未知與反向事實。
5. Human Gate 控制 AI 建議進入流程。
6. 版本、稽核與 STALE 降低錯誤沿用。
7. 以可重複驗收取代只看功能是否存在。

## 3. 非目標

自動定罪、自主 Agent 辦案、多人協作／多租戶、完整證物鏈、跨案件網絡分析、自動簽核、未核准雲端／MCP 傳送真實案情。

## 4. Human Gate

事實採納、候選採納／排除、研究結果連結案件、筆錄／文件確認（Phase 2）、外部服務使用，均須人工確認。

## 5. MVP 核心流程（A–C）

- **A** 原始陳述與案件資料整理
- **B** 候選法律分析（最低品質契約）
- **C** 人工確認與修正（狀態機）

Phase 2（D–E）不列入 MVP 完整交付。

## 6. 相關文件

- [PRODUCT_PLAN.md](./PRODUCT_PLAN.md)
- [MVP_SCOPE.md](./MVP_SCOPE.md)
- [IMPLEMENTATION_ROADMAP.md](./IMPLEMENTATION_ROADMAP.md)
- [MVP_ACCEPTANCE_MATRIX.md](../MVP_ACCEPTANCE_MATRIX.md)
- [AC_IMPLEMENTATION_GAP_MATRIX.md](./AC_IMPLEMENTATION_GAP_MATRIX.md)
