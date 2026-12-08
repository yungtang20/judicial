// question_engine.js
// 混合問句方案（C）：引擎依缺口產生專用或離線通用問句
// 專用問句優先查 question_library；其餘缺口依元件種類補上中性開放問句

(function () {
'use strict';

const isNodeRuntime = typeof module !== 'undefined' && module.exports && typeof require === 'function';
const fs = isNodeRuntime ? require('fs') : null;
const path = isNodeRuntime ? require('path') : null;
const QLIB = isNodeRuntime ? require('./question_library.js') : window.QuestionLibrary;

function loadChapters() {
  const chapterDirs = fs.readdirSync(path.join(__dirname, '..', '00_資料', '罪章'))
    .filter(d => fs.statSync(path.join(__dirname, '..', '00_資料', '罪章', d)).isDirectory());
  const out = {};
  for (const d of chapterDirs) {
    const dir = path.join(__dirname, '..', '00_資料', '罪章', d);
    out[d] = {
      elements: JSON.parse(fs.readFileSync(path.join(dir, 'elements.json'), 'utf-8')),
      charges: JSON.parse(fs.readFileSync(path.join(dir, 'charges.json'), 'utf-8')),
      exclusions: JSON.parse(fs.readFileSync(path.join(dir, 'exclusions.json'), 'utf-8')),
    };
  }
  return out;
}

function normalizeStatus(state) {
  if (!state) return '資料不足';
  if (state.status === '推論符合' && (!state.source_raw || state.source_raw.length === 0)) return '資料不足';
  return state.status || '資料不足';
}
function isPositive(st) { return st === '符合' || st === '推論符合'; }

// 依 question_library 查表：給定 chapter_id / charge_id / element_id，回傳問句
function lookupQuestions(chapterId, chargeId, elementId) {
  const ch = QLIB.chapters[chapterId];
  if (!ch) return [];
  const charge = ch[chargeId];
  if (!charge) return [];
  const questions = charge.element_questions?.[elementId] || [];
  return questions;
}

const FALLBACK_QUESTIONS = {
  行為: {
    被告: '請你按時間順序說明你當時做了什麼，為什麼這樣做。',
    default: '請你按時間順序說明對方當時做了什麼，你還記得哪些細節。',
  },
  客體: '這件事涉及哪些人、物品或資料？當時分別由誰使用或保管？',
  結果: '事情發生後，現場、物品或相關人員出現了什麼變化？請你描述。',
  主觀: {
    被告: '你當時怎麼理解發生的事情？原本打算怎麼做？',
    default: '依你當時看到或聽到的內容，對方說了什麼、做了什麼？請你描述。',
  },
  狀態: '事情發生時，現場有哪些人、物品或特殊情況？請你描述。',
  形態: '事情後來如何結束？哪些部分完成了，哪些沒有？',
  其他: '關於這段經過，還有哪些具體細節可以補充？',
};

function fallbackQuestion(elementType, inquiredIdentity) {
  const template = FALLBACK_QUESTIONS[elementType] || FALLBACK_QUESTIONS.其他;
  if (typeof template === 'string') return template;
  return template[inquiredIdentity] || template.default;
}

function lookupGroupQuestions(chapterId, chargeId, groupId) {
  return QLIB.chapters[chapterId]?.[chargeId]?.group_questions?.[groupId] || [];
}

// 依缺口產生問句；沒有專用模板時，以元件種類產生離線中性問句。
function generateQuestions(chapterId, stateMap, charges, elements, inquiredIdentity = '被害人') {
  const out = [];
  const seen = new Set(); // 去重（v15 第九節 14）
  const elementsById = new Map(elements.elements.map(element => [element.id, element]));
  const fallbackGaps = new Map();

  function appendCurated(questions, binding) {
    let usable = false;
    for (const q of questions) {
      if (!q.identity_sensitive.includes(inquiredIdentity)) continue;
      const key = `B:${q.text}`;
      if (seen.has(key)) {
        usable = true;
        continue;
      }
      seen.add(key);
      out.push({ ...q, generated_by: 'rule_library', ...binding });
      usable = true;
    }
    return usable;
  }

  function collectFallback(elementId, chargeId, groupId) {
    const elementType = elementsById.get(elementId).type || '其他';
    if (!fallbackGaps.has(elementType)) {
      fallbackGaps.set(elementType, { elementIds: new Set(), chargeIds: new Set(), groupIds: new Set() });
    }
    const gap = fallbackGaps.get(elementType);
    gap.elementIds.add(elementId);
    gap.chargeIds.add(chargeId);
    if (groupId) gap.groupIds.add(groupId);
  }

  // 通用 A 自由陳述段
  for (const q of QLIB.common.free_statement) {
    if (!q.identity_sensitive.includes(inquiredIdentity)) continue;
    const key = `A:${q.text}`;
    if (seen.has(key)) continue;
    seen.add(key);
    out.push({ ...q, generated_by: 'rule_library', bound_element: null });
  }

  // 通用 E 證據保全段
  for (const q of QLIB.common.evidence_preservation) {
    if (!q.identity_sensitive.includes(inquiredIdentity)) continue;
    const key = `E:${q.text}`;
    if (seen.has(key)) continue;
    seen.add(key);
    out.push({ ...q, generated_by: 'rule_library', bound_element: null });
  }

  // 缺口聚焦段（B）：專用問句優先，未涵蓋的缺口再離線生成。
  const processedElements = new Set();
  const processedGroups = new Set();
  for (const charge of charges.charges) {
    const chargeId = charge.id;

    for (const eid of (charge.requires_elements || [])) {
      if (processedElements.has(eid)) continue;
      processedElements.add(eid);
      if (isPositive(normalizeStatus(stateMap[eid]))) continue;
      const covered = appendCurated(lookupQuestions(chapterId, chargeId, eid), {
        bound_element: eid, bound_charge: chargeId,
      });
      if (!covered) collectFallback(eid, chargeId);
    }

    for (const [groupId, candidates] of Object.entries(charge.requires_one_of || {})) {
      const anyPositive = candidates.some(eid => isPositive(normalizeStatus(stateMap[eid])));
      if (anyPositive || processedGroups.has(groupId)) continue;
      processedGroups.add(groupId);
      const groupCovered = appendCurated(lookupGroupQuestions(chapterId, chargeId, groupId), {
        bound_element: null, bound_elements: [...candidates].sort(),
        bound_charge: chargeId, bound_group: groupId,
      });
      for (const eid of candidates) {
        const covered = appendCurated(lookupQuestions(chapterId, chargeId, eid), {
          bound_element: eid, bound_charge: chargeId, bound_group: groupId,
        });
        if (!covered && !groupCovered) collectFallback(eid, chargeId, groupId);
      }
    }

    const extras = [
      ...(charge.requires_all_optional || []),
      ...(charge.requires_any_result || []),
    ];
    for (const eid of extras) {
      if (isPositive(normalizeStatus(stateMap[eid]))) continue;
      const covered = appendCurated(lookupQuestions(chapterId, chargeId, eid), {
        bound_element: eid, bound_charge: chargeId,
      });
      if (!covered) collectFallback(eid, chargeId);
    }
  }

  for (const [elementType, gap] of fallbackGaps) {
    const question = {
      stage: 'B', priority: elementType === '主觀' ? 4 : 5, type: '開放',
      text: fallbackQuestion(elementType, inquiredIdentity),
      generated_by: 'rule_fallback',
      bound_element: null,
      bound_elements: [...gap.elementIds].sort(),
      bound_charges: [...gap.chargeIds].sort(),
      identity_sensitive: [inquiredIdentity], neutral: true,
    };
    if (gap.groupIds.size > 0) question.bound_groups = [...gap.groupIds].sort();
    out.push(question);
  }

  // C 結尾開放段
  for (const q of QLIB.common.open_ending) {
    if (!q.identity_sensitive.includes(inquiredIdentity)) continue;
    const key = `C:${q.text}`;
    if (seen.has(key)) continue;
    seen.add(key);
    out.push({ ...q, generated_by: 'rule_library', bound_element: null });
  }

  out.sort((a, b) => {
    const stageOrder = { A: 0, E: 1, B: 2, C: 3 };
    if (stageOrder[a.stage] !== stageOrder[b.stage]) return stageOrder[a.stage] - stageOrder[b.stage];
    return (a.priority || 5) - (b.priority || 5);
  });

  return out;
}

const QuestionEngine = { generateQuestions, lookupQuestions, loadChapters };
if (isNodeRuntime) module.exports = QuestionEngine;
if (typeof window !== 'undefined') window.QuestionEngine = QuestionEngine;

// CLI: node question_engine.js <chapter_id> <state_map.json> [identity]
if (isNodeRuntime && require.main === module) {
  const [chapterId, stateFile, identity] = process.argv.slice(2);
  if (!chapterId || !stateFile) {
    console.error('Usage: node question_engine.js <chapter_id> <state_map.json> [identity]');
    process.exit(1);
  }
  const chapters = loadChapters();
  if (!chapters[chapterId]) {
    console.error(`Chapter not found: ${chapterId}`);
    process.exit(1);
  }
  const stateMap = JSON.parse(fs.readFileSync(stateFile, 'utf-8'));
  const questions = generateQuestions(
    chapterId, stateMap,
    chapters[chapterId].charges,
    chapters[chapterId].elements,
    identity || '被害人'
  );
  console.log(JSON.stringify({ s11_output: { spec_version: 'v15', chapter_id: chapterId, questions } }, null, 2));
}
})();
