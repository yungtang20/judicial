狀態：ABORTED_BEFORE_AI_CALL
原因：環境存在 JUDICIAL3_E2E_AI_KEY，且 JUDICIAL3_E2E_AI_PROVIDER=NVIDIA、MODEL=z-ai/glm-5.3-flash；此模型屬中國大陸模型，且無本輪授權證據，違反 GOAL G09 與使用者「已授權測試 Provider」限制。
處置：在 ai-available 情境開始前終止流程；僅完成建案與來源步驟，未發生任何 AI 外傳。
重跑：以 env -u 清除 JUDICIAL3_E2E_AI_KEY／PROVIDER／MODEL 後執行，AI 步驟預期 NOT_RUNNABLE。
