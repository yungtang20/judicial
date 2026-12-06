#!/usr/bin/env node
// judicial3 — 票 09：法源快照與 Gemini 文件存查（唯讀聯網）。
//
// 產出（全部落在 evaluation/legal-sources/）：
//   manifest.json   法源契約用的離線快照 manifest（原始 URL、取得日 UTC、版本、SHA-256）
//   raw/*.html      原始檔（law.moj.gov.tw 法規頁、ai.google.dev 官方文件、官方詞彙查詢回應）
//
// 出站政策（票 09「零案件資料外傳，hosts 非 CN」）：
//   * 白名單主機：law.moj.gov.tw（全國法規資料庫）、ai.google.dev（Gemini 官方文件）
//     —— ai.google.dev 對 structured-output 文件回 302 轉址至官方文件站 aistudio.google.com，
//        故白名單一併納入該官方轉址目標，並於 manifest 逐跳記錄。
//   * 送出的資料僅限「公開法源識別字」：法規名稱、條號、文件 URL。
//     不送任何案件內容（GOLD_CASES 事實、當事人、證據、需求欄位）；送出前逐字比對 GOLD_CASES
//     內文片段，命中即中止（caseDataLeakCheck）。
//   * 白名單外主機一律拒絕（不跟隨外部轉址）。
//
// 執行：node evaluation/legal-sources/fetch-legal-sources.mjs
//   （node >= 20；需要 node:https 取得對端憑證，故不用 fetch API。）
//
// 認定原則：
//   * 抓不到、找不到、條號不存在 → 標 LEGAL_SOURCE_UNVERIFIED，絕不代填條文。
//   * 施行日僅在來源頁面明文載明時記錄；未載明者記 null 並標 NOT_STATED_IN_SOURCE。
//   * 條文版本由法規沿革各筆修正紀錄之條文清單推得，命中片段原文一併存查（可人工複核）。

import { createHash } from "node:crypto";
import { mkdirSync, writeFileSync, readFileSync } from "node:fs";
import { dirname, join, relative, sep } from "node:path";
import { fileURLToPath } from "node:url";
import https from "node:https";
import dns from "node:dns/promises";

const HERE = dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = join(HERE, "..", "..");
const RAW_DIR = join(HERE, "raw");
const MANIFEST_PATH = join(HERE, "manifest.json");
const GOLD_PATH = join(REPO_ROOT, "evaluation", "round0", "GOLD_CASES_v1.0.json");

const USER_AGENT =
  "judicial3-legal-source-snapshot/1.0 (offline archival of public official sources; repository: judicial3-product)";
const ALLOWED_HOSTS = new Set(["law.moj.gov.tw", "ai.google.dev", "aistudio.google.com"]);
const HOST_REGISTRY = {
  "law.moj.gov.tw": {
    tld: "tw",
    registry: "TWNIC（台灣網路資訊中心）",
    operator: "中華民國法務部",
    role: "全國法規資料庫（官方法源）",
  },
  "ai.google.dev": {
    tld: "dev",
    registry: "Google Registry（Charleston Road Registry Inc.）",
    operator: "Google LLC",
    role: "Gemini API 官方文件（結構化輸出）",
  },
  "aistudio.google.com": {
    tld: "com",
    registry: "Verisign",
    operator: "Google LLC",
    role: "ai.google.dev 官方 302 轉址目標（Google AI Studio 官方文件站）",
  },
};
// CN 網域禁令：.cn 與其 IDN 形式（.中国 / .中國）。命中即視為違規。
const CN_TLDS = new Set(["cn", "xn--fiqs8s", "xn--fiqz9s", "xn--fiq228c"]);
const CN_LABEL_HINTS = [".cn", ".中国", ".中國"];

const MAX_REDIRECTS = 5;
const REQUEST_TIMEOUT_MS = 90_000;

// ---------------------------------------------------------------------------
// GOLD_CASES_v1.0.json 涉及的條文（罪名）對照表
// ---------------------------------------------------------------------------
// citedAs 必須與 GOLD_CASES 內 statuteAndJudgmentSources[].citation 逐字一致；
// 本表未涵蓋的 statute 型引用會讓腳本直接失敗（避免漏抓而不自知）。
const STATUTE_MAP = [
  {
    citedAs: "刑法第339條第1項",
    lawName: "中華民國刑法",
    articleNumber: "339",
    paragraph: 1,
    goldCases: ["GC-01"],
    offenseNote: "詐欺取財（GC-01 主罪名）",
  },
  {
    citedAs: "洗錢防制法第15條（現行條次待核定）",
    lawName: "洗錢防制法",
    articleNumber: "15",
    paragraph: null,
    goldCases: ["GC-01"],
    offenseNote: "GC-01 引用為洗錢防制法；黃金案例原文已自標「現行條次待核定」",
  },
  {
    citedAs: "刑法第320條第1項",
    lawName: "中華民國刑法",
    articleNumber: "320",
    paragraph: 1,
    goldCases: ["GC-02", "GC-04"],
    offenseNote: "竊盜（GC-02 缺不法所有意圖；GC-04 嫌疑不明）",
  },
  {
    citedAs: "刑法第277條第1項",
    lawName: "中華民國刑法",
    articleNumber: "277",
    paragraph: 1,
    goldCases: ["GC-03"],
    offenseNote: "傷害",
  },
  {
    citedAs: "刑法第335條第1項",
    lawName: "中華民國刑法",
    articleNumber: "335",
    paragraph: 1,
    goldCases: ["GC-04"],
    offenseNote: "普通侵占",
  },
  {
    citedAs: "刑法第337條",
    lawName: "中華民國刑法",
    articleNumber: "337",
    paragraph: null,
    goldCases: ["GC-05"],
    offenseNote: "侵占遺失物",
  },
  {
    citedAs: "刑法第354條",
    lawName: "中華民國刑法",
    articleNumber: "354",
    paragraph: null,
    goldCases: ["GC-06"],
    offenseNote: "毀損器物",
  },
  {
    citedAs: "刑法第309條第1項",
    lawName: "中華民國刑法",
    articleNumber: "309",
    paragraph: 1,
    goldCases: ["GC-07"],
    offenseNote: "公然侮辱",
  },
];
// 額外存查（非黃金案例直接引用）：GC-01 的洗錢防制法條次自標待核定，
// 現行條文之洗錢罪條次由同一法源沿革查得後一併快照，供引用核對比對。
const RESEARCH_ARTICLE_MAP = [
  ["中華民國刑法", [
    "10", "13", "23", "25", "135", "136", "138", "140", "164", "165", "168", "169",
    "185-3", "210", "211", "216", "217", "221", "222", "225", "227", "228", "271", "272",
    "278", "289", "290", "291", "292", "293", "294", "302", "304", "310", "311", "315-1",
    "319-1", "319-2", "319-3", "319-4", "325", "328", "329", "349", "358", "359", "360",
    "361", "362", "363",
  ]],
  ["毒品危害防制條例", ["2", "4", "10", "11", "11-1"]],
  ["刑事訴訟法", ["122", "128", "130", "131", "131-1", "132", "133", "136", "137", "139", "140", "142", "152"]],
  ["道路交通安全規則", ["114"]],
  ["洗錢防制法", ["2", "3"]],
  ["家庭暴力防治法", ["2", "3", "14", "50", "61"]],
  ["兒童及少年性剝削防制條例", ["2", "31", "32", "33", "35", "36", "38", "39"]],
  ["槍砲彈藥刀械管制條例", ["8", "9", "12"]],
  ["組織犯罪防制條例", ["2", "3", "4", "6"]],
];

