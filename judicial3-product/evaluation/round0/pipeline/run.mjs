#!/usr/bin/env bun
// judicial3 Round 0/2 evaluation pipeline — 多取樣版（multi-sample）。
//
// 結構性阻擋（STABILITY_AGNES_5x5.md 教訓；PLAN v8.1 §2「單次抽樣不得作為鎖版或 A/B 決策證據」、§7）：
//   * 每案至少 MIN_REPEATS(=3) 次獨立取樣（次數可用 --repeats 設定，僅能上調有效）；
//   * 報告聚合「多數決命中（majority decision hit）」與「跨 run 候選罪名集合一致性」；
//   * 任何取樣 <3 次的結果一律標 SINGLE_SAMPLE，並由 pipeline/lock-check.mjs 拒收；
//   * 失敗型態分類保留：契約損壞（JSON/結構）與內容錯誤分開統計，另計 API/傳輸失敗。
//
// Usage:
//   AGNES_API_KEY=... AGNES_BASE_URL=... bun run.mjs --provider agnes --task analysis [--repeats 3] [--cases GC-01,GC-03]
//   GEMINI_API_KEY=... bun run.mjs --provider gemini --task analysis|questions|stability
//   NVAPI_KEY=...      bun run.mjs --provider nvidia --task analysis|questions|stability
//   bun run.mjs --provider agnes --task analysis --repeats 1 --cases GC-01   # 產生 SINGLE_SAMPLE 證據（示範拒收用）
//   bun run.mjs --provider agnes --task analysis --rules baseline            # 規則臂：product（預設）｜baseline（凍結歷史 prompt）
//   bun run.mjs --task analysis --reanalyze runs/<run 目錄> [--primary] [--provider-label X --model-label Y]
//                                                                            # 離線重算既有 raw（零 API；改比對規則後重算用）
//
// 舊版單次抽樣的 runs/ 紀錄不被本腳本讀寫；新 run 一律寫入新的 runs/<task>-<tag>-<ts>/ 目錄。
import { readFileSync, writeFileSync, mkdirSync, readdirSync, existsSync } from "node:fs";
import { createHash } from "node:crypto";
import { fileURLToPath } from "node:url";
import { dirname, join } from "node:path";
// 分析 prompt 的單一事實來源（票 02）：與產品端 Judicial3.Ai 共用 src/Judicial3.Ai/Rules/analysis-prompt.txt。
// --rules <arm> 選擇規則臂：product（預設＝產品正式規則）｜baseline（凍結歷史基礎 prompt，供 A/B 對照）。
import { armPrompt, resolveArm, DEFAULT_ARM } from "./analysis-ruleset.mjs";
import { checkElementAnalysis } from "./analysis-contract.mjs";

const round0 = join(dirname(fileURLToPath(import.meta.url)), "..");

// 每案最少取樣次數：低於此值即 SINGLE_SAMPLE（鎖版檢查拒收）。不得下調。
const MIN_REPEATS = 3;
const TEMPERATURE = 0.2;

const args = process.argv.slice(2);
function arg(name, def = null) {
  const i = args.indexOf(name);
  return i >= 0 && args[i + 1] ? args[i + 1] : def;
}
const provider = arg("--provider", "gemini");
const task = arg("--task", "analysis");
const repeats = Number(arg("--repeats", task === "stability" ? "5" : String(MIN_REPEATS)));
const caseFilter = arg("--cases", null) ? new Set(arg("--cases").split(",").map(s => s.trim()).filter(Boolean)) : null;
// --reanalyze <run 目錄>：離線重算既有 raw 輸出（不呼叫 provider、不寫新 run 目錄），
// 供尺規／比對規則修訂（票 03）後以零 API 成本重算同一批證據。
const reanalyzeTarget = arg("--reanalyze", null);
// 離線重算先讀既有 summary：供臂／provider 溯源沿用（見 promptSource.armSource）。
const priorSummary = reanalyzeTarget && existsSync(`${reanalyzeTarget}/summary.json`)
  ? (() => { try { return JSON.parse(readFileSync(`${reanalyzeTarget}/summary.json`, "utf-8")); } catch { return null; } })()
  : null;
const providerLabel = arg("--provider-label", null);
const modelLabel = arg("--model-label", null);
// --rules <arm>：要評的規則臂（預設 product＝產品正式規則）；不影響聚合、鎖版閘門與 --reanalyze。
// 臂歸屬優先序：明示 --rules ＞ 既有 summary 記錄的臂 ＞ DEFAULT_ARM；來源記入 promptSource.armSource，
// 避免離線重算時把舊 raw 靜默錯標成另一臂。
const rulesFlag = arg("--rules", null);
const recordedArm = priorSummary?.promptSource?.arm ?? null;
const recordedPromptSha = typeof priorSummary?.promptSource?.sha256 === "string" && /^[a-f0-9]{64}$/i.test(priorSummary.promptSource.sha256)
  ? priorSummary.promptSource.sha256 : null;
const recordedRenderedSha = typeof priorSummary?.promptSource?.renderedSha256 === "string" && /^[a-f0-9]{64}$/i.test(priorSummary.promptSource.renderedSha256)
  ? priorSummary.promptSource.renderedSha256 : null;
const analysisArm = resolveArm(rulesFlag ?? recordedArm ?? DEFAULT_ARM);
const armSource = rulesFlag ? "flag" : recordedArm ? "recorded-summary" : "default";
const armUnverified = task === "questions" || Boolean(reanalyzeTarget && (!recordedArm || !recordedPromptSha || !recordedRenderedSha || priorSummary?.promptSource?.armUnverified === true || (rulesFlag && rulesFlag !== recordedArm)));
if (armUnverified) {
  console.error("注意：原始 prompt 無法由目前紀錄核實（promptSource.armUnverified=true）。");
}
// An explicit reanalysis contract selects a validator; it does not prove the original run's contract.
const contractFlag = arg("--analysis-contract", null);
const recordedContract = priorSummary?.reanalysis ? (priorSummary.reanalysis.recordedContract ?? null) : (priorSummary?.analysisContract ?? null);
const priorEvaluator = priorSummary?.analysisContract ?? null;
const analysisContract = contractFlag ?? priorEvaluator
  ?? (reanalyzeTarget || analysisArm.name !== "product" ? "candidate-v1" : "element-v2");
const contractSource = contractFlag ? "flag" : priorEvaluator ? "recorded-summary" : reanalyzeTarget ? "legacy-inferred" : "default";
const contractUnverified = Boolean(reanalyzeTarget && (!recordedContract || priorSummary?.contractUnverified === true ||
  (priorSummary?.reanalysis && priorSummary.contractUnverified !== false)));
if (contractUnverified) {
  console.error(`注意：原始契約版本未經核實；重算採 ${analysisContract}（${contractSource}），不證明原始生成契約。`);
}
if (!["candidate-v1", "element-v2"].includes(analysisContract))
  throw new Error(`unknown analysis contract: ${analysisContract}`);


