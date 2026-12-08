// question_test.js — S-11 實際問句輸出回歸測試

const assert = require('node:assert/strict');
const { loadChapters, generateQuestions } = require('../01_規則/question_engine.js');

const roles = ['被害人', '被告', '證人', '關係人'];
const chapters = loadChapters();
let questionCount = 0;
let fallbackCount = 0;

for (const [chapterId, chapter] of Object.entries(chapters)) {
  const elementIds = new Set(chapter.elements.elements.map(element => element.id));

  for (const role of roles) {
    const questions = generateQuestions(chapterId, {}, chapter.charges, chapter.elements, role);
    assert.ok(questions.length > 0, `${chapterId}／${role}：未產生問句`);

    const fallbackTexts = new Set();
    for (const question of questions) {
      questionCount++;
      assert.ok(question.text?.trim(), `${chapterId}／${role}：空白問句`);
      assert.doesNotMatch(question.text, /LLM|待\s*LLM|針對元件|針對群組/,
        `${chapterId}／${role}：仍有占位文字：${question.text}`);
      assert.notEqual(question.generated_by, 'llm', `${chapterId}／${role}：仍標記待 LLM 生成`);
      assert.ok(question.identity_sensitive.includes(role),
        `${chapterId}／${role}：問句身分不相符`);

      if (question.generated_by !== 'rule_fallback') continue;
      fallbackCount++;
      assert.equal(question.neutral, true, `${chapterId}／${role}：通用問句未標記中性`);
      assert.ok(question.bound_elements.length > 0, `${chapterId}／${role}：通用問句未綁定缺口`);
      for (const elementId of question.bound_elements) {
        assert.ok(elementIds.has(elementId), `${chapterId}／${role}：綁定不存在元件 ${elementId}`);
      }
      assert.ok(!fallbackTexts.has(question.text), `${chapterId}／${role}：通用問句重複：${question.text}`);
      fallbackTexts.add(question.text);
    }
  }
}

const theft = chapters.criminal_theft_embezzle;
const theftQuestions = generateQuestions(
  'criminal_theft_embezzle', {}, theft.charges, theft.elements, '被害人'
);
const coveredElements = new Set(theftQuestions.flatMap(question => question.bound_elements || []));
for (const elementId of ['E-TE-005', 'E-TE-007', 'E-TE-008', 'E-TE-010', 'E-TE-015']) {
  assert.ok(coveredElements.has(elementId), `竊盜侵占空白案例：缺口 ${elementId} 沒有可追蹤問句`);
}

const sexualOffense = chapters.criminal_221;
const groupQuestions = generateQuestions(
  'criminal_221', {}, sexualOffense.charges, sexualOffense.elements, '被害人'
);
const groupCoveredElements = new Set(groupQuestions.flatMap(question => question.bound_elements || []));
for (const elementId of ['E-221-002', 'E-221-003', 'E-221-004']) {
  assert.ok(groupCoveredElements.has(elementId), `群組專用問句：候選元件 ${elementId} 沒有可追蹤綁定`);
}

console.log(`[SUMMARY] PASS — ${Object.keys(chapters).length} chapters, ${roles.length} roles, ${questionCount} questions, ${fallbackCount} offline fallbacks`);