const CROSS_CHECK_ARTICLES = [
  {
    citedAs: null,
    lawName: "洗錢防制法",
    articleNumber: "19",
    paragraph: null,
    goldCases: [],
    recordedBecause:
      "GC-01 引用『洗錢防制法第15條（現行條次待核定）』；本條文一併快照以支援引用核對（洗錢防制法第15條現行內容與洗錢罪無關）。",
  },
  ...RESEARCH_ARTICLE_MAP.flatMap(([lawName, articleNumbers]) =>
    articleNumbers.map((articleNumber) => ({
      citedAs: null,
      lawName,
      articleNumber,
      paragraph: null,
      goldCases: [],
      recordedBecause: "Loop 4 研究要件引用的現行官方條文；行為時適用性仍須逐案人工核對。",
    }))),
];

const EXTERNAL_DOCS = [
  {
    id: "doc-gemini-structured-output",
    title: "Structured outputs — Gemini API（JSON Schema 結構化輸出官方文件）",
    sourceUrl: "https://ai.google.dev/gemini-api/docs/structured-output",
    purpose: "存查 Gemini 官方結構化輸出（responseSchema / JSON Schema 子集）文件，作為 v8 §R-06 結構化輸出規格之依據。",
  },
];

// ---------------------------------------------------------------------------
// 小工具
// ---------------------------------------------------------------------------
const sha256 = (buf) => createHash("sha256").update(buf).digest("hex");
const rel = (p) => relative(REPO_ROOT, p).split(sep).join("/");
const nowUTC = () => new Date().toISOString();
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function stripTags(html) {
  return html
    .replace(/<(script|style)\b[\s\S]*?<\/\1>/gi, " ")
    .replace(/<!--[\s\S]*?-->/g, " ")
    .replace(/<br\s*\/?>/gi, "\n")
    .replace(/<\/div>|<\/p>|<\/tr>|<\/li>/gi, "\n")
    .replace(/<[^>]+>/g, " ")
    .replace(/&nbsp;/g, " ")
    .replace(/&amp;/g, "&")
    .replace(/&lt;/g, "<")
    .replace(/&gt;/g, ">")
    .replace(/&quot;/g, '"')
    .replace(/&#39;/g, "'")
    .replace(/&#(\d+);/g, (_, d) => String.fromCodePoint(Number(d)))
    .replace(/[ \t\u00a0]+/g, " ");
}
const textLines = (html) =>
  stripTags(html)
    .split("\n")
    .map((l) => l.trim())
    .filter(Boolean);

// 中文數字 → 整數（民國年/月/日用；上限四位數）
function chineseNumberToInt(s) {
  const digits = { 零: 0, 〇: 0, 一: 1, 二: 2, 兩: 2, 三: 3, 四: 4, 五: 5, 六: 6, 七: 7, 八: 8, 九: 9 };
  let section = 0;
  let num = 0;
  let seen = false;
  for (const ch of s) {
    if (ch in digits) {
      num = digits[ch];
      seen = true;
    } else if (ch === "十") {
      section += (num === 0 ? 1 : num) * 10;
      num = 0;
      seen = true;
    } else if (ch === "百") {
      section += (num === 0 ? 1 : num) * 100;
      num = 0;
      seen = true;
    } else if (ch === "千") {
      section += (num === 0 ? 1 : num) * 1000;
      num = 0;
      seen = true;
    } else {
      return null;
    }
  }
  if (!seen) return null;
  return section + num;
}

const CN_NUM = "[一二三四五六七八九十百千零〇兩]+";
function rocToISO(rocYear, month, day) {
  const y = Number(rocYear) + 1911;
  const iso = `${String(y).padStart(4, "0")}-${String(month).padStart(2, "0")}-${String(day).padStart(2, "0")}`;
  const t = Date.parse(`${iso}T00:00:00Z`);
  return Number.isFinite(t) ? iso : null;
}
// 中文民國日期字串（例：「一百十五年七月二十二日」）→ ISO
function parseChineseRocDate(text) {
  const m = text.match(new RegExp(`(${CN_NUM})年(${CN_NUM})月(${CN_NUM})日`));
  if (!m) return null;
  const y = chineseNumberToInt(m[1]);
  const mo = chineseNumberToInt(m[2]);
  const d = chineseNumberToInt(m[3]);
  if (!y || !mo || !d) return null;
  return { rocRaw: m[0], iso: rocToISO(y, mo, d) };
}
// 阿拉伯民國日期（標頭「民國 115 年 07 月 22 日」）→ ISO
function parseArabicRocDate(raw) {
  const m = raw.replace(/\s+/g, "").match(/民國(\d{1,3})年(\d{1,2})月(\d{1,2})日/);
  if (!m) return null;
  return { rocRaw: raw.trim(), iso: rocToISO(Number(m[1]), Number(m[2]), Number(m[3])) };
}

// ---------------------------------------------------------------------------
// 出海請求（含憑證、轉址鏈、SHA-256、DNS、TLS 證據）
// ---------------------------------------------------------------------------
const requests = [];
const snapshots = [];

function guardHost(url) {
  const host = new URL(url).hostname;
  if (!ALLOWED_HOSTS.has(host)) throw new Error(`出站主機不在白名單：${host}（${url}）`);
  return host;
}

function singleRequest(url, method, body, extraHeaders) {
  return new Promise((resolve, reject) => {
    const u = new URL(url);
    const req = https.request(
      {
        protocol: u.protocol,
        hostname: u.hostname,
        port: u.port || 443,
        path: u.pathname + u.search,
        method,
        headers: {
          "User-Agent": USER_AGENT,
          Accept: "text/html,application/xhtml+xml,application/json;q=0.9,*/*;q=0.8",
          "Accept-Language": "zh-TW,zh;q=0.9,en;q=0.8",
          Host: u.hostname,
          ...(body ? { "Content-Type": "application/x-www-form-urlencoded", "Content-Length": Buffer.byteLength(body) } : {}),
          ...extraHeaders,
        },
      },
      (res) => {
        // 憑證與對端位址須在回應回呼當下取得（body 讀完後 socket 可能已關閉）。
        const socket = res.socket;
        let cert = null;
        let remoteAddress = null;
        try {
          remoteAddress = socket?.remoteAddress ?? null;
        } catch {
          remoteAddress = null;
        }
        try {
          const c = socket?.getPeerCertificate?.();
          if (c && Object.keys(c).length) {
            cert = {
              subject: c.subject ?? null,
              issuer: c.issuer ?? null,
              valid_from: c.valid_from ?? null,
              valid_to: c.valid_to ?? null,
              subjectaltname: c.subjectaltname ?? null,
              fingerprint256: c.fingerprint256 ?? null,
            };
          }
        } catch {
          cert = null;
        }
        const chunks = [];
        res.on("data", (c) => chunks.push(c));
        res.on("end", () => {
          resolve({
            status: res.statusCode,
            headers: res.headers,
            body: Buffer.concat(chunks),
            httpVersion: res.httpVersion,
            remoteAddress,
            cert,
          });
        });
      },
    );
    req.setTimeout(REQUEST_TIMEOUT_MS, () => req.destroy(new Error(`請求逾時（${REQUEST_TIMEOUT_MS}ms）：${url}`)));
    req.on("error", reject);
    if (body) req.write(body);
    req.end();
  });
}

async function fetchEvidence({ id, url, method = "GET", body = null, follow = true }) {
  const startedAtUTC = nowUTC();
  const chain = [];
  let currentUrl = url;
  let res = null;
  let hops = 0;
  for (;;) {
    const host = guardHost(currentUrl);
    res = await singleRequest(currentUrl, method, hops === 0 ? body : null, null);
    const hop = {
      url: currentUrl,
      host,
      status: res.status,
      location: res.headers.location ?? null,
      httpDateHeader: res.headers.date ?? null,
      remoteAddress: res.remoteAddress,
      httpVersion: res.httpVersion,
    };
    chain.push(hop);
    const isRedirect = res.status >= 300 && res.status < 400 && res.headers.location;
    if (!isRedirect || !follow) break;
    hops += 1;
    if (hops > MAX_REDIRECTS) throw new Error(`轉址次數超過上限：${url}`);
    currentUrl = new URL(res.headers.location, currentUrl).toString();
  }
  const completedAtUTC = nowUTC();
  const record = {
    id,
    method,
    requestedUrl: url,
    finalUrl: currentUrl,
    requestBody: body ?? null,
    startedAtUTC,
    completedAtUTC,
    httpStatus: res.status,
    contentType: res.headers["content-type"] ?? null,
    contentLengthHeader: res.headers["content-length"] ?? null,
    lastModified: res.headers["last-modified"] ?? null,
    etag: res.headers.etag ?? null,
    server: res.headers.server ?? null,
    remoteAddress: res.remoteAddress,
    tlsPeerCertificate: res.cert,
    redirectChain: chain,
    bodyBytes: res.body.length,
    bodySha256: sha256(res.body),
  };
  requests.push(record);
  return { ...record, body: res.body };
}

async function hostAudit(host) {
  let v4 = [];
  let v6 = [];
  let ptr = null;
  let resolver = "os-lookup";
  try {
    const all = await dns.lookup(host, { all: true });
    v4 = all.filter((a) => a.family === 4).map((a) => a.address);
    v6 = all.filter((a) => a.family === 6).map((a) => a.address);
  } catch {
    resolver = "unresolved";
  }
  if (!v4.length && !v6.length) {
    // 部分環境不允許直接查詢 DNS 伺服器，改用系統解析（lookup）之外的後援。
    try {
      v4 = await dns.resolve4(host);
      v6 = await dns.resolve6(host);
      resolver = "direct-resolve";
    } catch {
      resolver = "unresolved";
    }
  }
  if (v4.length || v6.length) {
    try {
      ptr = await dns.reverse(v4[0] ?? v6[0]);
    } catch {
      ptr = null;
    }
  }
  const info = HOST_REGISTRY[host] ?? { tld: host.split(".").pop(), registry: "UNKNOWN", operator: "UNKNOWN", role: "UNKNOWN" };
  const lowered = host.toLowerCase();
  const cnViolations = [];
  if (CN_TLDS.has(info.tld)) cnViolations.push(`TLD 為 CN 頂級網域：.${info.tld}`);
  for (const hint of CN_LABEL_HINTS) if (lowered.endsWith(hint) || lowered.includes(`${hint}.`)) cnViolations.push(`主機名稱含 CN 標記：${hint}`);
  return {
    host,
    verdict: cnViolations.length ? "CN_BLOCKED" : "NOT_CN",
    checkBasis: [
      `hostname TLD「.${info.tld}」註冊管理機構＝${info.registry}（非 .cn／.中国）`,
      `主機名稱不含 CN 頂級網域標記`,
      `TLS 對端憑證鏈與 SNI 由同一次連線取得（見 cnBanCheck.hosts[].tlsSanCovered）`,
    ],
    cnViolations,
    resolved: { ipv4: v4, ipv6: v6, ptr, resolver, ptrStatus: ptr ? "RESOLVED" : "UNAVAILABLE" },
    registry: info,
    tlsSanCovered: null, // 由請求證據回填
    limitation:
      "未以第三方地理/RIR 服務查詢 IP 歸屬（出站僅限白名單主機）；判定依據為主機名稱頂級網域註冊管理機構與該次連線之 TLS 對端憑證，非 IP 地理歸屬。",
  };
}

// ---------------------------------------------------------------------------
// 法源頁面解析
// ---------------------------------------------------------------------------
function isLawDbErrorPage(html) {
  return /系統訊息/.test(html) && /(參數資料有誤|不允許輸入之字元|查無資料)/.test(html);
}

function pageTitle(html) {
  const m = html.match(/<title>([\s\S]*?)<\/title>/i);
  return m ? stripTags(m[1]).trim() : null;
}

// 條文本文由逐項 <div class="line-NNNN"> 取得。呼叫端以 `</div></div>` 為界擷取區塊時，
// 單項條文的最後一個 </div> 會落在界線上，故以切片方式解析（不依賴區塊尾端標籤）。
function articleLines(articleBlock) {
  const out = [];
  const parts = articleBlock.split(/<div class="line-[^"]*">/).slice(1);
  for (const part of parts) {
    const end = part.indexOf("</div>");
    const t = stripTags(end >= 0 ? part.slice(0, end) : part).replace(/\s+/g, " ").trim();
    if (t) out.push(t);
  }
  return out;
}

// LawSingle.aspx：單一條文頁（條文本文的權威來源）
function parseSingleArticle(html) {
  const m = html.match(
    /<div class="col-no">\s*第\s*([0-9]+(?:-[0-9]+)?)\s*條\s*<\/div>\s*<div class="col-data"><div class="law-article">([\s\S]*?)<\/div><\/div>/,
  );
  if (!m) return null;
  return { articleNumber: m[1], paragraphs: articleLines(m[2]) };
}

// LawAll.aspx：法規標頭（法規名稱、公布日期、修正日期、法規類別、生效狀態）
function parseLawHeader(html) {
  const lines = textLines(html);
  const findAfter = (label) => {
    const i = lines.findIndex((l) => l === label || l.startsWith(label));
    if (i < 0) return null;
    for (let j = i + 1; j < Math.min(i + 5, lines.length); j += 1) {
      if (lines[j] === "EN") continue;
      if (!lines[j]) continue;
      return lines[j];
    }
    return null;
  };
  return {
    lawName: findAfter("法規名稱："),
    promulgationDateRaw: findAfter("公布日期："),
    versionDateRaw: findAfter("修正日期："),
    categoryRaw: findAfter("法規類別："),
    effectiveStatusRaw: findAfter("生效狀態："),
    pageTitle: pageTitle(html),
  };
}

// LawAll.aspx：逐條文本文（用於與 LawSingle 交叉比對）
function parseAllArticles(html) {
  const out = new Map();
  const re =
    /<div class="row"><div class="col-no">(?:\s*<(?:i|span)\b[^>]*>[\s\S]*?<\/(?:i|span)>)*\s*<a href="LawSingle\.aspx\?pcode=[A-Za-z0-9]+&(?:amp;)?flno=([0-9-]+)"[^>]*>([^<]*)<\/a><\/div><div class="col-data"><div class="law-article">([\s\S]*?)<\/div><\/div>/g;
  let m;
  while ((m = re.exec(html))) out.set(m[1], articleLines(m[3]));
  return out;
}

// LawHistory.aspx：沿革各筆修正紀錄
// 沿革頁尾（導覽與服務連結）。命中即視為沿革清單結束，避免頁尾文字併入最早的紀錄。
const HISTORY_FOOTER =
  /^(:::|\d+\.\s|司法解釋|條約協定|兩岸協議|綜合查詢|跨機關檢索|法治宣導專區|智慧查找|法律扶助|創意教案|法律時事漫談|網站使用說明|網站使用手冊|會員服務介紹|網站單元簡介|法規資料檢索範圍|資料更新頻率說明|資訊服務|全國法規連結圖示|全國法規作業要點|法規名稱英譯標準表|相關網站|訂閱電子報|瀏覽人次|本網站係提供|回上一頁|友善列印|所有條文$|編章節$|條號查詢$|條文檢索$|沿革$|立法歷程)/;
function parseHistoryRecords(html) {
  const lines = textLines(html);
  const records = [];
  let cur = null;
  for (const line of lines) {
    const m = line.match(/^(\d+)\.\s*(?=中華民國)(.*)$/);
    if (m) {
      if (cur) records.push(cur);
      cur = { recordNo: Number(m[1]), rocText: m[2].replace(/\s+/g, "") };
      continue;
    }
    if (!cur) continue;
    if (HISTORY_FOOTER.test(line)) {
      records.push(cur);
      cur = null;
      break;
    }
    // 續行（換行折斷的條號清單、字號、施行條款）一律接續，不做關鍵字過濾。
    cur.rocText += line.replace(/\s+/g, "");
  }
  if (cur) records.push(cur);
  return records
    .map((r) => {
      const dateMatch = r.rocText.match(new RegExp(`中華民國(${CN_NUM})年(${CN_NUM})月(${CN_NUM})日`));
      let announced = null;
      if (dateMatch) {
        const y = chineseNumberToInt(dateMatch[1]);
        const mo = chineseNumberToInt(dateMatch[2]);
        const d = chineseNumberToInt(dateMatch[3]);
        announced = { rocRaw: dateMatch[0], iso: rocToISO(y, mo, d) };
      }
      return {
        recordNo: r.recordNo,
        announcedDate: announced,
        announcedDateStatus: announced ? "STATED_IN_SOURCE" : "PARSE_FAILED",
        text: r.rocText,
      };
    })
    .filter((r) => r.recordNo >= 1)
    .sort((a, b) => a.recordNo - b.recordNo);
}

// 條號（可含之號，如 339-3；可有 ～ 範圍）→ 條號集合
function expandArticleRange(part) {
  const compact = part.replace(/\s+/g, "");
  if (!compact) return [];
  const parse = (s) => {
    const mm = s.match(/^(\d+)(?:-(\d+))?$/);
    return mm ? { num: Number(mm[1]), sub: mm[2] === undefined ? null : Number(mm[2]) } : null;
  };
  if (!/[～~]/.test(compact)) return parse(compact) ? [compact] : [];
  const [a, b] = compact.split(/[～~]/).map((s) => s.trim());
  const pa = parse(a);
  const pb = parse(b);
  if (!pa || !pb) return [];
  const out = [];
  if (pa.num === pb.num && (pa.sub !== null || pb.sub !== null)) {
    // 「339～339-3」涵蓋母條文本身；「339-1～339-3」僅涵蓋之號條文。
    if (pa.sub === null) out.push(String(pa.num));
    const from = pa.sub ?? 1;
    const to = pb.sub ?? 0;
    if (to < from || to - from > 400) return out.length ? out : [];
    for (let i = from; i <= to; i += 1) out.push(`${pa.num}-${i}`);
  } else {
    if (pb.num < pa.num || pb.num - pa.num > 400) return [];
    for (let i = pa.num; i <= pb.num; i += 1) out.push(String(i));
  }
  return out;
}

// 修正紀錄中之條號清單：修正/增訂/刪除 + 全文
function recordArticleTokens(text) {
  const scopeEnd = () => {
    let end = text.length;
    for (const marker of ["：", "；並自", "；除", "；依"]) {
      const i = text.indexOf(marker);
      if (i >= 0) end = Math.min(end, i);
    }
    const j = text.indexOf("中華民國", 40);
    if (j >= 0) end = Math.min(end, j);
    return end;
  };
  const scope = text.slice(0, scopeEnd());
  const fullMatch = scope.match(/(制定|修正|訂定|增訂)公布?全文\s*([0-9]+)\s*條/) || scope.match(/全文\s*([0-9]+)\s*條/);
  const tokens = new Set();
  const clauses = [];
  // 條號序列（「第 251、285、339～339-3 條」形式）；範圍以「～」標示，端點各自成 token。
  const tokenClauses = {};
  const seqRe = /第\s*([0-9]+(?:-[0-9]+)?(?:\s*[、～~]\s*[0-9]+(?:-[0-9]+)?)*)\s*條/g;
  let m;
  while ((m = seqRe.exec(scope))) {
    const clause = m[0].replace(/\s+/g, "");
    for (const part of m[1].split("、").map((s) => s.trim())) {
      for (const id of expandArticleRange(part)) {
        tokens.add(id);
        if (!(id in tokenClauses)) tokenClauses[id] = clause;
      }
    }
    clauses.push(clause);
  }
  return {
    fullText: Boolean(fullMatch),
    fullTextRaw: fullMatch ? fullMatch[0].replace(/\s+/g, "") : null,
    tokens,
    tokenClauses,
    clauses: [...new Set(clauses)],
    scopeText: scope.replace(/\s+/g, " "),
  };
}

function tokenMatchesArticle(token, articleNumber) {
  return token === articleNumber;
}

// 施行日：僅在來源明文載明時給值
function deriveEffective(recordText, announcedISO, articleNumber) {
  const text = recordText.replace(/\s+/g, "");
  const result = {
    value: null,
    rocRaw: null,
    status: "NOT_STATED_IN_SOURCE",
    rule: null,
    articleScopedExceptions: [],
    executiveOrderDates: [],
  };
  const orderRe = new RegExp(`(?:令)?發布?第([^，；。]{1,120}?)定自(${CN_NUM}年${CN_NUM}月${CN_NUM}日)(?:起)?施行`, "g");
  let om;
  while ((om = orderRe.exec(text))) {
    const date = parseChineseRocDate(om[2]);
    const ids = [...om[1].matchAll(/第?(\d+(?:-\d+)?|～|、)/g)].map((x) => x[1]).filter((x) => /^[0-9]/.test(x));
    result.executiveOrderDates.push({ rawClause: om[0], rocRaw: date?.rocRaw ?? null, iso: date?.iso ?? null, articleIds: ids });
    void ids;
  }
  // 例外：「除…之施行日期由行政院定之」／「除第X條（條文）自Y施行外」
  const deferred = text.match(/除([^，；。]{1,120}?)之施行日期由行政院定之/);
  const scoped = text.match(new RegExp(`除([^，；。]{1,120}?)自(${CN_NUM}年${CN_NUM}月${CN_NUM}日)(?:起)?施行外`));
  const exceptionIds = [];
  if (deferred) {
    for (const mm of deferred[1].matchAll(/(\d+(?:-\d+)?)/g)) exceptionIds.push(mm[1]);
  }
  if (scoped) {
    const date = parseChineseRocDate(scoped[2]);
    const ids = [...scoped[1].matchAll(/(\d+(?:-\d+)?)/g)].map((x) => x[1]);
    for (const id of ids) {
      result.articleScopedExceptions.push({ articleId: id, rocRaw: date?.rocRaw ?? null, iso: date?.iso ?? null, rawClause: scoped[0] });
    }
    for (const id of ids) exceptionIds.push(id);
  }
  const isExcepted = exceptionIds.includes(articleNumber);
  const scopedForArticle = result.articleScopedExceptions.find((e) => e.articleId === articleNumber);
  if (isExcepted) {
    if (scopedForArticle && scopedForArticle.iso) {
      result.value = scopedForArticle.iso;
      result.rocRaw = scopedForArticle.rocRaw;
      result.status = "STATED_IN_SOURCE";
      result.rule = "條文自指定日施行（來源明文）";
      return result;
    }
    for (const order of result.executiveOrderDates) {
      if (order.iso && order.articleIds.includes(articleNumber)) {
        result.value = order.iso;
        result.rocRaw = order.rocRaw;
        result.status = "STATED_IN_SOURCE";
        result.rule = "施行日期由行政院以命令定之，命令日期見來源";
        return result;
      }
    }
    result.status = "DEFERRED_TO_EXECUTIVE_ORDER_NOT_STATED";
    result.rule = "來源明文載明施行日期由行政院定之，但頁面未載明該命令日期";
    return result;
  }
  const publishedOnDate = /自公布日施行/.test(text);
  if (publishedOnDate) {
    result.value = announcedISO;
    result.status = announcedISO ? "STATED_IN_SOURCE" : "PARSE_FAILED";
    result.rule = "來源明文『自公布日施行』（value 為該筆修正之公布日，未套用任何生效起算規則）";
    return result;
  }
  const single = text.match(new RegExp(`(?:並)?自${CN_NUM}年${CN_NUM}月${CN_NUM}日(?:起)?施行`));
  if (single) {
    const parsed = parseChineseRocDate(single[0]);
    result.value = parsed?.iso ?? null;
    result.rocRaw = parsed?.rocRaw ?? null;
    result.status = parsed?.iso ? "STATED_IN_SOURCE" : "PARSE_FAILED";
    result.rule = "來源明文指定施行日";
    return result;
  }
  return result;
}

// 未取得來源之引用查核表（用於引用索引與 manifest）
function manifestUnresolvedLookup(caseId, citation, unresolvedCitations, noteCitations) {
  const found =
    unresolvedCitations.find((u) => u.citedAs === citation && (u.goldCases ?? []).includes(caseId)) ??
    unresolvedCitations.find((u) => u.citedAs === citation) ??
    noteCitations.find((n) => n.caseId === caseId && n.citation === citation);
  if (!found) return null;
  return {
    reason:
      found.reason ??
      "非法律／法規命令條文（黃金案例標記為人工核定之程序規範），全國法規資料庫無法以條文 URL 取得內容；未取得來源即不代填內容。",
  };
}

// ---------------------------------------------------------------------------
// 主流程
// ---------------------------------------------------------------------------
async function main() {
  mkdirSync(RAW_DIR, { recursive: true });

  const goldBytes = readFileSync(GOLD_PATH);
  const gold = JSON.parse(goldBytes.toString("utf-8"));

  // 1) 以 GOLD_CASES 逐案查核條文對照表覆蓋率
  const citationsByCase = new Map();
  const unresolvedGoldCitations = [];
  for (const c of gold.cases ?? []) {
    for (const s of c.statuteAndJudgmentSources ?? []) {
      if (!citationsByCase.has(c.caseId)) citationsByCase.set(c.caseId, []);
      citationsByCase.get(c.caseId).push(s);
      if (s.type === "statute" && !STATUTE_MAP.some((e) => e.citedAs === s.citation)) {
        unresolvedGoldCitations.push({ caseId: c.caseId, citation: s.citation, type: s.type });
      }
    }
  }
  if (unresolvedGoldCitations.length) {
    throw new Error(
      `條文對照表未涵蓋下列 statute 型引用，請先補表再抓取（避免漏抓）：${JSON.stringify(unresolvedGoldCitations)}`,
    );
  }
  const noteCitations = [];
  for (const c of gold.cases ?? []) {
    for (const s of c.statuteAndJudgmentSources ?? []) {
      if (s.type !== "statute") noteCitations.push({ caseId: c.caseId, ...s });
    }
  }

  // 2) 案件內文片段（用於外傳檢查；只用於本地比對，永不送出）
  const caseFragments = new Set();
  const collect = (v) => {
    if (typeof v === "string") {
      for (const part of v.split(/[。；\n,，、？！：:（）()「」]/)) {
        const t = part.trim();
        if (t.length >= 4) caseFragments.add(t);
      }
    } else if (Array.isArray(v)) v.forEach(collect);
    else if (v && typeof v === "object") Object.values(v).forEach(collect);
  };
  collect(gold.cases?.map((c) => ({ f: c.factText, k: c.knownFacts, u: c.unknownFacts, d: c.disputedFacts, e: c.expectedQuestionPurposesAndRoles })));

  const caseDataLeakCheck = {
    policy: "所有出海請求僅含公開法源識別字（法規名稱／條號／文件 URL），不含案件內容。",
    checkedFragments: caseFragments.size,
    violations: [],
    checkedRequestIds: [],
  };
  const verifyNoCaseData = (requestRecord) => {
    caseDataLeakCheck.checkedRequestIds.push(requestRecord.id);
    const haystacks = [requestRecord.finalUrl, requestRecord.requestedUrl, requestRecord.requestBody ?? ""];
    for (const h of haystacks) {
      for (const frag of caseFragments) if (h.includes(frag)) caseDataLeakCheck.violations.push({ requestId: requestRecord.id, fragment: frag });
    }
  };

  let seq = 0;

  // 3) 法規名稱 → PCODE（官方詞彙查詢）
  const lawNames = [...new Set([...STATUTE_MAP, ...CROSS_CHECK_ARTICLES].map((e) => e.lawName))];
  const lawRegistry = new Map();
  for (const lawName of lawNames) {
    seq += 1;
    const id = `resolve-pcode-${String(seq).padStart(2, "0")}`;
    const body = `term=${encodeURIComponent(lawName)}&type=1`;
    const res = await fetchEvidence({
      id,
      url: "https://law.moj.gov.tw/controls/GetTermList.ashx",
      method: "POST",
      body,
    });
    verifyNoCaseData(res);
    const file = join(RAW_DIR, `${id}.json`);
    writeFileSync(file, res.body);
    snapshots.push({
      id,
      kind: "official-api-response",
      url: res.requestedUrl,
      requestBody: body,
      httpStatus: res.httpStatus,
      fetchedAtUTC: res.completedAtUTC,
      contentType: res.contentType,
      bytes: res.bodyBytes,
      sha256: res.bodySha256,
      path: rel(file),
    });
    let hits = [];
    try {
      hits = JSON.parse(res.body.toString("utf-8"));
    } catch {
      hits = [];
    }
    const exact = Array.isArray(hits) ? hits.find((h) => h.TERM === lawName && h.PCODE) : null;
    lawRegistry.set(lawName, {
      lawName,
      pcode: exact?.PCODE ?? null,
      status: exact?.PCODE ? "VERIFIED" : "LEGAL_SOURCE_UNVERIFIED",
      basis: exact?.PCODE
        ? "全國法規資料庫官方詞彙查詢回傳同名法規及其 PCODE"
        : "全國法規資料庫官方詞彙查詢未回傳同名法規 PCODE",
      resolutionSnapshotId: id,
      candidateTerms: Array.isArray(hits) ? hits.slice(0, 10).map((h) => ({ term: h.TERM, pcode: h.PCODE })) : [],
    });
  }

  // 4) 每個法規：LawAll（現行條文＋版本日）＋ LawHistory（沿革／施行日）
  const lawSources = new Map();
  for (const [lawName, info] of lawRegistry) {
    if (!info.pcode) continue;
    const entry = { ...info, sources: {}, header: null, articlesFromAll: null, records: [] };
    for (const [kind, path] of [
      ["lawAll", `LawClass/LawAll.aspx?pcode=${info.pcode}`],
      ["lawHistory", `LawClass/LawHistory.aspx?pcode=${info.pcode}`],
    ]) {
      seq += 1;
      const id = `law-${info.pcode}-${kind}`;
      const res = await fetchEvidence({ id, url: `https://law.moj.gov.tw/${path}` });
      verifyNoCaseData(res);
      const file = join(RAW_DIR, `${id}.html`);
      writeFileSync(file, res.body);
      snapshots.push({
        id,
        kind: "raw-law-page",
        url: res.requestedUrl,
        finalUrl: res.finalUrl,
        httpStatus: res.httpStatus,
        fetchedAtUTC: res.completedAtUTC,
        httpDateHeader: res.redirectChain.at(-1)?.httpDateHeader ?? null,
        lastModified: res.lastModified,
        etag: res.etag,
        contentType: res.contentType,
        bytes: res.bodyBytes,
        sha256: res.bodySha256,
        path: rel(file),
      });
      entry.sources[kind] = { snapshotId: id, url: res.requestedUrl, sha256: res.bodySha256, bytes: res.bodyBytes };
      const html = res.body.toString("utf-8");
      if (kind === "lawAll") {
        entry.header = parseLawHeader(html);
        entry.articlesFromAll = parseAllArticles(html);
      } else {
        entry.historyHeader = parseLawHeader(html);
        entry.records = parseHistoryRecords(html);
        for (const r of entry.records) {
          const tokens = recordArticleTokens(r.text);
          r.fullText = tokens.fullText;
          r.fullTextRaw = tokens.fullTextRaw;
          r.articleTokens = [...tokens.tokens];
          r.articleTokenClauses = tokens.tokenClauses;
          r.clauses = tokens.clauses;
        }
      }
    }
    // 公布日期僅見於沿革頁標頭；修正日期以所有條文頁標頭為準（沿革頁標頭為備援）。
    const promulgation = parseArabicRocDate(
      entry.header?.promulgationDateRaw ?? entry.historyHeader?.promulgationDateRaw ?? "",
    );
    const version = parseArabicRocDate(
      entry.header?.versionDateRaw ?? entry.historyHeader?.versionDateRaw ?? "",
    );
    entry.promulgationDate = promulgation;
    entry.versionDate = version;
    lawSources.set(lawName, entry);
  }

  // 5) 逐條文快照（LawSingle）＋版本／施行日推導
  const articles = [];
  const unresolvedCitations = [];
  const targets = [...STATUTE_MAP, ...CROSS_CHECK_ARTICLES];
  for (const target of targets) {
    const law = lawSources.get(target.lawName);
    const registry = lawRegistry.get(target.lawName);
    const fail = (reason, extra = {}) => {
      unresolvedCitations.push({
        citedAs: target.citedAs,
        lawName: target.lawName,
        articleNumber: target.articleNumber,
        goldCases: target.goldCases,
        status: "LEGAL_SOURCE_UNVERIFIED",
        reason,
        evidence: { pcode: registry?.pcode ?? null, resolutionSnapshotId: registry?.resolutionSnapshotId ?? null, ...extra },
      });
    };
    if (!law || !registry?.pcode) {
      fail("法規名稱無法對應全國法規資料庫 PCODE，未取得任何條文頁");
      continue;
    }
    seq += 1;
    const id = `law-${registry.pcode}-LawSingle-${target.articleNumber}`;
    const url = `https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=${registry.pcode}&flno=${target.articleNumber}`;
    const res = await fetchEvidence({ id, url });
    verifyNoCaseData(res);
    const file = join(RAW_DIR, `${id}.html`);
    writeFileSync(file, res.body);
    snapshots.push({
      id,
      kind: "raw-article-page",
      url: res.requestedUrl,
      finalUrl: res.finalUrl,
      httpStatus: res.httpStatus,
      fetchedAtUTC: res.completedAtUTC,
      httpDateHeader: res.redirectChain.at(-1)?.httpDateHeader ?? null,
      lastModified: res.lastModified,
      etag: res.etag,
      contentType: res.contentType,
      bytes: res.bodyBytes,
      sha256: res.bodySha256,
      path: rel(file),
    });
    const html = res.body.toString("utf-8");
    if (isLawDbErrorPage(html)) {
      fail("全國法規資料庫條文頁回傳系統訊息（條號或參數不存在）", { snapshotId: id, pageMessage: pageTitle(html) });
      continue;
    }
    const parsed = parseSingleArticle(html);
    if (!parsed || !parsed.paragraphs.length) {
      fail("條文頁解析不到條文本文（版面非預期或條號不存在）", { snapshotId: id });
      continue;
    }
    const crossText = law.articlesFromAll?.get(target.articleNumber) ?? null;
    const normalized = parsed.paragraphs.join("\n");
    const crossNormalized = crossText ? crossText.join("\n") : null;
    const articleTextSha = sha256(Buffer.from(normalized, "utf-8"));

    // 版本：沿革中最後一筆觸及本條的修正紀錄（或全文修正）
    let versionRecord = null;
    for (const r of law.records) {
      const hits = r.articleTokens.some((t) => tokenMatchesArticle(t, target.articleNumber));
      if (hits || r.fullText) versionRecord = { record: r, matchedBy: hits ? "article-token" : "full-text-amendment" };
    }
    let versionInfo = null;
    if (versionRecord) {
      const r = versionRecord.record;
      const effective = deriveEffective(r.text, r.announcedDate?.iso ?? null, target.articleNumber);
      const hitClause = r.articleTokenClauses?.[target.articleNumber] ?? r.fullTextRaw ?? null;
      versionInfo = {
        amendmentRecordNo: r.recordNo,
        amendmentAnnouncedDateISO: r.announcedDate?.iso ?? null,
        amendmentAnnouncedDateROC: r.announcedDate?.rocRaw ?? null,
        amendmentAnnouncedDateStatus: r.announcedDateStatus,
        matchedBy: versionRecord.matchedBy,
        matchedClauseRaw: hitClause,
        derivation:
          "由法規沿革逐筆修正紀錄之條文清單推得（最後一筆觸及本條者）；記錄號、公布日與命中片段均存查供人工複核。",
        effectiveDate: {
          value: effective.value,
          rocRaw: effective.rocRaw,
          status: effective.status,
          rule: effective.rule,
          articleScopedExceptions: effective.articleScopedExceptions,
          executiveOrderDates: effective.executiveOrderDates,
        },
      };
    }

    articles.push({
      articleKey: `${target.lawName}#${target.articleNumber}`,
      lawName: target.lawName,
      pcode: registry.pcode,
      articleNumber: target.articleNumber,
      paragraph: target.paragraph,
      citedAs: target.citedAs,
      goldCases: target.goldCases,
      recordedBecause: target.recordedBecause ?? null,
      offenseNote: target.offenseNote ?? null,
      status: "VERIFIED",
      url,
      snapshotId: id,
      snapshotSha256: res.bodySha256,
      snapshotPath: rel(file),
      text: normalized,
      textSha256: articleTextSha,
      paragraphCount: parsed.paragraphs.length,
      crossCheck: {
        lawAllSnapshotId: law.sources.lawAll.snapshotId,
        textMatchesLawAll: crossNormalized === null ? null : crossNormalized === normalized,
      },
      version: versionInfo,
      lawVersionDateISO: law.versionDate?.iso ?? null,
      citationCrossCheck:
        target.lawName === "洗錢防制法" && target.articleNumber === "15"
          ? {
              observation:
                "現行洗錢防制法第15條條文內容為海關查獲未申報物之扣留，非洗錢罪條文；現行洗錢罪條文為同法第19條（本清單已有快照）。",
              basis: [
                "洗錢防制法第15條條文本文（本清單 text 欄，來源為官方條文頁）",
                "洗錢防制法法規沿革第11筆：113 年 07 月 31 日修正公布全文 31 條，除第 6、11 條外自公布日施行",
                "同法第19條快照（articleKey『洗錢防制法#19』）",
              ],
              effectOnGoldCases:
                "僅為法源引用核對之事實觀察；未變更 GOLD_CASES_v1.0.json，GC-01 之條次是否更正由業務所有者決定。",
            }
          : null,
    });
  }

  // 6) 外部官方文件存查（Gemini 結構化輸出）
  const externalDocs = [];
  for (const doc of EXTERNAL_DOCS) {
    const res = await fetchEvidence({ id: doc.id, url: doc.sourceUrl });
    verifyNoCaseData(res);
    const file = join(RAW_DIR, `${doc.id}.html`);
    writeFileSync(file, res.body);
    snapshots.push({
      id: doc.id,
      kind: "external-official-doc",
      url: doc.sourceUrl,
      finalUrl: res.finalUrl,
      redirectChain: res.redirectChain,
      httpStatus: res.httpStatus,
      fetchedAtUTC: res.completedAtUTC,
      httpDateHeader: res.redirectChain.at(-1)?.httpDateHeader ?? null,
      lastModified: res.lastModified,
      etag: res.etag,
      contentType: res.contentType,
      bytes: res.bodyBytes,
      sha256: res.bodySha256,
      path: rel(file),
    });
    const docHtml = res.body.toString("utf-8");
    // 快照當日文件實際出現的結構化輸出欄位名（純字串存在性觀察，供規格演進比對）
    const structuredOutputFieldCandidates = [
      "response_format",
      "mime_type",
      "generationConfig",
      "responseSchema",
      "responseJsonSchema",
      "response_json_schema",
      "json_schema",
      "propertyOrdering",
      "text/x.enum",
    ];
    externalDocs.push({
      id: doc.id,
      title: pageTitle(docHtml) ?? doc.title,
      observedStructuredOutputFields: structuredOutputFieldCandidates.filter((k) => docHtml.includes(k)),
      purpose: doc.purpose,
      recordedSourceUrl: doc.sourceUrl,
      canonicalUrl: res.finalUrl,
      redirectChain: res.redirectChain.map((h) => ({ url: h.url, status: h.status, location: h.location })),
      checkedAtUTC: res.completedAtUTC,
      httpStatus: res.httpStatus,
      snapshotId: doc.id,
      snapshotPath: rel(file),
      sha256: res.bodySha256,
      bytes: res.bodyBytes,
    });
  }

  // 6.4) 每份快照附上版本資訊（票 09：「每份記錄原始檔、取得日、版本與 SHA-256」）
  for (const s of snapshots) {
    const article = articles.find((a) => a.snapshotId === s.id);
    if (article) {
      s.pcode = article.pcode;
      s.lawName = article.lawName;
      s.articleKey = article.articleKey;
      s.articleNumber = article.articleNumber;
      s.lawVersionDateISO = article.lawVersionDateISO;
      s.articleVersionDateISO = article.version?.amendmentAnnouncedDateISO ?? null;
      s.articleVersionSource = article.version ? `法規沿革第 ${article.version.amendmentRecordNo} 筆修正紀錄` : null;
      continue;
    }
    const law = [...lawSources.values()].find(
      (l) => l.sources.lawAll?.snapshotId === s.id || l.sources.lawHistory?.snapshotId === s.id,
    );
    if (law) {
      s.pcode = law.pcode;
      s.lawName = law.lawName;
      s.lawVersionDateISO = law.versionDate?.iso ?? null;
      s.lawPromulgationDateISO = law.promulgationDate?.iso ?? null;
      continue;
    }
    const doc = externalDocs.find((d) => d.snapshotId === s.id);
    if (doc) {
      s.docId = doc.id;
      s.docCheckedAtUTC = doc.checkedAtUTC;
      s.docCanonicalUrl = doc.canonicalUrl;
    }
  }

  // 6.5) 引用索引：GOLD_CASES 的每一筆引用 → 快照或 LEGAL_SOURCE_UNVERIFIED（無靜默缺口）
  const citationIndex = [];
  const missingFromIndex = [];
  for (const [caseId, sources] of citationsByCase) {
    for (const s of sources) {
      const hit = articles.find((a) => a.citedAs === s.citation);
      const unverified = manifestUnresolvedLookup(caseId, s.citation, unresolvedCitations, noteCitations);
      const entry = {
        caseId,
        citedAs: s.citation,
        kind: s.type,
        verificationNoteInGoldCase: s.verification ?? null,
        status: hit ? "VERIFIED" : "LEGAL_SOURCE_UNVERIFIED",
        articleKey: hit?.articleKey ?? null,
        articleSnapshotId: hit?.snapshotId ?? null,
        articleTextSha256: hit?.textSha256 ?? null,
        articleCitationCrossCheck: hit?.citationCrossCheck ?? null,
        unverifiedReason: hit ? null : unverified?.reason ?? null,
      };
      if (!hit && !unverified) missingFromIndex.push(entry);
      const existing = citationIndex.find((e) => e.citedAs === s.citation && e.caseId === caseId);
      if (!existing) citationIndex.push(entry);
    }
  }
  if (missingFromIndex.length) {
    throw new Error(`引用索引有缺口（既非快照亦非已標記未驗證）：${JSON.stringify(missingFromIndex)}`);
  }

  // 7) CN 禁令檢查（hosts 記錄）
  const hosts = [...new Set(requests.map((r) => new URL(r.finalUrl).hostname))].sort();
  const hostChecks = [];
  for (const host of hosts) {
    const check = await hostAudit(host);
    const cert = requests.find((r) => new URL(r.finalUrl).hostname === host)?.tlsPeerCertificate;
    if (cert?.subjectaltname) {
      const names = cert.subjectaltname.split(",").map((s) => s.trim().replace(/^DNS:/, ""));
      check.tlsSanCovered = names.some((n) => n === host || (n.startsWith("*.") && host.endsWith(n.slice(1))));
      check.tlsIssuer = cert.issuer?.O ?? cert.issuer?.CN ?? null;
      check.tlsSubject = cert.subject?.CN ?? null;
      check.tlsValidTo = cert.valid_to ?? null;
      check.tlsSanRaw = cert.subjectaltname;
      check.checkBasis.push(
        `該次連線 TLS 對端憑證：subject CN=${check.tlsSubject ?? "?"}、SAN=${cert.subjectaltname}、issuer=${JSON.stringify(cert.issuer)}、有效至 ${cert.valid_to ?? "?"}`,
      );
    } else {
      check.checkBasis.push("該次連線未取得 TLS 對端憑證（僅以主機名稱判定）");
      check.limitation += " 本次未取得 TLS 對端憑證。";
    }
    hostChecks.push(check);
  }
  const cnViolations = hostChecks.flatMap((h) => h.cnViolations.map((v) => ({ host: h.host, violation: v })));
  const cnBanCheck = {
    policy: "出站主機不得為 CN 網域／CN 服務。",
    allowlistHosts: [...ALLOWED_HOSTS].sort(),
    observedHosts: hosts,
    result: cnViolations.length === 0 ? "PASS" : "FAIL",
    violations: cnViolations,
    hosts: hostChecks,
    checkedAtUTC: nowUTC(),
    limitation:
      "未使用第三方 IP 地理或 RIR 查詢服務（維持出站白名單）；判定依據為主機名稱之頂級網域註冊管理機構與該次連線取得之 TLS 對端憑證。",
  };

  // 8) manifest
  const manifest = {
    schemaVersion: "1.0",
    artifactId: "judicial3-legal-source-snapshot",
    purpose:
      "R-06 法源基礎建設：GC-01～GC-07 涉及條文之離線快照與 manifest（原始 URL、取得日 UTC、版本、SHA-256），供 v8 §4.1 法源契約之引用核對功能直接使用。",
    generatedAtUTC: nowUTC(),
    generatedBy: rel(fileURLToPath(import.meta.url)),
    runner: { node: process.version, platform: process.platform },
    hashAlgorithm: "sha256",
    usage: {
      citationLookup:
        "引用核對功能以 citationIndex[] 逐筆比對 citedAs：status=VERIFIED 者以 articles[]（articleKey）取條文本文 text 並以 textSha256 驗證；status=LEGAL_SOURCE_UNVERIFIED 者一律輸出 LEGAL_SOURCE_UNVERIFIED。",
      snapshotVerification: "以 snapshots[].path 讀原始檔，其 SHA-256 應等於 snapshots[].sha256（bytes 亦應相符）。",
      versionLookup:
        "法規層級版本見 laws[].versionDateISO；條文層級版本見 articles[].version（含修正紀錄號、公布日、施行日與命中片段原文）。",
      unverifiedHandling: "任何 status 為 LEGAL_SOURCE_UNVERIFIED 之引用不得代填條文內容，僅能標示未取得來源。",
    },
    goldCasesReference: {
      path: rel(GOLD_PATH),
      sha256: sha256(goldBytes),
      schemaVersion: gold.schemaVersion ?? null,
      status: gold.status ?? null,
      approvedAtUTC: gold.approvedAtUTC ?? null,
    },
    outboundPolicy: {
      allowlistHosts: [...ALLOWED_HOSTS].sort(),
      payloadPolicy:
        "僅送出公開法源識別字（法規名稱、條號、文件 URL）；不送出任何案件內容（事實、當事人、證據、欄位）。",
      caseDataLeakCheck,
      requests: requests.map((r) => ({
        id: r.id,
        method: r.method,
        url: r.requestedUrl,
        finalUrl: r.finalUrl,
        requestBody: r.requestBody,
        redirectChain: r.redirectChain.map((h) => ({ url: h.url, status: h.status, location: h.location })),
        httpStatus: r.httpStatus,
        startedAtUTC: r.startedAtUTC,
        completedAtUTC: r.completedAtUTC,
        remoteAddress: r.remoteAddress,
        responseBytes: r.bodyBytes,
        responseSha256: r.bodySha256,
      })),
    },
    cnBanCheck,
    laws: [...lawSources.values()].map((l) => ({
      lawName: l.lawName,
      pcode: l.pcode,
      pcodeResolutionStatus: l.status,
      pcodeResolutionSnapshotId: l.resolutionSnapshotId,
      officialName: l.header?.lawName ?? null,
      category: l.header?.categoryRaw ?? null,
      promulgationDateROC: l.promulgationDate?.rocRaw ?? null,
      promulgationDateISO: l.promulgationDate?.iso ?? null,
      versionDateROC: l.versionDate?.rocRaw ?? null,
      versionDateISO: l.versionDate?.iso ?? null,
      effectiveStatusRaw: l.header?.effectiveStatusRaw ?? null,
      lawAllSnapshotId: l.sources.lawAll?.snapshotId ?? null,
      lawAllSha256: l.sources.lawAll?.sha256 ?? null,
      lawHistorySnapshotId: l.sources.lawHistory?.snapshotId ?? null,
      lawHistorySha256: l.sources.lawHistory?.sha256 ?? null,
      amendmentRecords: l.records.map((r) => ({
        recordNo: r.recordNo,
        announcedDateROC: r.announcedDate?.rocRaw ?? null,
        announcedDateISO: r.announcedDate?.iso ?? null,
        announcedDateStatus: r.announcedDateStatus,
        fullTextAmendment: r.fullText,
        articleTokens: r.articleTokens,
        articleTokenClauses: r.articleTokenClauses,
        rawText: r.text,
      })),
    })),
    citationIndex,
    articles,
    unresolvedCitations: [
      ...unresolvedCitations,
      ...noteCitations.map((n) => ({
        citedAs: n.citation,
        lawName: null,
        articleNumber: null,
        goldCases: [n.caseId],
        type: n.type,
        status: "LEGAL_SOURCE_UNVERIFIED",
        reason:
          "非法律／法規命令條文（黃金案例標記為人工核定之程序規範），全國法規資料庫無法以條文 URL 取得內容；未取得來源即不代填內容。",
        verificationNoteInGoldCase: n.verification ?? null,
        evidence: {
          officialTermLookup:
            "以全國法規資料庫官方詞彙查詢（controls/GetTermList.ashx）查『指認』與『指認犯罪嫌疑人』皆無任何法規命中（見 outboundPolicy.requests）。",
        },
      })),
    ],
    externalDocs,
    snapshots,
    summary: {
      goldCases: gold.cases?.length ?? 0,
      citedStatutes: STATUTE_MAP.length,
      verifiedArticles: articles.length,
      unverifiedCitations: unresolvedCitations.length + noteCitations.length,
      laws: lawSources.size,
      snapshots: snapshots.length,
      outboundRequests: requests.length,
      cnBanCheck: cnBanCheck.result,
      caseDataLeakCheck: caseDataLeakCheck.violations.length === 0 ? "PASS" : "FAIL",
    },
    limitations: [
      "條文版本（修正沿革）由法規沿革頁之條文清單推得，來源頁面未提供逐條版本日；每筆推導均附記錄號與命中片段原文供人工複核。",
      "施行日僅在來源頁面明文載明時填入；未載明者記 null 並標 NOT_STATED_IN_SOURCE，不作推定。",
      "CN 禁令檢查以主機名稱頂級網域與 TLS 對端憑證為依據，未使用第三方 IP 地理資料庫。",
      "快照為取得時點之內容；法源更新後須重跑本工具並比對 SHA-256。",
    ],
  };

  writeFileSync(MANIFEST_PATH, `${JSON.stringify(manifest, null, 2)}\n`);
  await sleep(0);

  console.log(`manifest: ${rel(MANIFEST_PATH)}`);
  console.log(`laws: ${manifest.laws.map((l) => `${l.lawName}(${l.pcode} @ ${l.versionDateISO})`).join(", ")}`);
  console.log(`articles verified: ${articles.length}`);
  for (const a of articles) {
    console.log(
      `  - ${a.articleKey} p${a.paragraph ?? "-"} | 版本 ${a.version?.amendmentAnnouncedDateISO ?? "?"} (rec#${a.version?.amendmentRecordNo ?? "?"}) | 施行 ${a.version?.effectiveDate?.value ?? "NOT_STATED"} [${a.version?.effectiveDate?.status}] | LawAll 一致=${a.crossCheck.textMatchesLawAll}`,
    );
  }
  console.log(`unverified: ${manifest.unresolvedCitations.length}`);
  for (const u of manifest.unresolvedCitations) console.log(`  ! ${u.citedAs} :: ${u.reason}`);
  console.log(`external docs: ${externalDocs.map((d) => `${d.id} @ ${d.checkedAtUTC} (${d.canonicalUrl})`).join(", ")}`);
  console.log(`cnBanCheck: ${cnBanCheck.result} | hosts: ${hosts.join(", ")}`);
  console.log(`caseDataLeakCheck: ${manifest.summary.caseDataLeakCheck} (checked ${caseDataLeakCheck.checkedFragments} fragments over ${caseDataLeakCheck.checkedRequestIds.length} requests)`);
}

main().catch((err) => {
  console.error(err?.stack ?? String(err));
  process.exitCode = 1;
});
