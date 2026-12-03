'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');

// Behavior equivalence for the two P0 modernizations in app.js:
//   line 136 : [...currentCases].sort(...)  -> currentCases.toSorted(...)
//   line 1012: manual forEach grouping    -> Object.groupBy(...)
// Verified against fictitious case data only; no DOM/IPC side effects.

test('toSorted matches copy-then-sort and does not mutate source (fictitious cases)', () => {
  const cases = [
    { caseId: 'C-001', name: '虛構詐欺案 A', updatedAt: '2026-10-01T09:00:00Z', stage: 'Created' },
    { caseId: 'C-002', name: '虛構竊盜案 B', updatedAt: '2026-11-15T14:30:00Z', stage: 'Accepted' },
    { caseId: 'C-003', name: '虛構毒品案 C', updatedAt: '2026-11-15T08:00:00Z', stage: 'Solved' },
    { caseId: 'C-004', name: '虛構傷害案 D', updatedAt: '2026-09-20T00:00:00Z', stage: 'Transferred' },
    { caseId: 'C-005', name: '虛構詐欺案 E', updatedAt: '2026-11-17T00:00:00Z', stage: 'Created' },
  ];

  const copyThenSort = [...cases].sort((a, b) => new Date(b.updatedAt) - new Date(a.updatedAt));
  const toSorted = cases.toSorted((a, b) => new Date(b.updatedAt) - new Date(a.updatedAt));

  assert.strictEqual(copyThenSort.length, toSorted.length);
  for (let i = 0; i < copyThenSort.length; i++) {
    assert.strictEqual(copyThenSort[i].caseId, toSorted[i].caseId);
  }
  // Source array must not be mutated by toSorted.
  assert.strictEqual(cases[0].caseId, 'C-001');
  assert.strictEqual(cases.length, 5);
});

test('Object.groupBy matches manual forEach grouping (fictitious answers)', () => {
  const answers = [
    { questionId: 'Q-10', text: '虛構回答一', recordedAt: '2026-11-01T00:00:00Z' },
    { questionId: 'Q-20', text: '虛構回答二', recordedAt: '2026-11-01T00:00:01Z' },
    { questionId: 'Q-10', text: '虛構回答三', recordedAt: '2026-11-01T00:00:02Z' },
    { questionId: 'Q-30', text: '虛構回答四', recordedAt: '2026-11-01T00:00:03Z' },
    { questionId: 'Q-20', text: '虛構回答五', recordedAt: '2026-11-01T00:00:04Z' },
  ];

  const manual = {};
  answers.forEach(a => { (manual[a.questionId] ||= []).push(a); });
  const grouped = Object.groupBy(answers, a => a.questionId);

  const keys = new Set([...Object.keys(manual), ...Object.keys(grouped)]);
  assert.strictEqual(Object.getPrototypeOf(grouped), null);
  for (const k of keys) {
    const a = (manual[k] || []).map(x => x.text);
    const b = (grouped[k] || []).map(x => x.text);
    assert.strictEqual(a.length, b.length);
    assert.deepStrictEqual(a, b);
  }
});

test('index.html keeps all tab panels as siblings and balanced div tags', () => {
  const fs = require('node:fs');
  const path = require('node:path');
  const html = fs.readFileSync(path.join(__dirname, '../src/Judicial3.Desktop/ui/index.html'), 'utf8');
  const panels = ['tab-panel-case-data', 'tab-panel-legal-analysis', 'tab-panel-interview',
    'tab-panel-brief', 'tab-panel-photos', 'tab-panel-system-settings'];
  const depths = new Map();
  let depth = 0;
  for (const match of html.matchAll(/<\/?div\b[^>]*>/g)) {
    const tag = match[0];
    if (tag.startsWith('</')) {
      depth--;
      assert.ok(depth >= 0, 'index.html 出現多餘的 </div>');
      continue;
    }
    depth++;
    for (const id of panels) {
      if (tag.includes(`id="${id}"`)) depths.set(id, depth);
    }
  }
  assert.strictEqual(depth, 0, 'index.html 有未關閉的 <div>');
  const expected = depths.get('tab-panel-case-data');
  for (const id of panels) {
    assert.strictEqual(depths.get(id), expected, `${id} 必須與其他頁籤同層，目前深度 ${depths.get(id)}`);
  }
});

test('every UI call has a WebMessageTrustBoundary contract', () => {
  const fs = require('node:fs');
  const path = require('node:path');
  const js = fs.readFileSync(path.join(__dirname, '../src/Judicial3.Desktop/ui/app.js'), 'utf8');
  const cs = fs.readFileSync(path.join(__dirname, '../src/Judicial3.Application/WebMessageTrustBoundary.cs'), 'utf8');
  const calls = [...js.matchAll(/call\(\s*'([^']+)'/g)].map(m => m[1]);
  const contracts = new Set([...cs.matchAll(/\["([a-z][a-z0-9_.-]+)"\]\s*=\s*new\(/g)].map(m => m[1]));
  const missing = [...new Set(calls)].filter(c => !contracts.has(c)).sort();
  assert.deepStrictEqual(missing, [], `信任邊界缺少命令契約：${missing.join('、')}`);
});
