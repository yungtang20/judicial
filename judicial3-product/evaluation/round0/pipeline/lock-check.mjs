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

    const s = doc.sampling;
    if (!s) {
      reasons.push("缺少 sampling 區塊：此證據來自多取樣管線之前的單次抽樣 run（SINGLE_SAMPLE），不得作為鎖版或 A/B 決策依據。");
    } else {
      const min = Number(s.minRepeatsRequired ?? MIN);
      if (s.tag === "SINGLE_SAMPLE") reasons.push(`證據自標 SINGLE_SAMPLE：${s.rejectionReason ?? "取樣次數不足"}`);
      else if (s.tag !== "MULTI_SAMPLE") reasons.push(`取樣級別不明（sampling.tag=${JSON.stringify(s.tag)}）：無法證明多取樣。`);
      if (Number(s.repeatsRequested ?? 0) < Math.max(MIN, min)) reasons.push(`每案取樣次數 ${s.repeatsRequested ?? "?"} < 下限 ${Math.max(MIN, min)}。`);
      if (Array.isArray(s.singleSampleCases) && s.singleSampleCases.length) reasons.push(`部分案例取樣不足（<${min}）：${s.singleSampleCases.join(",")}。`);
      if (Array.isArray(s.caseFilter) && s.caseFilter.length) reasons.push(`子集取樣（caseFilter=${s.caseFilter.join(",")}）：不得作為全案例集鎖版或 A/B 依據。`);
      for (const r of doc.results ?? []) {
        if (Number(r.attempts ?? 0) < Math.max(MIN, min)) reasons.push(`案例 ${r.caseId} 僅取樣 ${r.attempts ?? 0} 次 < ${Math.max(MIN, min)}。`);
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
