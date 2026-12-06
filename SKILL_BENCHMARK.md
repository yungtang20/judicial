# SKILL_BENCHMARK.md — Loop 4 工程契約消融結果

**狀態**：ENGINEERING_CONTRACT_NOT_LEGAL_REVIEW。此分數只衡量固定合成案件的工程覆蓋，不是人工法律正確性評分，不作統計顯著性宣稱。A/B 目錄與 A/C manifest 為暫存重建，方法見 `evaluation/loop4/run-ablation.mjs`。

| 組別 | 三次平均 | 範圍 | 原始輸出雜湊一致 |
|---|---:|---:|---|
| A | 18.7500 | 18.7500–18.7500 | 是 |
| B | 26.6667 | 26.6667–26.6667 | 是 |
| C | 92.0833 | 92.0833–92.0833 | 是 |
| H | 100.0000 | 100.0000–100.0000 | 是 |

| 比較 | 分數差異 |
|---|---:|
| B−A（法源擴充） | 7.9167 |
| C−A（案類擴充） | 73.3333 |
| H−A（合併） | 81.2500 |

## 重現

```bash
node evaluation/loop4/run-ablation.mjs --output <輸出目錄>
```

每組每次的 `evaluation.json` 保存模型、版本、輸入／法源／組件雜湊、耗時、原始輸出雜湊與逐案分數；`raw-TEST-*.json` 保存完整原始輸出。deterministic analyzer 不呼叫 AI，API 成本與 token 為 0／不適用。

## 限制

- 不是黃金案例法律審查；LEGAL_REVIEW 仍 PENDING。
- 未隔離量測核心爭點 UI、反向複核或實際 LLM 品質。
- 樣本為固定合成案件，不能外推實務正確率。