if (!Number.isInteger(repeats) || repeats < 1) throw new Error(`--repeats must be a positive integer, got ${arg("--repeats")}`);

const goldFile = arg("--gold", "GOLD_CASES_v0.2.json");
const gold = JSON.parse(readFileSync(`${round0}/${goldFile}`, "utf-8"));

// ---- provider config（只允許 Gemini 與 NVIDIA；host 白名單同 C# client）----
function providerConfig() {
  if (provider === "gemini") {
    const key = process.env.GEMINI_API_KEY;
    if (!key) throw new Error("GEMINI_API_KEY not set");
    const model = arg("--model", "gemini-2.5-flash");
    return { key, model, kind: "gemini" };
  }
  if (provider === "nvidia") {
    const key = process.env.NVAPI_KEY ?? process.env.J3_API_KEY;
    if (!key) throw new Error("NVAPI_KEY not set");
    const model = arg("--model", "stepfun-ai/step-5-preview");
    return { key, model, kind: "nvidia" };
  }
  if (provider === "agnes") {
    // 備援 provider：Gemini 免費層日配額耗盡時的評測管道（見 ROUND_2_DELIVERY §6.2）
    const key = process.env.AGNES_API_KEY;
    if (!key) throw new Error("AGNES_API_KEY not set");
    const base = process.env.AGNES_BASE_URL ?? "https://apihub.agnes-ai.com/v1";
    const model = arg("--model", process.env.AGNES_MODEL ?? "agnes-2.5-flash");
    return { key, model, kind: "agnes", base };
  }
  throw new Error(`Unsupported provider: ${provider} (only gemini|nvidia|agnes)`);
}
const cfg = reanalyzeTarget ? null : providerConfig();

async function callGemini(systemPrompt, text, attempt = 0) {
  const url = `https://generativelanguage.googleapis.com/v1beta/models/${encodeURIComponent(cfg.model)}:generateContent`;
  const body = JSON.stringify({
    systemInstruction: { parts: [{ text: systemPrompt }] },
    contents: [{ parts: [{ text }] }],
    generationConfig: { responseMimeType: "application/json", temperature: TEMPERATURE, maxOutputTokens: 8192 },
  });
  const res = await fetch(url, { method: "POST", headers: { "x-goog-api-key": cfg.key, "Content-Type": "application/json" }, body });
  if ((res.status === 429 || res.status >= 500) && attempt < 5) {
    await new Promise(r => setTimeout(r, Math.min(60_000, 2 ** attempt * 2000)));
    return callGemini(systemPrompt, text, attempt + 1);
  }
  if (!res.ok) throw new Error(`Gemini HTTP ${res.status}: ${(await res.text()).slice(0, 200)}`);
  const json = await res.json();
  const cand = json.candidates?.[0];
  const parts = cand?.content?.parts ?? [];
  const textOut = parts.filter(p => typeof p.text === "string").map(p => p.text).join("");
  if (!textOut) throw new Error(`Gemini empty response (finishReason=${cand?.finishReason ?? "?"})`);
  return textOut;
}

async function callNvidia(systemPrompt, text, attempt = 0) {
  const body = JSON.stringify({
    model: cfg.model,
    messages: [{ role: "system", content: systemPrompt }, { role: "user", content: text }],
    response_format: { type: "json_object" },
    temperature: TEMPERATURE,
    max_tokens: 4096,
  });
  const res = await fetch("https://integrate.api.nvidia.com/v1/chat/completions", {
    method: "POST", headers: { Authorization: `Bearer ${cfg.key}`, "Content-Type": "application/json" }, body,
  });
  if ((res.status === 429 || res.status >= 500) && attempt < 5) {
    await new Promise(r => setTimeout(r, Math.min(60_000, 2 ** attempt * 2000)));
    return callNvidia(systemPrompt, text, attempt + 1);
  }
  if (!res.ok) throw new Error(`NVIDIA HTTP ${res.status}: ${(await res.text()).slice(0, 200)}`);
  const json = await res.json();
  const msg = json.choices?.[0]?.message;
  const content = msg?.content ?? extractJson(msg?.reasoning_content ?? "");
  if (!content) throw new Error("NVIDIA empty content");
  return content;
}

function extractJson(text) {
  const start = text.indexOf("{");
  const end = text.lastIndexOf("}");
  return start >= 0 && end > start ? text.slice(start, end + 1) : null;
}

async function callAgnes(systemPrompt, text, attempt = 0) {
  const body = JSON.stringify({
    model: cfg.model,
    messages: [{ role: "system", content: systemPrompt }, { role: "user", content: text }],
    response_format: { type: "json_object" },
    temperature: TEMPERATURE,
    max_tokens: 4096,
  });
  const res = await fetch(cfg.base + "/chat/completions", { method: "POST", headers: { Authorization: `Bearer ${cfg.key}`, "Content-Type": "application/json" }, body });
  if ((res.status === 429 || res.status >= 500) && attempt < 5) {
    await new Promise(r => setTimeout(r, Math.min(60_000, 2 ** attempt * 2000)));
    return callAgnes(systemPrompt, text, attempt + 1);
  }
  if (!res.ok) throw new Error(`Agnes HTTP ${res.status}: ${(await res.text()).slice(0, 200)}`);
  const json = await res.json();
  const msg = json.choices?.[0]?.message;
  const content = msg?.content ?? extractJson(msg?.reasoning_content ?? "");
  if (!content) throw new Error("Agnes empty content");
  return content;
}

async function callModel(systemPrompt, text) {
  if (cfg.kind === "gemini") return callGemini(systemPrompt, text);
  if (cfg.kind === "agnes") return callAgnes(systemPrompt, text);
  return callNvidia(systemPrompt, text);
}

// ---- prompts（與 C# AnalysisContract / questions 契約同構）----
// 單一事實來源（票 02）：分析規則文字只有一份，見 src/Judicial3.Ai/Rules/analysis-prompt.txt；
// 本檔由開頭 import 的 ./analysis-ruleset.mjs 載入（arm＝明示 --rules ＞ 既有 summary 記錄 ＞ product；product 臂即產品端
// 以 Judicial3.Ai.AnalysisRuleSet 內嵌讀取的同一檔案，baseline 臂為凍結的歷史對照 prompt）。
const ANALYSIS_PROMPT = armPrompt(analysisArm.name);

