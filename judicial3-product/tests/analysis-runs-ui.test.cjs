'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const app = fs.readFileSync(path.join(__dirname, '../src/Judicial3.Desktop/ui/app.js'), 'utf8');

function fixture(run) {
  const container = { children: [], replaceChildren() { this.children = []; }, append(x) { this.children.push(x); } };
  const context = vm.createContext({ console, setTimeout, clearTimeout, crypto: {},
    document: { getElementById: () => container, addEventListener() {},
      createElement: () => ({ textContent: '', style: {}, children: [], append(x) { this.children.push(x); } }) },
    window: { addEventListener() {}, chrome: { webview: { addEventListener() {} } } }, run });
  vm.runInContext(app, context);
  vm.runInContext('currentAnalysisRuns=[run]; currentSources=[]; renderAnalysisRuns()', context);
  return container.children.flatMap(section => section.children.map(item => item.textContent));
}

test('candidate support, contrary reasons and uncertainty remain visible as unverified AI draft', () => {
  const output = fixture({ revision: 1, isStale: false, elements: [], gaps: [], candidateSummary: {
    available: true, candidates: [{ offense: '虛構候選', status: 'false', reasonsFor: '支持線索', reasonsAgainst: '反向線索' }]
  }}).join('\n');
  assert.match(output, /虛構候選/);
  assert.match(output, /可能不成立，待查證/);
  assert.match(output, /支持線索/);
  assert.match(output, /反向線索/);
  assert.match(output, /法源與適用版本待人工核對/);
});

test('missing candidate source is explicitly unavailable', () => {
  const output = fixture({ revision: 1, isStale: true, elements: [], gaps: [], candidateSummary: { available: false, candidates: [] } }).join('\n');
  assert.match(output, /無法由原始分析與來源重建/);
  assert.match(output, /STALE/);
});

function element(overrides) {
  return Object.assign({
    offense: '虛構罪名', element: '虛構要件', support: '支持內容', against: '反對內容',
    status: 'Unknown', inference: 'AiInference', quotes: [], facts: [],
    articleKey: '（未提供條號）', lawVersionId: 'UNRESOLVED', verificationStatus: 'LEGAL_SOURCE_UNVERIFIED'
  }, overrides);
}

test('verified and unverified element law binding counts stay separate', () => {
  const output = fixture({
    revision: 1, isStale: false, legalSourceDigest: 'a'.repeat(64), legalSourceLegacy: false,
    candidateSummary: { available: true, candidates: [] }, gaps: [],
    elements: [
      element({ verificationStatus: 'VERIFIED', articleKey: '中華民國刑法#339#1', lawVersionId: '2026-07-22',
        facts: [{ id: 'fact-1', text: '報案人稱遭詐欺' }] }),
      element({ articleKey: '中華民國刑法#999' })
    ]
  }).join('\n');

  assert.match(output, /已核驗 1 件／未核驗 1 件/);
  assert.match(output, /法源：中華民國刑法#339#1｜版本 2026-07-22｜已核對/);
  assert.match(output, /事實連結：報案人稱遭詐欺/);
  assert.match(output, /法源：待核對（模型主張：中華民國刑法#999；查無凍結快照）/);
});

test('element without structured facts says source-only instead of inventing facts', () => {
  const output = fixture({
    revision: 1, isStale: false, legalSourceDigest: 'a'.repeat(64), legalSourceLegacy: false,
    candidateSummary: { available: true, candidates: [] }, gaps: [], elements: [element({})]
  }).join('\n');

  assert.match(output, /事實連結：僅來源座標（未結構化為事實）/);
  assert.match(output, /模型主張：未提供條號/);
});

test('legacy run without a legal source digest is labelled legacy', () => {
  const output = fixture({
    revision: 1, isStale: false, legalSourceDigest: null, legalSourceLegacy: true,
    candidateSummary: { available: true, candidates: [] }, gaps: [], elements: [element({})]
  }).join('\n');

  assert.match(output, /法源摘要：legacy（舊 run 未記錄法源）｜已核驗 0 件／未核驗 1 件/);
});

test('evidence assessment labels stale offline runs', () => {
  const select = { value: '', children: [], replaceChildren() { this.children = []; }, append(x) { this.children.push(x); } };
  const context = vm.createContext({ console, setTimeout, clearTimeout, crypto: {},
    document: { getElementById: id => id === 'evidence-run' ? select : null, addEventListener() {},
      createElement: () => ({ textContent: '', value: '' }) },
    window: { addEventListener() {}, chrome: { webview: { addEventListener() {} } } } });
  vm.runInContext(app, context);
  vm.runInContext(`currentAnalysisRuns=[{ runId:'12345678-1234-1234-1234-123456789abc', revision:2,
    completionStatus:'Complete', ruleVersion:'offline-candidate-research-v3', isStale:true }]; renderEvidenceRunOptions()`, context);
  assert.match(select.children[1].textContent, /STALE/);
});
