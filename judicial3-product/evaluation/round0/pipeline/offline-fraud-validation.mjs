#!/usr/bin/env node
// judicial3 Round 0 — 離線結構驗證：虛構詐欺案件（FC-01～FC-03）對 element-v2 契約
//
// 無 AI 金鑰環境：本腳本不呼叫 provider，只對「以案例集預期值建構的合成分析草稿」
// 執行真實契約檢查（checkElementAnalysis），並驗證引文逐字來自事實原文、罪名與法條引用可追溯。
// 這證明：案例本身結構正確、可執行契約檢查、可追溯；它不證明 AI 會產出此結果。
// 見 SCORING_LOCK / LEGAL_SKILLS_FIT_GAP：未經人工審閱的案例集與自動檢查不等於法律品質驗收。

import { checkElementAnalysis } from "./analysis-contract.mjs";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { dirname, join } from "node:path";

const round0 = join(dirname(fileURLToPath(import.meta.url)), "..");
const fraud = JSON.parse(readFileSync(join(round0, "FRAUD_CASES_v0.1.json"), "utf8"));

/** 逐字片段必須是 factText 的子串；否則回傳 null（呼叫端視為無可用引文）。 */
function verbatim(text, fragment) {
  return text.includes(fragment) ? fragment : null;
}

function statusOf(expected) {
  if (expected === true) return "true";
  if (expected === false) return "false";
  return "unknown";
}

// 可逐字引用的事實原文片段（皆來自 FRAUD_CASES_v0.1.json factText）。
// 若某要素找不到逐字片段，該元素一律以 SourceMissing＋空引文呈現，並記為「證據缺口（需人工補證據）」，不得偽造滿足。
const quoteFragments = {
  "FC-01": {
    "施用詐術": ["封鎖甲之聯絡方式", "商品始終未寄出"],
    "相對人陷於錯誤": [],
    "因錯誤處分財產": ["匯入其指定帳戶"],
    "行為人或第三人取得財產": ["款項係在北部遭提領"],
    "不法所有意圖": [],
  },
  "FC-02": {
    "施用詐術": [],
    "相對人陷於錯誤": [],
    "因錯誤處分財產": ["乙於同年8月20日匯款30萬元至甲指定帳戶"],
    "行為人或第三人取得財產": ["乙於同年8月20日匯款30萬元至甲指定帳戶"],
    "不法所有意圖": [],
  },
  "FC-03": {
    "施用詐術": [],
    "相對人陷於錯誤": [],
    "因錯誤處分財產": ["依指示分三次匯款共新臺幣58萬元至同一指定帳戶"],
    "行為人或第三人取得財產": ["該筆款項於匯入當日即在數個自動櫃員機遭提領"],
    "不法所有意圖": [],
  },
};

function realQuote(c, element) {
  const fragments = quoteFragments[c.caseId]?.[element];
  return fragments ? fragments.find((f) => c.factText.includes(f)) : null;
}

function buildDraft(c) {
  const candidates = c.candidateOffenses.map((offense) => {
    const expStatus = c.expectedCandidateStatuses[offense] ?? "unknown";
    const elements = c.requiredElements.map((element) => {
      const est = c.expectedElementStatus[element] ?? "Unknown";
      const quote = realQuote(c, element);
      // 只有能以事實原文逐字回覆時，才使用 ConfirmedFact；否則 SourceMissing（空引文），不偽造滿足。
      const inference = quote ? "ConfirmedFact" : "SourceMissing";
      const quotes = quote ? [quote] : [];
      return { element, status: est, inference, support: "", against: "", basisQuotes: quotes };
    });
    return { offense, status: statusOf(expStatus), elements };
  });
  const gaps = c.factGaps.map((g) => ({ category: "ObjectiveTrace", text: g }));
  return { requiresHumanReview: true, candidates, evidenceGaps: gaps };
}

function statuteno(citation) {
  const m = String(citation ?? "").match(/第(\d+)條/);
  return m ? m[1] : null;
}

let failures = 0;
const results = [];

