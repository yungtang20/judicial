# judicial3 新專案整合契約（開發中）

依 v8 建立獨立新專案，L0 與舊司法系統均只讀參考；禁止讀取、修改或外傳正式案件資料。此檔不表示規格、政策、範本或驗收已核定。

- 技術分層：Desktop → Application → Domain；Infrastructure 實作 Application/Domain 的抽象；桌面介面僅走固定命令，不提供任意檔案、URL 或執行程序通道。
- 產品資料由單人本機 SQLite 與文件目錄管理；不可變 CaseId、原始來源只追加、草稿與人工確認分離、來源修訂使依賴結果 STALE。跨案關係以資料約束及應用層驗證。
- 所有 Gemini、NVIDIA、Agnes 或其他 Provider 出站都必須由同一個 Privacy Gateway 完成分類、假名化、人工預覽、政策決定及精確還原；核准文件缺失時真實案件一律 BLOCK。虛構測試不得使用真實案件或正式密鑰資料，Provider 只可加入明確的合成白名單。
- 離線研究必須明確提供候選、問句對象，以及至少一項來源事實或證據要件；不得由候選反推全部事實。輸入摘要涵蓋來源 revision、角色、候選與兩類要件；候選與角色不相容時在落庫前拒絕。
- 離線研究產物以 `generation_kind=OfflineResearch` 保存，不建立 AI operation。分析 run 只有在問句批次與逐題 metadata 都保存後才可標 `Complete`；任何部分失敗保留 `Incomplete`，不得供正常證據評估或當成完成驗收。
- Schema v20 只新增 `completion_status` 與 `generation_kind`。舊 `origin` 保留供相容，檢視以 `COALESCE(generation_kind, origin)` 取得實際來源；舊資料沒有新值時維持原狀，不猜測或回填 AI／人工。
- Schema v21 新增 append-only `evidence_event`：成功證據變更評估保存事件 ID、指定 run、原始要件與影響範圍；禁止 UPDATE／DELETE，不改寫既有 run。失敗評估不保存事件。
- 文件範本原件與正式格式未確認時，不得憑空宣稱產生正式公文；文件版本只追加，檔案與 SQLite 的跨資源提交需要可恢復的操作紀錄。
- 開發代理在各自隔離 Git worktree 實作，不共用測試資料或輸出；共用契約僅由整合負責人修改。B0、G0、L0 公司端和正式驗收缺少證據時為 NOT VERIFIED 或 BLOCKED。
