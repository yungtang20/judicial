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
