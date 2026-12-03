# Legal-Skills-Chinese 適用性初評

- 來源查閱：2026-11-15；[固定 commit `31de6be315022808b359fd7bcf0cb8bdf1d85314`](https://github.com/THUYRan/Legal-Skills-Chinese/tree/31de6be315022808b359fd7bcf0cb8bdf1d85314)。僅研究、未安裝或複製技能原文。
- 來源 [README](https://github.com/THUYRan/Legal-Skills-Chinese/blob/31de6be315022808b359fd7bcf0cb8bdf1d85314/README.md) 自述以中國大陸成文法為預設並標示 CC BY-NC-ND 4.0；對本產品的授權與特定用途是否適用尚未經法律審查。
- 下表只比較抽象方法，不表示已驗證臺灣法規、證據能力、警察程序或模型品質。臺灣官方法源、行為時點和機關手冊須另行核對。

| 來源技能 | 可評估的輸入 → 輸出 | 風險與本產品處置 |
|---|---|---|
| [結構化要素](https://github.com/THUYRan/Legal-Skills-Chinese/blob/31de6be315022808b359fd7bcf0cb8bdf1d85314/skills/structured-element-extraction/SKILL.md) | 材料與規範 → 要素、來源及待查事項 | 來源含大陸刑事框架與完整性／信心宣示；不得當作臺灣要件或已證明，且詢問可在資訊不完整時繼續。 |
| [事實抽取](https://github.com/THUYRan/Legal-Skills-Chinese/blob/31de6be315022808b359fd7bcf0cb8bdf1d85314/skills/legal-element-extraction/SKILL.md) | 敘述 → 陳述片段、類型、缺口 | 轉寫可能增加未陳述內容或主觀狀態；保留原文、陳述者與未證實標記，不將整理後文字自動視為事實。 |
| [爭點識別](https://github.com/THUYRan/Legal-Skills-Chinese/blob/31de6be315022808b359fd7bcf0cb8bdf1d85314/skills/dispute-issue-identification/SKILL.md) | 各方資料 → 不同主張與問題 | 偵查初期可能尚無另一方說法；不可因未陳述便虛構對立立場或視為無爭議。 |
| [規範效力檢查](https://github.com/THUYRan/Legal-Skills-Chinese/blob/31de6be315022808b359fd7bcf0cb8bdf1d85314/skills/legal-norm-validity-check/SKILL.md) | 已檢索規範 → 身分、版本與時間資料 | 來源法律階層、機關與規則屬中國法；不移植，臺灣效力及個案適用未核實時標待查。 |
| [證據評估](https://github.com/THUYRan/Legal-Skills-Chinese/blob/31de6be315022808b359fd7bcf0cb8bdf1d85314/skills/evidence-evaluation/SKILL.md) | 材料清單 → 來源、缺口及可能矛盾 | 原證據規則、證明門檻及數值不可沿用；系統不得自動裁決證據真偽或可採性。 |
| [演繹推理](https://github.com/THUYRan/Legal-Skills-Chinese/blob/31de6be315022808b359fd7bcf0cb8bdf1d85314/skills/deductive-reasoning/SKILL.md) | 規範、陳述 → 可追溯的條件式推論 | 原例含將缺失當不存在的表述；禁止採用。形式有效不證明前提真實或法律適用。 |
| [假說推理](https://github.com/THUYRan/Legal-Skills-Chinese/blob/31de6be315022808b359fd7bcf0cb8bdf1d85314/skills/Legal-Abductive-Reasoning/SKILL.md) | 不完整資訊 → 可檢驗的替代假說 | 不採用固定假說數、評星或從少數共現直接認定因果；假說不得變成已證實事實。 |
| [衝突處理](https://github.com/THUYRan/Legal-Skills-Chinese/blob/31de6be315022808b359fd7bcf0cb8bdf1d85314/skills/conflict-resolution/SKILL.md) | 多份資料 → 差異與待查項目 | 不採用來源的中國法源位階、證據優先序或自動取捨；保留各原文與相反資料。 |
| [證據連結](https://github.com/THUYRan/Legal-Skills-Chinese/blob/31de6be315022808b359fd7bcf0cb8bdf1d85314/skills/evidence-argument-chain/SKILL.md) | 主張、要件及材料 → 可回查關聯 | 關聯不是證明力或成立結論；不採星級推定，問答涵蓋亦不等於犯罪成立。 |

## 驗證狀態

- 來源固定與方法風險盤點：**PASS（資料查閱）**；不等於法律評估通過。
- 依 Core 13 鎖定人工審閱案例、評分與 SHA-256，再做同條件 A/B：**NOT_RUN**。現有 G01–G07 為待審草案，不冒稱已核准。
- 臺灣法源、原手冊與特定程序的實質審核：**NOT_RUN**。
- **NO-GO**：目前沒有人工評分與可靠的同條件改善證據；不將第三方技能或其法域假設導入產品。