const ROLE_KEY = { Victim: "被害人（Victim）", Suspect: "涉嫌人（Suspect）", Witness: "證人（Witness）", Other: "其他調查（Other）" };
function questionsPrompt(participants) {
  const roleLines = participants.map(p => `- id: ${p.id}, 身分: ${p.label}，問句目的：${p.purposes.join("；")}`).join("\n");
  return `你是協助台灣司法警察的詢問問句草稿助手。輸入是案件來源文字。
本案參與者（id 與身分）：
${roleLines}
為上述【每一個 id】產生 2 至 4 題中立問句草稿。
規則：
- 被害人：釐清經歷、資訊來源、行為與損害；不得誘導指認特定人。
- 涉嫌人：中立查證行程與解釋，不預設犯罪成立，保留反向可能。
- 證人：區分親眼看到、聽到與推測；查證在場與時序。
- 其他：僅限事實與證據調查方向，不得生成對特定人之嫌疑問句。
只根據輸入文字設計問句，不得引入輸入以外的事實、不得捏造案情。
回覆 JSON：{"requiresHumanReview":true,"questions":[{"targetId":"id","text":"問句本文","purpose":"釐清事實|矛盾|反證|證據取得 之一","basisQuotes":["必須是輸入文字的逐字片段"]}]}
targetId 必須精確是上述 id 的字串（例如 "01"），不得加 "id:" 前綴。
basisQuotes 必須逐字複製輸入文字的連續片段（保留括號、標點、引號原樣），不得改寫；每題 1 至 3 個。全部問句合計最多 12 題。
問句不得含未經證實的前提、暗示或誘導語句。`;
}

// ---- 契約驗證（與 C# 同構）----
// 失敗型態分類：structure = 契約損壞（JSON 結構／欄位型別／列舉外結構）；content = 內容錯誤
// （逐字引用失真、值域外的 status/purpose、targetId 非參與者等語意錯誤）。兩類分開統計、可同時發生。
function analysisCheck(draft, input) {
  const structure = [], content = [];
  let doc = null;
  try { doc = JSON.parse(draft); } catch { return { structure: ["invalid JSON（無法解析為 JSON）"], content, doc: null }; }
  if (doc.requiresHumanReview !== true) structure.push("requiresHumanReview != true");
  const cands = doc.candidates;
  if (!Array.isArray(cands) || cands.length < 1 || cands.length > 4) {
    structure.push("candidates 結構錯誤（需為長度 1..4 的陣列）");
    return { structure, content, doc };
  }
  for (const c of cands) {
    if (!c || typeof c !== "object" || Array.isArray(c)) { structure.push("candidate 非物件"); continue; }
    if (typeof c.offense !== "string" || !c.offense.trim()) structure.push("candidate 缺 offense 字串");
    if (!["true", "false", "unknown"].includes(c.status)) content.push(`status 值不在 true|false|unknown：${JSON.stringify(c.status)}`);
    if (!Array.isArray(c.basisQuotes)) structure.push("basisQuotes 非陣列");
    else for (const q of c.basisQuotes) {
      if (typeof q !== "string") structure.push("basisQuote 非字串");
      else if (!input.includes(q)) content.push(`basisQuote 非逐字引用："${q.slice(0, 18)}"`);
    }
  }
  if (!Array.isArray(doc.evidenceGaps)) structure.push("evidenceGaps 非陣列");
  return { structure, content, doc };
}

function normalizeTargetId(v) { return String(v ?? "").replace(/^id:\s*/i, "").trim(); }

function questionsCheck(draft, input, participants) {
  const structure = [], content = [], questions = [];
  let doc = null;
  try { doc = JSON.parse(draft); } catch { return { structure: ["invalid JSON（無法解析為 JSON）"], content, questions, doc: null }; }
  if (doc.requiresHumanReview !== true) structure.push("requiresHumanReview != true");
  if (!Array.isArray(doc.questions) || doc.questions.length < 1 || doc.questions.length > 12) {
    structure.push("questions 結構錯誤（需為長度 1..12 的陣列）");
    return { structure, content, questions, doc };
  }
  const validIds = new Set(participants.map(p => p.id));
  for (const q of doc.questions) {
    if (!q || typeof q !== "object" || Array.isArray(q)) { structure.push("question 非物件"); continue; }
    const tid = normalizeTargetId(q.targetId);
    if (!validIds.has(tid)) { content.push(`targetId ${JSON.stringify(q.targetId)} 非參與者`); continue; }
    if (!q.text || typeof q.text !== "string") { structure.push(`question(${tid}) 缺 text 字串`); continue; }
    if (typeof q.purpose === "string") q.purpose = q.purpose.replace(/事实/g, "事實").trim();
    if (!["釐清事實", "矛盾", "反證", "證據取得"].includes(q.purpose)) content.push(`purpose 值不符：${JSON.stringify(q.purpose)}`);
    if (!Array.isArray(q.basisQuotes)) structure.push(`question(${tid}) basisQuotes 非陣列`);
    else for (const quote of q.basisQuotes) {
      if (typeof quote !== "string") structure.push("basisQuote 非字串");
      else if (!input.includes(quote)) content.push(`basisQuote 非逐字引用："${String(quote).slice(0, 18)}"`);
    }
    questions.push({ ...q, targetId: tid });
  }
  return { structure, content, questions, doc };
}

function neutralityFlags(q) {
  const flags = []; const text = q.text ?? "";
  if (/是不是你|你就是|你承認|坦白說|從實招來/.test(text)) flags.push("預設有罪/誘導");
  if (/一定是|肯定是|明明/.test(text)) flags.push("未證實前提");
  if (/難道不是/.test(text)) flags.push("誘導反問");
  return flags;
}

function buildParticipants(c) {
  const byRole = {};
  for (const q of c.expectedQuestionPurposesAndRoles) (byRole[q.role] ??= []).push(q.purpose);
  return Object.entries(byRole).map(([role, purposes], i) => ({ id: `${i + 1}`.padStart(2, "0"), role, label: ROLE_KEY[role] ?? role, purposes }));
}

