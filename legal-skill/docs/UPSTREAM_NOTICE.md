# NOTICE — 來源、授權與衍生狀態

## 上游

- 名稱：**Legal-Skills-Chinese**（中文法律推理技能庫，38 個 Agent Skills）
- 本機來源：`../Legal-Skills-Chinese-main/`（本 repo 內之唯讀複本，未修改）
- 上游授權：**Creative Commons CC BY-NC-ND 4.0**
  - 可 fork、複製、再散布，**須保留署名**
  - **不得散布修改版本**（NoDerivatives）
  - **不得用於商業目的**（NonCommercial）
- 上游 README「许可与责任」節為授權聲明所在（上游未另附 LICENSE 檔）。

## 本包

- 名稱：**Legal-Skills-Taiwan**（臺灣法域技能包）
- 性質：上述著作之**衍生改作**（法域前提、名詞、制度、示例改以臺灣法律為準；推理方法沿用）
- 狀態：**local-only**
  - 目錄列入 `.git/info/exclude`，不進任何 remote
  - 不得以任何形式散布（上傳、打包、交付第三人、嵌入可散布產品）
  - 不得商業使用
- 依據：`../docs/adr/0002-taiwan-skill-pack-stays-local.md`

## 要散布時

三條路徑，須先經決策（票 #47）：

1. 向上游取得授權／改授權（上游 README 留有聯絡信箱）——可保留改作內容。
2. Clean-room 重寫——只沿用不受著作權保護的方法論，文字與結構另寫，可散布。
3. 維持本機——現狀。

在路徑選定前，本包不得離開本機。
