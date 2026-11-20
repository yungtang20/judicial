# Legal-Skills-Taiwan · 臺灣法域法律推理技能包

由 **Legal-Skills-Chinese**（38 個技能，中國大陸成文法）改作而成的臺灣法域版本：保留原子／複合技能的推理方法，把法域前提（法源位階、先例效力、程序期間、文書體例、名詞、資料庫）換成臺灣現行法。

> ⚠️ **授權與散布**：本包為 CC BY-NC-ND 4.0 之衍生改作，**僅供本機使用**，不得散布、不得商用。見 [`NOTICE.md`](./NOTICE.md)。
>
> ⚠️ **免責**：輸出為供執業人員審閱的草稿，不構成法律意見，不替代律師；AI 推論可能出錯或過時，最終判斷由執業人員負責。

## 快速開始

```text
1. 把需要的技能目錄（skills/ 下任一目錄）放進你的 skills 目錄
2. 用自然語言描述法律任務；模型依 description 觸發技能
3. 需要真實法源時，依 MCP-TWLAW.md 接入檢索工具（未接入則標 [待檢索]）
4. 每一份輸出都須經執業人員審閱
```

## 法域前提放哪裡

| 檔案 | 內容 |
|:--|:--|
| [`AGENTS.md`](./AGENTS.md) | Agent 行為準則：法域、選技、硬規則、優先序 |
| [`JURISDICTION.md`](./JURISDICTION.md) | 法域基線：位階、先例、程序期間、體例、保密、資料源 |
| [`docs/TW-LAW-SOURCES.md`](./docs/TW-LAW-SOURCES.md) | 已查核法源表（含來源 URL、查核日）＋待核清單 |
| [`docs/TERM-MAP.md`](./docs/TERM-MAP.md) | 大陸→臺灣用語與制度對照 |
| [`docs/CONVERSION-CONTRACT.md`](./docs/CONVERSION-CONTRACT.md) | 技能改寫規則（維護本包時必讀） |
| [`MCP-TWLAW.md`](./MCP-TWLAW.md) | 檢索資料源契約（工具無關） |

## 品質門檻

```bash
python tools/lint_tw.py            # 法域殘留、標頭、引用紀律、免責段
python tools/run_evals.py          # 案例判定（離線、確定性）
```

## 授權

衍生改作、local-only；要散布須先走上游授權或 clean-room 重寫（票 #47）。