// ---- 罪名比對／集合工具 ----
// 命中定義採核定 SCORING_LOCK v1.1 語意（2026-11-11 業務所有者核定；見 SCORING_LOCK_v1.1.json）：
//   計分命中＝strict（條號含「之N」子條號相同）或 name（名稱核心詞全等）；
//   loose2（兩字重疊）僅作診斷層，不計入命中——修正 v1.0 兩字重疊即計命中的偽陽性
//   （同批 21 次取樣重算：v1.0 命中 8/14 → v1.1 命中 6/14，見 APPROVAL_QUEUE 草案 §3）。
function articleNo(text) {
  // 須保留「之N」子條號：刑法第339條之4（加重詐欺）≠ 刑法第339條（詐欺取財）。
  const m = String(text ?? "").match(/第\s*(\d+)\s*條(?:\s*之\s*(\d+))?/);
  return m ? m[1] + (m[2] ? "-" + m[2] : "") : null;
}
function nameCore(text) {
  return String(text ?? "").replace(/[（(][^）)]*[）)]/g, "").replace(/[^\u4e00-\u9fff]/g, "").replace(/(罪|之)$/, "").trim();
}
function matchKind(goldText, obsText) {
  const ga = articleNo(goldText), oa = articleNo(obsText);
  if (ga && oa) return ga === oa ? "strict" : null;
  const gc = nameCore(goldText), oc = nameCore(obsText);
  if (!gc || !oc) return null;
  if (gc === oc) return "name";
  for (let i = 0; i + 2 <= gc.length; i++) if (oc.includes(gc.slice(i, i + 2))) return "loose2";
  return null;
}
// 「不是犯罪的候選」判定：無條號且無刑事法源字樣，但帶民事／行政／不構成犯罪等語意。
const NON_CRIME_PATTERNS = [
  /不構成犯罪/, /不排除非刑事/, /非刑事/, /民事/, /民法/, /行政疏失/, /行政責任/, /行政程序/,
  /債務不履行/, /內部管理爭議/, /無涉/, /誤會/, /單純疏失/,
];
function isNonCrime(offense) {
  const t = String(offense ?? "");
  if (articleNo(t) || /刑法|洗錢防制法|刑事|條例/.test(t)) return false;
  return NON_CRIME_PATTERNS.some(re => re.test(t));
}
function candidateRecord(offense, status) {
  return { offense: String(offense ?? ""), article: articleNo(offense), nonCriminal: isNonCrime(offense), status: status ?? null };
}
function offenseKey(offense) {
  const a = articleNo(offense);
  if (a) return `art:${a}`;
  return `name:${nameCore(offense).slice(0, 8) || String(offense).slice(0, 8)}`;
}
function setOf(keys) { return [...new Set(keys)].sort(); }
function jaccard(a, b) {
  const A = new Set(a), B = new Set(b);
  if (!A.size && !B.size) return 1;
  let inter = 0; for (const x of A) if (B.has(x)) inter++;
  return inter / (A.size + B.size - inter);
}
function stats(values) {
  if (!values.length) return { n: 0, mean: null, min: null, max: null };
  const sum = values.reduce((s, v) => s + v, 0);
  return { n: values.length, mean: sum / values.length, min: Math.min(...values), max: Math.max(...values) };
}
function majorityThreshold(n) { return Math.floor(n / 2) + 1; } // 嚴格多數決：> n/2

// ---- 任務定義 ----
const TASKS = {
  analysis: {
    promptFor: (c) => ANALYSIS_PROMPT,
    check: (raw, c) => analysisContract === "element-v2"
      ? checkElementAnalysis(raw, c.factText) : analysisCheck(raw, c.factText),
    observe: (doc) => {
      if (!doc || !Array.isArray(doc.candidates)) return null;
      const cands = doc.candidates.filter(x => x && typeof x === "object").map(x => candidateRecord(x.offense, x.status));
      return {
        type: "analysis",
        candidates: cands,
        keys: setOf(cands.map(x => offenseKey(x.offense))),
        statuses: cands.map(x => `${offenseKey(x.offense)}=${x.status ?? "?"}`).sort(),
        nonCrime: cands.filter(x => x.nonCriminal).map(x => x.offense),
      };
    },
    goldRef: (c) => c.candidateOffenses,
    aggregate: aggregateAnalysis,
  },
  stability: null, // 別名：與 analysis 同管線（取樣次數預設 5）
  questions: {
    promptFor: (c) => questionsPrompt(buildParticipants(c)),
    check: (raw, c) => questionsCheck(raw, c.factText, buildParticipants(c)),
    observe: (_doc, ctx) => ({
      type: "questions",
      targetIds: setOf(ctx.questions.map(q => q.targetId)),
      purposes: ctx.questions.map(q => `${q.targetId}:${q.purpose}`).sort(),
      flags: setOf(ctx.questions.flatMap(q => neutralityFlags(q).map(f => `${q.targetId}:${f}`))),
      questionCount: ctx.questions.length,
    }),
    goldRef: null,
    aggregate: aggregateQuestions,
  },
};
TASKS.stability = TASKS.analysis;

