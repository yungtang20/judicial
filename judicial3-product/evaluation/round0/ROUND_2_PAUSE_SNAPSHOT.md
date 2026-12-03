# Round 2 進度快照（2026-11-10 17:45，使用者外出前暫停點）

**分支**：`round1-agnes-provider`｜**HEAD**：`06d34b8`｜工作樹乾淨，無未提交工作。

## 已完成

| 項目 | 結果 |
| --- | --- |
| Round 2 尺規臨時計分（run `08-12-53-930Z`，Agnes） | 候選罪名 9/14、錯誤添加 3、要件 28/29、缺口 20/21（`scores-provisional.json`，PENDING_HUMAN_REVIEW） |
| `questions.generate` 產品實作 | Desktop 命令＋NvidiaClient/GeminiClient questions 路徑＋契約驗證（targetId 白名單、逐字引文、purpose 列舉、≤12 題、中立性檢查）＋2 個 client 測試；全套 60 測試 PASS（commit `e5c44c1`） |
| 穩定性 5×5（Agnes） | 25/35 契約通過；offense-set 變異 3–5 版/案——輸出隨機性確認 |
| **管線切換 Gemini＋NVIDIA** | `run.mjs`（唯一管線，Agnes 腳本已刪）：`--provider gemini|nvidia --task analysis|questions|stability`，429/5xx 退避 |
| Gemini `gemini-2.5-flash` analysis run | **7/7 契約通過**（`runs/analysis-gemini-gemini-2-5-flash-2026-11-10T09-34-47-187Z`） |

## Key 狀態

- Gemini：`AQ.Ab8…`（有效；注意第一把 AIza… 被 Google 判洩漏作廢——**key 經對話傳遞有洩漏風險**，正式使用建議換新並走安全通道）
- NVIDIA：`nvapi-3ViG…`（有效，step-5-preview 實測 200）
- Agnes：仍可用但已從管線移除

## 暫停時未完成（bg_13 已中止，無部分寫入）

1. NVIDIA `stepfun-ai/step-5-preview` analysis run——reasoning 模型極慢（單案 >3 分鐘），重啟時建議改用非 reasoning NVIDIA 模型或直接接受「NVIDIA 僅用於 gate 測試，分析主力為 Gemini」。
2. Gemini/NVIDIA 的 `questions` 與 `stability` run。
3. Round 2 交付文件（`ROUND_2_DELIVERY.md`）——素材已齊，只差彙整。
4. 新 key 之後跑的結果須重算臨時計分（目前 scores 是 Agnes 輸出的）。

## 恢復指令

```powershell
cd D:\工作用\judicial\judicial3-product
GEMINI_API_KEY=<key> bun evaluation/round0/pipeline/run.mjs --provider gemini --task questions
NVAPI_KEY=<key> bun evaluation/round0/pipeline/run.mjs --provider nvidia --task analysis --model <非reasoning模型>
```
