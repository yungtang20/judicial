# ADR-0016：經既有外傳 Gateway 接入 Agnes

- 日期：2026-12-05
- 狀態：PROPOSED
- 關聯：GAP-013、GATE-02、GATE-08、GATE-10

## 背景

既有 NVIDIA 合成探針與正式 Desktop 流程得到 HTTP 403，不能形成 Provider 通過證據。環境另有 Agnes OpenAI 相容端點，最小無內容合成探針得到 HTTP 200。產品需要保留同一個隱私與逐次確認邊界，而不是為新供應商另設旁路。

## 決策

- `OpenAiCompatibleClient` 承載原 NVIDIA 的請求、回應與契約驗證。`NvidiaClient` 與 `AgnesClient` 只提供固定 Provider 識別、預設 endpoint 與單一允許 host。
- Agnes 僅加入 `SyntheticTestAllowlist`。不得因此推定真實案件或機關資料已核准傳給 Agnes；真實外傳仍由 `ApprovalBaseline.AllowedProviders` 明列。
- Provider 設定、Composition 組裝與 Desktop 使用同一個 `CaseHost.BuildAiGateway`。Key 僅由目前行程的 `IAiKeyProvider` 保存，連線與生成都先顯示實際外傳內容並逐次確認。
- 只有明確設定 `JUDICIAL3_DEV_DATA_DIRECTORY` 的隔離虛構資料流程可使用 `AllowSynthetic`；Gateway、票據與稽核立場必須一致。預設路徑與真實案件仍使用核准基線，不得由案例名稱或文字推定合成立場。
- 連線失敗必須同時更新設定頁狀態與 toast；不得讓畫面停留在「請先確認」而看似持續等待。

## 後果

- NVIDIA 的 403 與 Agnes 的實測結果分開保存，互不取代。
- Agnes 只解除「可用的合成 Provider」工程阻礙。供應商條款、真實資料授權、模型輸出品質與法律審查仍須獨立證據。
- 新增 OpenAI 相容 Provider 時必須新增固定 host 的衍生 adapter 與明確合成白名單決策，不接受呼叫端任意 URL。

## 驗收

- Agnes adapter 回傳正確 Provider 識別並拒絕非白名單 host。
- Desktop 連線測試顯示實際成功或 HTTP 錯誤，不在預覽後無限期等待。
- Phase3 AI-available 的虛構案件完成預覽、確認、生成、人工處理與重開追溯，才算工程通過。