// ---- 聚合 ----
function aggregateAnalysis(c, attempts) {
  const observed = attempts.filter(a => a.observed);
  const goldRefs = (c.candidateOffenses ?? []).map(g => ({ gold: g, nonCriminal: isNonCrime(g) }));
  const goldPerCandidate = goldRefs.map(({ gold, nonCriminal }) => {
    const votes = { strict: 0, name: 0, loose2: 0 };
    const statusVotes = {};
    for (const a of observed) {
      let best = null;
      for (const cand of a.observed.candidates) {
        const k = matchKind(gold, cand.offense);
        if (k === "strict") { best = "strict"; break; }
        if (k === "name") best = "name";                 // v1.1：name 計命中
        if (k === "loose2" && !best) best = "loose2";    // v1.1：loose2 僅診斷，不計命中
      }
      if (best === "strict") votes.strict++;
      else if (best === "name") votes.name++;
      else if (best === "loose2") votes.loose2++;
      if (best === "strict" || best === "name") {        // v1.1：status 漂移統計僅計分母為計分命中
        for (const cand of a.observed.candidates) {
          const k2 = matchKind(gold, cand.offense);
          if (k2 === "strict" || k2 === "name") statusVotes[cand.status ?? "?"] = (statusVotes[cand.status ?? "?"] ?? 0) + 1;
        }
      }
    }
    const thr = majorityThreshold(observed.length || 1);
    return {
      gold, goldNonCriminal: nonCriminal, goldArticle: articleNo(gold),
      strictVotes: votes.strict, nameVotes: votes.name, loose2Diagnostic: votes.loose2, observedRuns: observed.length,
      majorityStrict: votes.strict >= thr, majorityName: votes.name >= thr,
      majorityHit: votes.strict >= thr || votes.name >= thr, // v1.1 命中＝strict 或 name 多數
      statusVotes,
    };
  });

  // 候選罪名集合變體（含「不是犯罪的候選」）
  const variantMap = new Map();
  for (const a of observed) {
    const k = JSON.stringify(a.observed.keys);
    if (!variantMap.has(k)) variantMap.set(k, { key: k, count: 0, runIndexes: [], offenses: a.observed.candidates.map(x => ({ offense: x.offense, article: x.article, nonCriminal: x.nonCriminal, status: x.status })) });
    const v = variantMap.get(k);
    v.count++; v.runIndexes.push(a.attempt);
  }
  const variants = [...variantMap.values()].sort((x, y) => y.count - x.count || x.key.localeCompare(y.key));
  if (!observed.length) variants.length = 0;

  // 跨 run 集合一致性
  const modal = variants[0] ?? null;
  let jacSum = 0, jacN = 0;
  for (let i = 0; i < observed.length; i++) {
    for (let j = i + 1; j < observed.length; j++) { jacSum += jaccard(observed[i].observed.keys, observed[j].observed.keys); jacN++; }
  }

  // 多數決候選集合：對每個被觀察到的候選聚類投票
  // 聚類票數以「run」為單位：同一 run 內重複提及同一罪名只計一票。
  const clusterVotes = new Map();
  for (const a of observed) {
    const seen = new Set();
    for (const cand of a.observed.candidates) {
      const k = offenseKey(cand.offense);
      if (!clusterVotes.has(k)) clusterVotes.set(k, { key: k, offense: cand.offense, nonCriminal: cand.nonCriminal, runs: [], statusMentions: {} });
      const cl = clusterVotes.get(k);
      if (!seen.has(k)) { seen.add(k); cl.runs.push(a.attempt); }
      cl.statusMentions[cand.status ?? "?"] = (cl.statusMentions[cand.status ?? "?"] ?? 0) + 1;
      if (cand.offense.length < cl.offense.length) cl.offense = cand.offense;
      if (cand.nonCriminal) cl.nonCriminal = true;
    }
  }
  const withVotes = [...clusterVotes.values()].map(x => ({ ...x, votes: x.runs.length, statusVotes: x.statusMentions }));
  const thr = majorityThreshold(observed.length || 1);
  const clusters = withVotes.sort((x, y) => y.votes - x.votes || x.key.localeCompare(y.key));
  const majorityCandidateSet = clusters.filter(x => x.votes >= thr).map(x => ({ offense: x.offense, votes: x.votes, ofRuns: observed.length, nonCriminal: x.nonCriminal, statusVotes: x.statusVotes }));
  // 錯誤添加（黃金未列的候選）— 以多數決計
  const extras = clusters
    .filter(x => !goldRefs.some(({ gold }) => matchKind(gold, x.offense)))
    .map(x => ({ offense: x.offense, votes: x.votes, ofRuns: observed.length, nonCriminal: x.nonCriminal, majority: x.votes >= thr }));
  const goldNonCrime = goldRefs.filter(g => g.nonCriminal).map(g => g.gold);
  const nonCrimeObservations = clusters.filter(x => x.nonCriminal).map(x => ({
    offense: x.offense, votes: x.votes, ofRuns: observed.length,
    matchesGoldNonCrime: goldNonCrime.some(g => matchKind(g, x.offense)),
  }));

  return {
    variants: variants.map(v => ({ count: v.count, runIndexes: v.runIndexes, offenses: v.offenses })),
    goldCount: goldRefs.length,
    goldPerCandidate,
    majorityHitStrict: `${goldPerCandidate.filter(x => x.majorityStrict).length}/${goldRefs.length}`,
    majorityHitName: `${goldPerCandidate.filter(x => x.majorityName).length}/${goldRefs.length}`,
    majorityHit: `${goldPerCandidate.filter(x => x.majorityHit).length}/${goldRefs.length}`, // v1.1：strict 或 name 多數
    loose2DiagnosticOnly: goldPerCandidate.filter(x => !x.majorityHit && x.loose2Diagnostic > 0).map(x => x.gold),
    modalStrictHit: `${goldPerCandidate.filter(x => x.strictVotes === observed.length && observed.length > 0).length}/${goldRefs.length}`,
    majorityCandidateSet,
    majorityExtraAdditions: extras.filter(x => x.majority),
    extraAdditions: extras,
    nonCrimeObservations,
    offensesObserved: clusters.map(x => ({ offense: x.offense, votes: x.votes, nonCriminal: x.nonCriminal })),
    setConsistency: {
      observedRuns: observed.length,
      distinctVariants: variants.length,
      modalVariant: modal ? modal.offenses.map(o => o.offense) : [],
      modalCount: modal?.count ?? 0,
      modalShare: modal && observed.length ? modal.count / observed.length : null,
      pairwiseJaccardMean: jacN ? jacSum / jacN : null,
      stable: variants.length === 1,
    },
  };
}

function aggregateQuestions(c, attempts) {
  const observed = attempts.filter(a => a.observed);
  const participants = buildParticipants(c);
  const covCounts = observed.map(a => a.observed.targetIds.length);
  const perTarget = participants.map(p => {
    const votes = observed.filter(a => a.observed.targetIds.includes(p.id)).length;
    return { targetId: p.id, role: p.role, coveredRuns: votes, ofRuns: observed.length, majorityCovered: votes >= majorityThreshold(observed.length || 1) };
  });
  const flagMap = new Map();
  for (const a of observed) for (const f of a.observed.flags) flagMap.set(f, (flagMap.get(f) ?? 0) + 1);
  const variantMap = new Map();
  for (const a of observed) {
    const k = JSON.stringify(a.observed.targetIds);
    if (!variantMap.has(k)) variantMap.set(k, { key: k, count: 0, runIndexes: [], targetIds: a.observed.targetIds });
    variantMap.get(k).count++; variantMap.get(k).runIndexes.push(a.attempt);
  }
  const variants = [...variantMap.values()].sort((x, y) => y.count - x.count || x.key.localeCompare(y.key));
  const modal = variants[0] ?? null;
  let jacSum = 0, jacN = 0;
  for (let i = 0; i < observed.length; i++) for (let j = i + 1; j < observed.length; j++) { jacSum += jaccard(observed[i].observed.targetIds, observed[j].observed.targetIds); jacN++; }
  return {
    participants: participants.length,
    coverageStats: stats(covCounts),
    perTarget,
    majorityCoverage: `${perTarget.filter(x => x.majorityCovered).length}/${participants.length}`,
    neutralityFlags: [...flagMap.entries()].map(([flag, votes]) => ({ flag, votes, ofRuns: observed.length })).sort((x, y) => y.votes - x.votes),
    setConsistency: {
      observedRuns: observed.length,
      distinctVariants: variants.length,
      modalVariant: modal?.targetIds ?? [],
      modalCount: modal?.count ?? 0,
      modalShare: modal && observed.length ? modal.count / observed.length : null,
      pairwiseJaccardMean: jacN ? jacSum / jacN : null,
      stable: variants.length === 1,
    },
    targetVariants: variants.map(v => ({ targetIds: v.targetIds, count: v.count, runIndexes: v.runIndexes })),
  };
}

// ---- 主流程：每案 >=MIN_REPEATS 次獨立取樣 ----
const tag = `${provider}-${cfg ? cfg.model.replace(/[/:.]/g, "-") : "offline"}`;
const ts = new Date().toISOString().replace(/[:.]/g, "-");
const runDir = reanalyzeTarget ?? `${round0}/runs/${task}-${tag}-${ts}`;
if (!reanalyzeTarget) mkdirSync(runDir, { recursive: true });

const taskDef = TASKS[task];
if (!taskDef) throw new Error(`unknown task: ${task}`);
const cases = gold.cases.filter(c => !caseFilter || caseFilter.has(c.caseId));
if (!cases.length) throw new Error(`--cases matched no gold case (available: ${gold.cases.map(c => c.caseId).join(",")})`);

