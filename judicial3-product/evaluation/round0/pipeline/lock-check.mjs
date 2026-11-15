#!/usr/bin/env bun
// 鎖版／A/B 證據檢查閘門：拒收任何單次抽樣（SINGLE_SAMPLE）或取樣 <3 次的評測證據。
//
// 依據：STABILITY_AGNES_5x5.md（7 案 × 5 次全部集合漂移，單次抽樣噪音主導）；
//       PLAN v8.1 §2「單次抽樣不得作為鎖版或 A/B 決策證據」、§7「SINGLE_SAMPLE 證據被鎖版檢查拒收」。
//
// Usage:
//   bun lock-check.mjs --evidence <summary.json|run 目錄|檔案...> [--evidence ...] [--json] [--quiet]
//
// 判準（逐檔獨立判定，任一檔不合格即整體 REJECT）：
//   PASS   evidence.sampling.tag === "MULTI_SAMPLE"
//          且 sampling.repeatsRequested >= sampling.minRepeatsRequired(>=3)
//          且 sampling.singleSampleCases 為空
//          且每個 result.attempts >= minRepeatsRequired
//          且每案契約合格輸出 >= minRepeatsRequired（不足不可用於鎖版）。
//   REJECT 其餘全部情形，特別是：
//          * sampling.tag === "SINGLE_SAMPLE"（單次抽樣證據）；
//          * 缺 sampling 區塊（run.mjs 多取樣版之前的舊 run 紀錄＝單次抽樣）；
//          * sampling.caseFilter 非空（子集取樣不得作為全案例集鎖版依據）。
// Exit code: 0 = 全部合格；1 = 有證據被拒收；2 = 用法錯誤。
import { readFileSync, statSync, readdirSync } from "node:fs";
import { join } from "node:path";

const args = process.argv.slice(2);
function argAll(name) {
  const out = [];
  for (let i = 0; i < args.length; i++) if (args[i] === name && args[i + 1]) out.push(args[i + 1]);
  return out;
}
const wantJson = args.includes("--json");
const quiet = args.includes("--quiet");
const inputs = argAll("--evidence");
if (!inputs.length) {
  console.error("用法：bun lock-check.mjs --evidence <summary.json|run 目錄> [--evidence ...] [--json]");
  process.exit(2);
}

function collectEvidenceFiles(path) {
  const st = statSync(path);
  if (st.isFile()) return [path];
  const out = [];
  for (const entry of readdirSync(path)) {
    if (entry === "summary.json") out.push(join(path, entry));
  }
  if (!out.length) {
    for (const entry of readdirSync(path)) {
      if (/\.result\.json$/.test(entry)) out.push(join(path, entry));
      else if (/\.json$/.test(entry) && !/\.raw\.json$/.test(entry)) out.push(join(path, entry));
    }
  }
  return out.sort();
}

