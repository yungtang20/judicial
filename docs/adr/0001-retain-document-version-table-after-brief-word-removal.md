# 條陳 Word 匯出移除後保留 document_version 表

T04 取消條陳的 Word 匯出 CTA 後，`document_version` 表（append-only，含既有 Word 版本）與「移送書槽位」的 `register_transfer` 手動登記一併保留，只移除產生新條陳 Word 的命令與按鈕。理由：條陳轉為純文字交付（glossary「條陳」），不再需要自動產 Word；但既有案件的歷史 Word 版本仍須可讀，且表是 append-only、刪除屬 schema 遷移，另決。

_Considered_: 順手刪表／清舊檔——屬 T06 追蹤產物清理的刪除批（需逐項核准、放最後執行），不與 CTA 移除綁同一刀。