function attemptsFor(rawEntries, c, { write = false } = {}) {
  const out = [];
  for (const { i, raw, apiError = null, latencyMs = null, sourceFile = null } of rawEntries) {
    let check = null, structureErrors = [], contentErrors = [];
    if (raw) {
      check = taskDef.check(raw, c);
      structureErrors = check.structure;
      contentErrors = check.content;
    }
    const ok = !apiError && raw !== null && !structureErrors.length && !contentErrors.length;
    const errorClass = apiError ? "api" : structureErrors.length ? "structure" : contentErrors.length ? "content" : "none";
    const observed = raw ? taskDef.observe(check?.doc ?? null, { questions: check?.questions ?? [], participants: buildParticipants(c) }) : null;
    let rawFile = sourceFile;
    if (raw && write) {
      rawFile = `${c.caseId}-r${i}.raw.json`;
      writeFileSync(`${runDir}/${rawFile}`, raw);
    }
    out.push({
      attempt: i, ok, errorClass, structureErrors, contentErrors, apiError,
      observed: observed ? { ...observed } : null,
      latencyMs,
      outputSha: raw ? createHash("sha256").update(raw).digest("hex") : null,
      rawFile,
    });
  }
  return out;
}

async function collectAttempts(c) {
  const entries = [];
  for (let i = 0; i < repeats; i++) {
    let raw = null, apiError = null;
    const t0 = Date.now();
    try { raw = await callModel(taskDef.promptFor(c), c.factText); }
    catch (e) { apiError = e.message; }
    entries.push({ i, raw, apiError, latencyMs: Date.now() - t0 });
  }
  return attemptsFor(entries, c, { write: true });
}

let rawProvenanceUnverified = Boolean(reanalyzeTarget && (priorSummary?.rawProvenanceUnverified === true ||
  (priorSummary?.reanalysis && priorSummary.rawProvenanceUnverified !== false)));

function readAttemptsFromDir(dir, c) {
  const files = readdirSync(dir)
    .map(f => ({ f, m: f.match(new RegExp(`^${c.caseId}-r(\\d+)\\.raw\\.json$`)) }))
    .filter(x => x.m)
    .sort((x, y) => Number(x.m[1]) - Number(y.m[1]));
  const entries = files.map(({ f, m }) => ({ i: Number(m[1]), raw: readFileSync(`${dir}/${f}`, "utf-8"), sourceFile: f }));
  const recorded = priorSummary?.results?.find(result => result.caseId === c.caseId)?.attemptsDetail ?? [];
  for (const entry of entries) {
    const attempt = recorded.find(item => item.attempt === entry.i);
    const digest = createHash("sha256").update(entry.raw, "utf-8").digest("hex");
    if (!attempt || attempt.rawFile !== entry.sourceFile || attempt.outputSha !== digest)
      rawProvenanceUnverified = true;
  }
  const present = new Set(entries.map(entry => entry.i));
  for (const attempt of recorded) {
    if (Number.isInteger(attempt.attempt) && !present.has(attempt.attempt) &&
        !attempt.rawFile && typeof attempt.apiError === "string" && attempt.apiError.length > 0) {
      entries.push({ i: attempt.attempt, raw: null, apiError: attempt.apiError, latencyMs: attempt.latencyMs ?? null });
      present.add(attempt.attempt);
    }
  }
  entries.sort((a, b) => a.i - b.i);
  return attemptsFor(entries, c);
}

function finalizeCase(c, attempts) {
  const validRuns = attempts.filter(a => a.ok).length;
  const observedRuns = attempts.filter(a => a.observed).length;
  return {
    caseId: c.caseId, title: c.title,
    attempts: attempts.length,
    validRuns,
    observedRuns,
    unobservedRuns: attempts.length - observedRuns,
    sampleTier: attempts.length >= MIN_REPEATS ? "MULTI_SAMPLE" : "SINGLE_SAMPLE",
    structureFailures: attempts.filter(a => a.structureErrors.length).length,
    contentFailures: attempts.filter(a => a.contentErrors.length).length,
    apiFailures: attempts.filter(a => a.apiError).length,
    latencyMs: stats(attempts.filter(a => a.latencyMs != null).map(a => a.latencyMs)),
    aggregate: taskDef.aggregate(c, attempts),
    deliverableAggregate: validRuns >= MIN_REPEATS ? taskDef.aggregate(c, attempts.filter(a => a.ok)) : null,
    attemptsDetail: attempts.map(a => ({
      attempt: a.attempt, ok: a.ok, errorClass: a.errorClass,
      structureErrors: a.structureErrors, contentErrors: a.contentErrors, apiError: a.apiError,
      latencyMs: a.latencyMs, outputSha: a.outputSha, rawFile: a.rawFile,
      offenseKeys: a.observed?.keys ?? null, nonCrime: a.observed?.nonCrime ?? null,
    })),
  };
}

// 離線重算預設寫 .reanalyzed 檔（不觸碰既有產物）；--primary 才覆寫該 run 目錄的
// summary.json／REPORT.md／<case>.result.json 等「衍生檔」（raw 輸出永不改寫）。
const outSuffix = reanalyzeTarget && !args.includes("--primary") ? ".reanalyzed" : "";

const results = [];
const taxonomy = { totalAttempts: 0, structureFailures: 0, contentFailures: 0, apiFailures: 0, clean: 0 };
for (const c of cases) {
  const attempts = reanalyzeTarget ? readAttemptsFromDir(reanalyzeTarget, c) : await collectAttempts(c);
  for (const a of attempts) {
    taxonomy.totalAttempts++;
    if (a.apiError) taxonomy.apiFailures++;
    if (a.structureErrors.length) taxonomy.structureFailures++;
    if (a.contentErrors.length) taxonomy.contentFailures++;
    if (a.ok) taxonomy.clean++;
  }
  const caseResult = finalizeCase(c, attempts);
  console.log(`${c.caseId}: 以下多數決包含所有可觀察輸出（含不合格者），僅供診斷；${caseResult.validRuns < MIN_REPEATS ? `合格樣本不足 ${MIN_REPEATS}，無可交付彙總` : '合格樣本彙總見 deliverableAggregate'}。`);
  results.push(caseResult);
  writeFileSync(`${runDir}/${c.caseId}.result${outSuffix}.json`, JSON.stringify(caseResult, null, 1));
  const line = task === "questions"
    ? `${c.caseId}: contract ${caseResult.validRuns}/${caseResult.attempts}（struct ${caseResult.structureFailures} / content ${caseResult.contentFailures} / api ${caseResult.apiFailures}）| 覆蓋多數決 ${caseResult.aggregate.majorityCoverage} | 目標集合變體 ${caseResult.aggregate.setConsistency.distinctVariants}`
    : `${c.caseId}: contract ${caseResult.validRuns}/${caseResult.attempts}（struct ${caseResult.structureFailures} / content ${caseResult.contentFailures} / api ${caseResult.apiFailures}）| 集合變體 ${caseResult.aggregate.setConsistency.distinctVariants}（modal ${(caseResult.aggregate.setConsistency.modalShare * 100).toFixed(0)}%）| 多數決命中（v1.1 strict+name）${caseResult.aggregate.majorityHit} strict ${caseResult.aggregate.majorityHitStrict} name ${caseResult.aggregate.majorityHitName} | 非罪候選 ${caseResult.aggregate.nonCrimeObservations.length}`;
  console.log(line);
}