const MIN = 3;
const verdicts = [];
for (const input of inputs) {
  let files;
  try { files = collectEvidenceFiles(input); }
  catch (e) { verdicts.push({ evidence: input, verdict: "REJECT", reasons: [`無法讀取證據路徑：${e.message}`] }); continue; }
  if (!files.length) { verdicts.push({ evidence: input, verdict: "REJECT", reasons: ["目錄中找不到 summary.json 或結果 JSON"] }); continue; }

  for (const file of files) {
    const reasons = [];
    let doc = null;
    try { doc = JSON.parse(readFileSync(file, "utf-8")); }
    catch (e) { verdicts.push({ evidence: file, verdict: "REJECT", reasons: [`證據非合法 JSON：${e.message}`] }); continue; }

    if (doc.contractUnverified === true) reasons.push("原始生成契約未核實，不得作為鎖版或 A/B 決策證據。");
    if (doc.promptSource?.armUnverified === true) reasons.push("原始 prompt 規則臂未核實，不得作為鎖版或 A/B 決策證據。");
    if (typeof doc.provider !== "string" || !doc.provider.trim() || typeof doc.model !== "string" || !doc.model.trim() || doc.identityUnverified !== false)
      reasons.push("原始供應商或模型缺失、被重標或未核實，無法確認評分可比。");
    if (doc.promptSource?.armUnverified !== false || typeof doc.promptSource?.sha256 !== "string" || !/^[a-f0-9]{64}$/i.test(doc.promptSource.sha256))
      reasons.push("原始 prompt 雜湊或其核實狀態缺失，無法確認評分可比。");
    if (typeof doc.promptSource?.renderedSha256 !== "string" || !/^[a-f0-9]{64}$/i.test(doc.promptSource.renderedSha256))
      reasons.push("實際 system prompt 雜湊缺失，無法確認評分可比。");
    if (doc.taskUnverified !== false || doc.rawProvenanceUnverified !== false)
      reasons.push("原始任務或輸出檔案身分未核實，無法作為鎖版或 A/B 證據。");
    if (!["analysis", "stability", "questions"].includes(doc.task))
      reasons.push("評測任務缺失或不明，無法確認評分可比。");
    if (["analysis", "stability"].includes(doc.task) && (!["candidate-v1", "element-v2"].includes(doc.analysisContract) || doc.contractUnverified !== false))
      reasons.push("分析契約或其核實狀態缺失，無法確認評分可比。");
    if (doc.reanalysis && doc.promptSource?.armUnverified !== false)
      reasons.push("重算的原始 prompt 規則臂核實狀態缺失，無法確認評分可比。");

    const s = doc.sampling;
    if (!s) {
      reasons.push("缺少 sampling 區塊：此證據來自多取樣管線之前的單次抽樣 run（SINGLE_SAMPLE），不得作為鎖版或 A/B 決策依據。");
    } else {
      const configuredMin = Number(s.minRepeatsRequired ?? MIN);
      const min = Number.isInteger(configuredMin) && configuredMin >= MIN ? configuredMin : MIN;
      if (!Number.isInteger(configuredMin) || configuredMin < MIN) reasons.push("sampling.minRepeatsRequired 必須是至少 3 的整數。");
      if (s.tag === "SINGLE_SAMPLE") reasons.push(`證據自標 SINGLE_SAMPLE：${s.rejectionReason ?? "取樣次數不足"}`);
      else if (s.tag !== "MULTI_SAMPLE") reasons.push(`取樣級別不明（sampling.tag=${JSON.stringify(s.tag)}）：無法證明多取樣。`);
      if (!Number.isInteger(s.repeatsRequested) || s.repeatsRequested < min) reasons.push(`每案取樣次數 ${s.repeatsRequested ?? "?"} 非有效整數或小於下限 ${min}。`);
      if (Array.isArray(s.singleSampleCases) && s.singleSampleCases.length) reasons.push(`部分案例取樣不足（<${min}）：${s.singleSampleCases.join(",")}。`);
      if (Array.isArray(s.caseFilter) && s.caseFilter.length) reasons.push(`子集取樣（caseFilter=${s.caseFilter.join(",")}）：不得作為全案例集鎖版或 A/B 依據。`);
      if (!Array.isArray(doc.results) || doc.results.length === 0) reasons.push("缺少逐案結果，無法驗證合格樣本。");
      for (const r of Array.isArray(doc.results) ? doc.results : []) {
        if (!Number.isInteger(r.attempts) || r.attempts < min) reasons.push(`案例 ${r.caseId} 取樣次數 ${r.attempts ?? "?"} 非有效整數或小於 ${min}。`);
        if (!Number.isInteger(r.validRuns) || r.validRuns < Math.max(MIN, min))
          reasons.push(`案例 ${r.caseId} 僅有 ${r.validRuns ?? "?"} 次契約合格輸出；至少需要 ${Math.max(MIN, min)} 次。`);
        if (Number.isInteger(r.validRuns) && Number.isInteger(r.attempts) && r.validRuns > r.attempts)
          reasons.push(`案例 ${r.caseId} 的合格次數超過實際取樣次數。`);
      }
    }
    verdicts.push({ evidence: file, verdict: reasons.length ? "REJECT" : "PASS", samplingTag: s?.tag ?? null, repeats: s?.repeatsRequested ?? null, reasons });
  }
}

const rejected = verdicts.filter(v => v.verdict === "REJECT");
if (wantJson) {
  console.log(JSON.stringify({ minRepeatsRequired: MIN, verdicts, overall: rejected.length ? "REJECT" : "PASS" }, null, 1));
} else {
  for (const v of verdicts) {
    if (!quiet || v.verdict === "REJECT") console.log(`${v.verdict === "PASS" ? "PASS" : "REJECT"}  ${v.evidence}${v.samplingTag ? `（sampling.tag=${v.samplingTag}, repeats=${v.repeats}）` : ""}`);
    for (const r of v.reasons) console.log(`      - ${r}`);
  }
}
if (rejected.length) {
  console.error(`\n拒收：${rejected.length}/${verdicts.length} 份證據不合格。`
    + `\n多取樣要求：每案 >=${MIN} 次獨立取樣（多數決命中＋跨 run 集合一致性），單次抽樣結果標 SINGLE_SAMPLE，`
    + `\n不得作為 prompt 規格鎖版或 A/B 決策證據（STABILITY_AGNES_5x5.md；PLAN v8.1 §2/§7）。`
    + `\n重新產生合格證據：bun run.mjs --provider <gemini|nvidia|agnes> --task analysis --repeats ${MIN}（或以上）。`);
  process.exit(1);
}
process.exit(0);