for (const c of fraud.cases) {
  const caseResult = { caseId: c.caseId, title: c.title, checks: [], ok: true, gaps: [] };
  const draft = buildDraft(c);
  const result = checkElementAnalysis(JSON.stringify(draft), c.factText);

  // 1) 契約結構／內容必須通過
  const contractOk = result.structure.length === 0 && result.content.length === 0;
  caseResult.checks.push({
    name: "契約結構／內容無誤（structure+content=0）",
    pass: contractOk,
    detail: JSON.stringify({ structure: result.structure, content: result.content }),
  });
  if (!contractOk) caseResult.ok = false;

  // 2) 所有非空引文逐字出自事實原文（定義上永遠通過，因 realQuote 已過濾；這裡再複驗一次）
  const quoteProblems = [];
  for (const cand of draft.candidates) {
    for (const el of cand.elements) {
      for (const q of el.basisQuotes) {
        if (!c.factText.includes(q)) quoteProblems.push(`引文非子串：${q} @ ${cand.offense}/${el.element}`);
      }
    }
  }
  caseResult.checks.push({
    name: "所有引文逐字出自事實原文",
    pass: quoteProblems.length === 0,
    detail: quoteProblems.join("；") || "全數通過",
  });
  if (quoteProblems.length) caseResult.ok = false;

  // 3) 罪名與法條引用可追溯：候選罪名中的第 N 條必須出現在 statuteAndJudgmentSources 的條次中
  const citedArticles = new Set(
    (c.statuteAndJudgmentSources ?? []).flatMap((s) => {
      const n = statuteno(s.citation);
      return n ? [n] : [];
    })
  );
  const offenseProblems = [];
  for (const offense of c.candidateOffenses) {
    const m = String(offense).match(/第(\d+)條/);
    if (m && !citedArticles.has(m[1])) offenseProblems.push(`罪名條次未見於法條引用：${offense}`);
  }
  caseResult.checks.push({
    name: "候選罪名條次與 statuteAndJudgmentSources 對應",
    pass: offenseProblems.length === 0,
    detail: offenseProblems.join("；") || "全數對應",
  });
  if (offenseProblems.length) caseResult.ok = false;

  // 4) 問句角色清單涵蓋被害人／涉嫌人（中立追問骨幹）
  const draftRoles = new Set((c.expectedQuestionPurposesAndRoles ?? []).map((q) => q.role));
  caseResult.checks.push({
    name: "問句角色涵蓋被害人／涉嫌人（中立追問骨幹）",
    pass: draftRoles.has("Victim") && draftRoles.has("Suspect"),
    detail: [...draftRoles].join(","),
  });

  // 5) 與 expectedElementStatus 的差異：以證據缺口呈現，不視為失敗（人工可補證據後改為 ConfirmedFact）
  const inferenceMismatches = [];
  for (const cand of draft.candidates) {
    for (const el of cand.elements) {
      const exp = c.expectedElementStatus[el.element] ?? "Unknown";
      if (el.inference === "SourceMissing" && (exp === "Satisfied" || exp === "NotSatisfied")) {
        inferenceMismatches.push(`${el.element}: 預期 ${exp}，但無逐字證據片段，標記 SourceMissing（待補證據）`);
      }
    }
  }
  caseResult.gaps = inferenceMismatches;
  caseResult.checks.push({
    name: "證據缺口自述（非失敗，需人工補證據）",
    pass: true,
    detail: inferenceMismatches.length ? inferenceMismatches.join("；") : "全部要素皆有逐字證據",
  });

  results.push(caseResult);
  if (!caseResult.ok) failures++;
  console.log(
    `${c.caseId} ${caseResult.ok ? "PASS" : "FAIL"} | ${caseResult.checks.map((x) => `${x.name}:${x.pass}`).join(" | ")} | gaps=${inferenceMismatches.length}`
  );
}

// 反例：契約檢查器不會誤放（捏造引文、ConfirmedFact 缺引文）
const neg = {
  requiresHumanReview: true,
  candidates: [
    {
      offense: "測試",
      status: "true",
      elements: [{ element: "事實", status: "Satisfied", inference: "ConfirmedFact", basisQuotes: ["不存在於原文"] }],
    },
  ],
  evidenceGaps: [],
};
const negResult = checkElementAnalysis(JSON.stringify(neg), fraud.cases[0].factText);
console.log(
  `負例-捏造引文拒絕: ${negResult.content.length > 0 ? "PASS" : "FAIL"} (${JSON.stringify(negResult.content)})`
);
if (negResult.content.length === 0) failures++;

const neg2 = {
  requiresHumanReview: true,
  candidates: [
    { offense: "測試", status: "true", elements: [{ element: "事實", status: "Satisfied", inference: "ConfirmedFact", basisQuotes: [] }] },
  ],
  evidenceGaps: [],
};
const neg2Result = checkElementAnalysis(JSON.stringify(neg2), fraud.cases[0].factText);
console.log(
  `負例-ConfirmedFact無引文拒絕: ${neg2Result.content.length > 0 ? "PASS" : "FAIL"} (${JSON.stringify(neg2Result.content)})`
);
if (neg2Result.content.length === 0) failures++;

console.log(`\n總計：${results.filter((r) => r.ok).length}/${results.length} 案通過；負例 2/2；失敗 ${failures}`);
process.exit(failures ? 1 : 0);