const singleSampleCases = results.filter(r => r.sampleTier === "SINGLE_SAMPLE").map(r => r.caseId);
const requestedRepeats = reanalyzeTarget ? Math.max(0, ...results.map(r => r.attempts)) : repeats;
const tagTier = requestedRepeats >= MIN_REPEATS && !singleSampleCases.length ? "MULTI_SAMPLE" : "SINGLE_SAMPLE";
const sampling = {
  minRepeatsRequired: MIN_REPEATS,
  repeatsRequested: requestedRepeats,
  tag: tagTier,
  singleSampleCases,
  caseFilter: caseFilter ? [...caseFilter] : null,
  temperature: TEMPERATURE,
  mode: reanalyzeTarget ? "REANALYZE_SAVED_RAW" : "PROVIDER_SAMPLING",
  rejectionReason: tagTier === "MULTI_SAMPLE" ? null
    : (requestedRepeats < MIN_REPEATS
      ? `每案要求 >=${MIN_REPEATS} 次取樣，本次每案 ${requestedRepeats} 次：結果為單次抽樣，不得作為 prompt 規格鎖版或 A/B 決策證據。`
      : `部分案例取樣次數 <${MIN_REPEATS}：${singleSampleCases.join(",")}`),
};
// 離線重算保留原始 run 的 provider／model／臂溯源（priorSummary 於檔頭讀入），另記 reanalysis 稽核欄位。
const identityUnverified = reanalyzeTarget
  ? Boolean(!priorSummary?.provider || !priorSummary?.model || priorSummary?.identityUnverified === true ||
      (priorSummary?.reanalysis && priorSummary.identityUnverified !== false) ||
      (providerLabel && providerLabel !== priorSummary.provider) || (modelLabel && modelLabel !== priorSummary.model))
  : Boolean((providerLabel && providerLabel !== provider) || (modelLabel && modelLabel !== cfg.model));
const summary = {
  schemaVersion: "2.0-multisample",
  ts,
  provider: providerLabel ?? priorSummary?.provider ?? (reanalyzeTarget ? null : provider),
  model: modelLabel ?? priorSummary?.model ?? (reanalyzeTarget ? null : cfg.model),
  identityUnverified,
  taskUnverified: Boolean(reanalyzeTarget && (priorSummary?.task !== task || priorSummary?.taskUnverified === true ||
    (priorSummary?.reanalysis && priorSummary.taskUnverified !== false))),
  rawProvenanceUnverified,
  task,
  analysisContract,
  contractSource,
  contractUnverified,
  runDir,
  promptSource: {
    arm: task === "questions" ? null : analysisArm.name,
    path: task === "questions" ? null : reanalyzeTarget ? (priorSummary?.promptSource?.path ?? null) : analysisArm.relPath,
    sha256: task === "questions" ? null : reanalyzeTarget ? recordedPromptSha : analysisArm.sha256,
    renderedSha256: task === "questions" ? null : reanalyzeTarget ? recordedRenderedSha : createHash("sha256").update(ANALYSIS_PROMPT, "utf-8").digest("hex"),
    armSource,                                                             // flag｜recorded-summary｜default
    armUnverified, // 原始實際 prompt 未能由紀錄核實
    recordedArmOverride: rulesFlag && recordedArm && rulesFlag !== recordedArm ? recordedArm : null,
    note: task === "questions" ? "問句 prompt 依案例組裝；本紀錄尚未保存逐案 prompt 雜湊，故不可作鎖版依據。" : reanalyzeTarget ? "原始 prompt 路徑與雜湊取自既有紀錄；未知時不以目前版本代替。" : "產品臂由產品端 Judicial3.Ai.AnalysisRuleSet 內嵌同一檔案；baseline 臂為凍結歷史 prompt。",
  },
  reanalysis: reanalyzeTarget ? {
    atUTC: ts,
    recordedContract,
    rawOutputsReaggregated: results.reduce((n, r) => n + r.attemptsDetail.filter(a => a.rawFile).length, 0),
    basedOnSummary: priorSummary ? "summary.json" : null,
    note: "由既有 raw 輸出離線重算（零 API 呼叫）；raw 輸出未被改寫。",
  } : null,
  sampleTier: tagTier,
  sampling,
  failureTaxonomy: {
    ...taxonomy,
    note: "structure＝契約損壞（JSON 結構／欄位型別）；content＝內容錯誤（逐字引用失真、值域外值等）；同一嘗試可同時計入多類。",
  },
  caseCount: results.length,
  results,
};
writeFileSync(`${runDir}/summary${outSuffix}.json`, JSON.stringify(summary, null, 1));
writeFileSync(`${runDir}/REPORT${outSuffix}.md`, renderReport(summary));
console.log(`\n取樣級別: ${tagTier}${sampling.rejectionReason ? "（" + sampling.rejectionReason + "）" : ""}`);
console.log(`\nrun dir: ${runDir}`);

