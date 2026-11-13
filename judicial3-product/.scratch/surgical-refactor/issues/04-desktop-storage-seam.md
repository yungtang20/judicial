# 04: Desktop→Storage 讓步消除

**What to build:** 依 CONTRACTS.md 分層契約（Desktop → Application → Domain），Desktop 專案不再直接引用 Judicial3.Storage。目前 Desktop 直接持有 `SourceStore` 四處：建案/開檔初始化、兩處 `BackupSqliteToNewFile` 備份。將這些操作收進 Application 層既有契約（`ICaseStore` 已涵蓋大部分操作，補齊缺漏），Desktop 只與 Application 對話。消除 2026-11-08 紀錄中「已知分層讓步，待主線裁決」的懸案。

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] Desktop 專案參考移除 Judicial3.Storage，所有儲存操作經 Application 契約
- [ ] 應用層啟動/開檔/建案與備份操作有對應 Application 方法（含既有 BackupSqliteToNewFile 語意：SHA-256 回傳）
- [ ] NetArchTest 新增規則：Desktop 不得依賴 Infrastructure/Storage 命名空間，測試通過
- [ ] 既有 54 測試全數通過，無行為變更（這是重構，不是功能票）
- [ ] check-desktop Debug/Release PASS
- [ ] 備份還原語意不變：還原只進新目錄、人工確認切換（票 07 將驗證 E2E）
