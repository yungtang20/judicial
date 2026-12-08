// 瀏覽器與 Node 必須由同一引擎產生相同的規則及問句結果。
const assert = require('assert/strict');
const fs = require('fs');
const path = require('path');
const vm = require('vm');

const ROOT = path.resolve(__dirname, '..');
const CHAPTERS_ROOT = path.join(ROOT, '00_資料', '罪章');
const CASES_DIR = path.join(__dirname, 'cases');
const chapterByPrefix = {
  '221': 'criminal_221', CP: 'criminal_computer', DF: 'criminal_defame', DR2: 'criminal_drugs',
  FG: 'criminal_forgery', FR: 'criminal_fraud', GB: 'criminal_gambling', HD: 'criminal_harm_dv',
  IN: 'criminal_intimidation', OB: 'criminal_obscenity', PD: 'criminal_public_danger',
  RB: 'criminal_robbery', SH2: 'criminal_sexual_harassment', TE: 'criminal_theft_embezzle', TR: 'criminal_traffic',
};

function readJson(file) {
  return JSON.parse(fs.readFileSync(file, 'utf8'));
}

function loadBrowserScript(context, relativePath) {
  const source = fs.readFileSync(path.join(ROOT, relativePath), 'utf8');
  vm.runInContext(source, context, { filename: relativePath });
}

const context = {
  window: {},
  document: {
    getElementById() { return { addEventListener() {}, style: {} }; },
    addEventListener() {},
  },
  navigator: {},
  alert() {},
  fetch: () => new Promise(() => {}),
  console,
};
context.window = context;
vm.createContext(context);
loadBrowserScript(context, '01_規則/question_library.js');
loadBrowserScript(context, '01_規則/rule_engine.js');
loadBrowserScript(context, '01_規則/question_engine.js');
loadBrowserScript(context, '02_網站/app.js');

const nodeRules = require('../01_規則/rule_engine.js');
const nodeQuestions = require('../01_規則/question_engine.js');
let cases = 0;
for (const file of fs.readdirSync(CASES_DIR).filter(name => /^TC-.*\.json$/.test(name)).sort()) {
  const testCase = readJson(path.join(CASES_DIR, file));
  const prefix = testCase.case_id.match(/^TC-([A-Z0-9]+)-/)?.[1];
  const chapterId = chapterByPrefix[prefix];
  assert.ok(chapterId, `${testCase.case_id}: unknown chapter prefix`);
  const chapterDir = path.join(CHAPTERS_ROOT, chapterId);
  const chapter = {
    elements: readJson(path.join(chapterDir, 'elements.json')),
    charges: readJson(path.join(chapterDir, 'charges.json')),
    exclusions: readJson(path.join(chapterDir, 'exclusions.json')),
  };

  const expectedRules = nodeRules.run(chapterDir, testCase.state_map).s14_output;
  const actualRules = JSON.parse(JSON.stringify(
    context.__ruleEngineRunFromState(chapterId, chapter, testCase.state_map)));
  assert.deepEqual(actualRules, expectedRules, `${testCase.case_id}: browser rule output differs`);

  for (const identity of ['被害人', '被告', '證人', '關係人']) {
    const expectedQuestions = nodeQuestions.generateQuestions(
      chapterId, testCase.state_map, chapter.charges, chapter.elements, identity);
    const actualQuestions = JSON.parse(JSON.stringify(
      context.__questionEngineRunFromState(chapterId, chapter, testCase.state_map, identity)));
    assert.deepEqual(actualQuestions, expectedQuestions, `${testCase.case_id}: browser questions differ for ${identity}`);
  }
  cases += 1;
}

assert.equal(cases, 21, 'the complete synthetic rule-case set must run');
console.log(`[SUMMARY] PASS — ${cases} cases produce identical browser and Node rule/question outputs`);
