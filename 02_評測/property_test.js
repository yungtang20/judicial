// property_test.js — question_engine 屬性測試（fast-check）
// 對應已修 Bug：8af10b36（離線訪談問句不完整）。
// 不變量：任意狀態指派下，每個非正向的必要/加選要件與未滿足群組的候選元件，
// 必須被至少一題綁定（bound_element / bound_elements / 群組綁定）涵蓋；
// 且輸出依 (stage, priority) 非遞減排序。
'use strict';

const fc = require('fast-check');
const { generateQuestions, loadChapters } = require('../01_規則/question_engine.js');

const chapters = loadChapters();
const chapterIds = Object.keys(chapters);

const STATUSES = ['符合', '推論符合', '不符合', '資料不足'];
const IDENTITIES = ['被害人', '被告', '證人'];

function normalizeStatus(state) {
  if (!state) return '資料不足';
  if (state.status === '推論符合' && (!state.source_raw || state.source_raw.length === 0)) return '資料不足';
  return state.status || '資料不足';
}
function isPositive(stateMap, eid) {
  const s = normalizeStatus(stateMap[eid]);
  return s === '符合' || s === '推論符合';
}

function requiredCoverage(charges, stateMap) {
  const required = new Set();
  for (const charge of charges.charges) {
    for (const eid of charge.requires_elements || []) {
      if (!isPositive(stateMap, eid)) required.add(eid);
    }
    for (const candidates of Object.values(charge.requires_one_of || {})) {
      if (!candidates.some(eid => isPositive(stateMap, eid))) {
        candidates.forEach(eid => required.add(eid));
      }
    }
    const extras = [...(charge.requires_all_optional || []), ...(charge.requires_any_result || [])];
    for (const eid of extras) {
      if (!isPositive(stateMap, eid)) required.add(eid);
    }
  }
  return required;
}

function actualCoverage(output, charges) {
  const covered = new Set();
  const chargesById = new Map(charges.charges.map(c => [c.id, c]));
  for (const q of output) {
    if (q.bound_element) covered.add(q.bound_element);
    for (const eid of q.bound_elements || []) covered.add(eid);
    if (q.bound_group && q.bound_charge) {
      const charge = chargesById.get(q.bound_charge);
      const group = charge?.requires_one_of?.[q.bound_group] || [];
      group.forEach(eid => covered.add(eid));
    }
  }
  return covered;
}

const caseGen = fc.constantFrom(...chapterIds).chain(chapterId => {
  const chapter = chapters[chapterId];
  const elementIds = chapter.elements.elements.map(e => e.id);
  const entryGen = fc.record({
    status: fc.constantFrom(...STATUSES),
    source_raw: fc.array(fc.constant('來源'), { maxLength: 1 }),
  });
  return fc.array(entryGen, { minLength: elementIds.length, maxLength: elementIds.length })
    .chain(statuses => fc.constantFrom(...IDENTITIES).map(identity => {
      const stateMap = {};
      elementIds.forEach((eid, i) => { stateMap[eid] = statuses[i]; });
      return { chapterId, stateMap, identity };
    }));
});

let failures = 0;
try {
  fc.assert(fc.property(caseGen, ({ chapterId, stateMap, identity }) => {
    const chapter = chapters[chapterId];
    const output = generateQuestions(chapterId, stateMap, chapter.charges, chapter.elements, identity);
    const required = requiredCoverage(chapter.charges, stateMap);
    const covered = actualCoverage(output, chapter.charges);
    for (const eid of required) {
      if (!covered.has(eid)) {
        throw new Error(`未涵蓋元件 ${eid}（chapter=${chapterId}, identity=${identity}）`);
      }
    }
    const stageOrder = { A: 0, E: 1, B: 2, C: 3 };
    for (let i = 1; i < output.length; i++) {
      const prev = output[i - 1], curr = output[i];
      const cmp = (stageOrder[prev.stage] - stageOrder[curr.stage]) || ((prev.priority || 5) - (curr.priority || 5));
      if (cmp > 0) throw new Error(`輸出未排序：${prev.stage}/${prev.text} 應在 ${curr.stage}/${curr.text} 之後`);
    }
    return true;
  }), { numRuns: 300 });
  console.log('[SUMMARY] PASS property_test: coverage completeness + ordering (300 runs)');
} catch (err) {
  failures++;
  console.log('[SUMMARY] FAIL property_test:', err.message.split('\n').slice(0, 12).join('\n'));
}
process.exit(failures ? 1 : 0);
