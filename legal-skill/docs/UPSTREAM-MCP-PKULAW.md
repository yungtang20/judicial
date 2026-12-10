# 北大法寶 MCP · 服務與鏈接總表

本文件匯總接入 **[北大法寶 MCP](https://mcp.pkulaw.com)** 所需的全部官方鏈接、配置方式,以及其公開宣傳的各項 MCP 服務。本庫的檢索/核驗類技能(`case-retrieval`、`legal-article-retrieval`、`legal-norm-validity-check`)均通過這套接口獲取真實法律數據。

> **信息可信度聲明**
> 本表分兩類信息:
> - ✅ **官方原文**:直接來自北大法寶官網/控制臺頁面,可靠。
> - ⚠️ **第三方綜述**:服務的功能類別來自公開的第三方文章(如法律從業者綜述),北大法寶官方亦有相應宣傳,但**各服務在 MCP 協議中暴露的確切工具名(tool name)、參數 schema、`SERVICE_ID`,務必以你登錄控制臺後實際看到的為準**,或連接後用 `tools/list` 核實。本庫不臆造工具的確切函數名。

---

## 一、核心入口鏈接(✅ 官方)

| 用途 | 鏈接 |
|---|---|
| MCP 平臺首頁 | https://mcp.pkulaw.com |
| **MCP 應用中心**(在此挑選服務、獲取各服務 `SERVICE_ID`) | https://mcp.pkulaw.com/apis |
| **文檔中心**(接入指南、工具說明) | https://mcp.pkulaw.com/docs |
| MCP 接入指南(直達) | https://mcp.pkulaw.com/docs?doc=mcp-integration |
| **控制臺**(註冊後管理應用與 Token) | https://mcp.pkulaw.com/console |
| 應用 / Token 管理 | https://mcp.pkulaw.com/console/apps |
| 服務定價 | https://mcp.pkulaw.com/pricing |
| CLI 工具(npm 包) | https://www.npmjs.com/package/@pkulaw/mcp-cli |
| 官方示例技能(Gitee `pkulaw-skills`) | https://gitee.com/pkulaw/pkulaw-skills |
| 北大法寶官網(數據詳情) | https://www.pkulaw.com |
| ModelScope 上的官方 MCP Server | https://modelscope.cn/mcp/servers/Pkulaw/pkulaw-mcp-law-search |
| 官方客服 | 400-810-8266 |

---

## 二、統一配置方式(✅ 官方原文)

所有北大法寶 MCP 服務共用**同一套網關與鑑權**:一個 Token,MCP 與 CLI 通用。差別只在 `SERVICE_ID`(每個服務一個)。

### MCP 協議接入(對話式,經大模型)

```json
{
  "mcpServers": {
    "pkulaw-law-semantic": {
      "url": "https://apim-gw.pkulaw.com/{SERVICE_ID}/mcp",
      "headers": {
        "Authorization": "Bearer YOUR_TOKEN"
      }
    }
  }
}
```

- `{SERVICE_ID}`:在[應用中心](https://mcp.pkulaw.com/apis)選定某服務後獲得,**每個服務不同**。要同時用多個服務,就在 `mcpServers` 裏配多個條目(各用各的 `SERVICE_ID`,可共用同一個 Token)。
- `YOUR_TOKEN`:在[控制臺](https://mcp.pkulaw.com/console/apps)創建應用後獲得。
- 適用客戶端:Claude Code / Claude Desktop、Cursor、Dify 等任何兼容 MCP 的客戶端,字段相同。
- 特點:自然語言觸發,有 Token 消耗(加載 schema + LLM 推理上下文)。

### CLI 接入(腳本式,不經大模型)

```bash
npm install -g @pkulaw/mcp-cli
pkulaw-mcp init --authorization "Bearer YOUR_TOKEN"
pkulaw-mcp law-semantic search_article "勞動合同解除"
```

- 特點:固定命令直接執行、返回結構化 JSON、**零 LLM 消耗**,適合批量查詢、腳本與內部系統對接。
- 上面 `law-semantic search_article` 爲官網示例命令(✅ 官方原文)。其餘命令組/子命令請見 `pkulaw-mcp --help` 或 [CLI 文檔](https://www.npmjs.com/package/@pkulaw/mcp-cli)。

---

## 三、數據規模(✅ 官方原文)

| 數據庫 | 規模 | 說明 |
|---|---|---|
| 法律法規庫 | 500 萬+ | 全面準確,實時更新 |
| 司法案例庫 | 1.6 億+ | 內容健全,覆蓋全面 |
| 行政執法庫 | 4250 萬+ | 執法實務 |
| 檢察文書庫 | 820 萬+ | 檢察實務 |
| 法學期刊庫 | 45 萬+ | 學術前沿 |
| 專題參考庫 | 30+ | 專業分類 |
| 官方稱 MCP 服務總數 | **10+** | —— |

---

## 四、MCP 服務一覽(⚠️ 功能類別爲第三方綜述,確切工具名以控制臺/`tools/list` 為準)

下表是北大法寶公開宣傳的 MCP 服務類別。**"對應本庫技能"一列是本庫的接入建議**,即每個技能在執行檢索/核驗步驟時,期望調用哪一類法寶服務。

| # | 服務類別 | 大致功能 | 餵給本庫哪個技能 |
|---|---|---|---|
| 1 | 法律法規**語義檢索** | 自然語言檢索法規/法條 | `legal-article-retrieval` |
| 2 | 司法案例**語義檢索** | 自然語言檢索類案/判決 | `case-retrieval` |
| 3 | 法律法規**關鍵詞檢索** | 標題/正文關鍵詞精確匹配法規(注:據第三方綜述,目前較基礎,約返回前 10 條) | `legal-article-retrieval` |
| 4 | 法條**關鍵詞檢索** | 關鍵詞定位具體條文 | `legal-article-retrieval` |
| 5 | 司法案例**關鍵詞檢索** | 關鍵詞檢索案例 | `case-retrieval` |
| 6 | **法條/案號識別與溯源** | 從文本中識別法條/案號並溯源到原文與出處 | `legal-norm-validity-check`、`legal-article-retrieval` |
| 7 | **修正法條生成幻覺** | 校驗/糾正模型生成的法條,識別條號錯位、版本過期、虛構條文 | `legal-norm-validity-check` |
| … | 其餘服務(官方稱"10+") | 見[應用中心](https://mcp.pkulaw.com/apis) | 按需 |

> 第 3、第 6、第 7 項的功能描述源自公開第三方綜述([程序員如何準確高效查詢法律法規?· 知乎](https://zhuanlan.zhihu.com/p/1996361054247219729)),僅供選型參考;能力的實際範圍、限制與確切工具名,請以官方應用中心與文檔中心為準。

---

## 五、本庫三個技能的接入說明

| 技能 | 接入說明 | 主要調用的法寶服務 |
|---|---|---|
| 案例檢索 `case-retrieval` | [skills/case-retrieval/README.md](./skills/case-retrieval/README.md) | 司法案例語義/關鍵詞檢索 |
| 法條檢索 `legal-article-retrieval` | [skills/legal-article-retrieval/README.md](./skills/legal-article-retrieval/README.md) | 法律法規語義/關鍵詞檢索、法條識別溯源 |
| 法條效力核驗 `legal-norm-validity-check` | [skills/legal-norm-validity-check/README.md](./skills/legal-norm-validity-check/README.md) | 法條識別與溯源、修正法條生成幻覺 |

---

## 六、安全與責任

- **Token 不入庫**:Token 與 `SERVICE_ID` 只配置在你本地的 MCP 客戶端,**絕不寫進任何 SKILL.md 或提交到本倉庫**。
- **不接也能跑**:未接入任何數據庫時,技能仍可運行,但所有案例/法條須標註 `[待檢索]` / `[待查]`,**絕不編造**。
- **可替換**:本庫技能只依賴"檢索/溯源"這一抽象接口,任何等價的 MCP 服務或自建檢索 API 都可替換北大法寶,無需改動 `SKILL.md`。
- **最終責任**:無論數據來源,所有輸出均爲供執業法律專業人員審閱的草稿,最終判斷與責任由執業人員承擔。

---

> 接入範式參考 [fayayy888/legal-document-assistant](https://github.com/fayayy888/legal-document-assistant) 的 `anli-jiansuo` 技能。