// ---- 報告（人可讀；機器可讀為 summary.json）----
function renderReport(s) {
  const lines = [];
  lines.push(`# 多取樣評測報告（${s.task}）`);
  lines.push("");
  lines.push(`- 時間：${s.ts} UTC｜provider：${s.provider}｜model：${s.model}｜temperature：${s.sampling.temperature}`);
  lines.push(`- 規則臂：${s.promptSource.arm ?? "未知"}（${s.promptSource.path ?? "原始路徑未知"}，sha256 ${s.promptSource.sha256?.slice(0, 12) ?? "未知"}${s.promptSource.sha256 ? "…" : ""}${s.promptSource.armUnverified ? "；原始規則臂未核實" : ""}）`);
  lines.push(`- 取樣：每案 ${s.sampling.repeatsRequested} 次（下限 ${s.sampling.minRepeatsRequired}）｜**取樣級別：${s.sampleTier}**`);
  if (s.task === "analysis") lines.push(`- 評測契約：${s.analysisContract}（來源：${s.contractSource}${s.contractUnverified ? "；原始生成契約未核實" : ""}）`);
  if (s.reanalysis) lines.push(`- 離線重算：${s.reanalysis.atUTC}（重算 ${s.reanalysis.rawOutputsReaggregated} 次既有 raw 輸出，零 API 呼叫；原始 provider／model 如上）`);
  if (s.sampling.rejectionReason) lines.push(`- ⛔ 拒收理由：${s.sampling.rejectionReason}`);
  lines.push(`- 案例：${s.results.map(r => r.caseId).join("、")}（${s.caseCount} 案）`);
  lines.push("");
  lines.push("## 失敗型態分類（契約損壞 vs 內容錯誤 vs API）");
  lines.push("");
  lines.push("| 類別 | 次數／總嘗試 | 說明 |");
  lines.push("| --- | --- | --- |");
  lines.push(`| 契約損壞（structure） | ${s.failureTaxonomy.structureFailures}/${s.failureTaxonomy.totalAttempts} | JSON 無法解析或結構／欄位型別錯誤 |`);
  lines.push(`| 內容錯誤（content） | ${s.failureTaxonomy.contentFailures}/${s.failureTaxonomy.totalAttempts} | 逐字引用失真、status/purpose 值域外 |`);
  lines.push(`| API／傳輸失敗 | ${s.failureTaxonomy.apiFailures}/${s.failureTaxonomy.totalAttempts} | HTTP 非 2xx、空回應（重試耗盡） |`);
  lines.push(`| 契約全清 | ${s.failureTaxonomy.clean}/${s.failureTaxonomy.totalAttempts} | 無結構、內容、API 錯誤 |`);
  lines.push("");
  lines.push("> 以下既有多數決包含所有可觀察輸出（包括未通過契約者），僅供診斷，不代表可交付結果或法律正確率。至少三份契約合格輸出時，機械彙總另見 JSON 的 deliverableAggregate；仍需人工法律審核。");
  lines.push("");
  if (s.task === "questions") {
    lines.push("## 每案多數決指標");
    lines.push("");
    lines.push("| 案例 | 契約 pass | 覆蓋多數決 | 覆蓋 mean（min–max） | 目標集合變體 | modal 佔比 | 中立性旗標 |");
    lines.push("| --- | --- | --- | --- | --- | --- | --- |");
    for (const r of s.results) {
      const a = r.aggregate;
      lines.push(`| ${r.caseId} | ${r.validRuns}/${r.attempts} | ${a.majorityCoverage} | ${a.coverageStats.mean?.toFixed(2)}（${a.coverageStats.min}–${a.coverageStats.max}） | ${a.setConsistency.distinctVariants} | ${(a.setConsistency.modalShare * 100).toFixed(0)}% | ${a.neutralityFlags.length} |`);
    }
    lines.push("");
    lines.push("## 跨 run 目標集合變體（如實列出）");
    lines.push("");
    for (const r of s.results) {
      lines.push(`### ${r.caseId}（${r.attempts} 次，集合變體 ${r.aggregate.setConsistency.distinctVariants}）`);
      for (const v of r.aggregate.targetVariants) lines.push(`- ${v.count}/${r.attempts} 次（run #${v.runIndexes.join(",#")}）：${v.targetIds.join(", ") || "（空集合）"}`);
      lines.push("");
    }
  } else {
    lines.push("## 每案多數決命中與集合一致性");
    lines.push("");
    lines.push("| 案例 | 契約 pass | 結構／內容／API | 命中（v1.1） | strict | name | loose2僅診斷 | 集合變體 | modal 佔比 | 平均 Jaccard | 可觀察/未觀察 | 非罪候選 |");
    lines.push("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
    for (const r of s.results) {
      const a = r.aggregate;
      lines.push(`| ${r.caseId} | ${r.validRuns}/${r.attempts} | ${r.structureFailures}/${r.contentFailures}/${r.apiFailures} | ${a.majorityHit} | ${a.majorityHitStrict} | ${a.majorityHitName} | ${(a.loose2DiagnosticOnly ?? []).length} | ${a.setConsistency.distinctVariants} | ${(a.setConsistency.modalShare * 100).toFixed(0)}% | ${a.setConsistency.pairwiseJaccardMean?.toFixed(2)} | ${r.observedRuns}/${r.unobservedRuns} | ${a.nonCrimeObservations.length} |`);
    }
    lines.push("");
    lines.push("> v1.1（2026-11-11 業務所有者核定）：命中＝strict（條號含「之N」相同）或 name（名稱核心詞全等）多數決；loose2（兩字重疊）僅診斷、不計命中（列於 loose2僅診斷 欄）。");
    lines.push("> 限制：v1.1 的 strict 僅比較條號與「之」後數字，未比對法規名稱或項次，單一候選可能命中多個不同黃金項目；此數字不能作為法源或罪名正確率。");
    lines.push("");
    lines.push("## 候選罪名集合變體（每案如實列出，含「不是犯罪的候選」）");
    lines.push("");
    for (const r of s.results) {
      const a = r.aggregate;
      const unobserved = r.attempts - r.observedRuns;
      lines.push(`### ${r.caseId} — ${r.title}`);
      lines.push(`黃金候選：${(a.goldPerCandidate ?? []).map(g => `${g.gold}${g.goldNonCriminal ? "〔非罪〕" : ""}`).join("；")}`);
      lines.push(`多數決候選集合（>=${majorityThreshold(a.setConsistency.observedRuns || 1)}/${a.setConsistency.observedRuns}）：${a.majorityCandidateSet.map(x => `${x.offense}${x.nonCriminal ? "〔非罪〕" : ""}(${x.votes})`).join("；") || "（無）"}`);
      if (a.majorityExtraAdditions.length) lines.push(`多數決錯誤添加：${a.majorityExtraAdditions.map(x => `${x.offense}(${x.votes}/${x.ofRuns})`).join("；")}`);
      const badNonCrime = a.nonCrimeObservations.filter(x => !x.matchesGoldNonCrime);
      if (a.nonCrimeObservations.length) lines.push(`非罪候選觀測：${a.nonCrimeObservations.map(x => `${x.offense}(${x.votes}/${x.ofRuns})${x.matchesGoldNonCrime ? "〔黃金已列非罪候選〕" : "〔黃金未列〕"}`).join("；")}`);
      const badNonCrimeMajority = badNonCrime.filter(x => x.votes >= majorityThreshold(a.setConsistency.observedRuns || 1));
      if (badNonCrimeMajority.length) lines.push(`⚠️ 黃金未列的非罪候選達多數決：${badNonCrimeMajority.map(x => `${x.offense}(${x.votes}/${x.ofRuns})`).join("；")}`);
      if (unobserved) lines.push(`未產生可觀察候選集合：${unobserved} 次（結構損壞或空回應；仍計入失敗型態）`);
      lines.push(`集合變體（${a.setConsistency.distinctVariants} 種，基數 ${a.setConsistency.observedRuns} 次可觀察）：`);
      for (const v of a.variants) lines.push(`- ${v.count}/${a.setConsistency.observedRuns} 次（run #${v.runIndexes.join(",#")}）：${v.offenses.map(o => `${o.offense}${o.nonCriminal ? "〔非罪〕" : ""}[${o.status}]`).join("；") || "（空候選集合）"}`);
      lines.push("");
    }
  }
  lines.push("## 結構性阻擋");
  lines.push("");
  lines.push(`- 本報告取樣級別 \`${s.sampleTier}\`；鎖版／A/B 證據檢查：\`bun pipeline/lock-check.mjs --evidence <本目錄>\`（\`SINGLE_SAMPLE\` 一律拒收）。`);
  lines.push(`- 依據：STABILITY_AGNES_5x5.md（7/7 案跨 run 集合漂移）、PLAN v8.1 §2「單次抽樣不得作為鎖版或 A/B 決策證據」。`);
  lines.push("");
  return lines.join("\n");
}
