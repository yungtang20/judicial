'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const { randomUUID } = require('node:crypto');
const app = fs.readFileSync(path.join(__dirname, '../src/Judicial3.Desktop/ui/app.js'), 'utf8');

const RESULTS = {
  'source.list': [],
  'participant.list': [{ id: 'p1' }],
  'fact.list': [],
  'reporter.list': [],
  'candidate.list': [{ id: 'c1' }],
  'candidate.history': [{ id: 'h1' }],
  'analysis.list': [],
  'question.list': [],
  'answer.list': [],
  'brief.list': [],
  'analysis.runs': { runs: [{ id: 'r1' }] },
  'followup.list': { exists: true },
  'issue.list': [],
  'gap.list': [],
  'evidence.event.list': [],
  'evidence.element.list': [],
};

function resultFor(request) {
  if (request.command === 'settings.get') {
    return request.key === 'officer_name' ? { value: '王小官' } : { value: '偵查佐' };
  }
  if (request.command === 'case.field.get') {
    return { accept_date: { value: '2026-01-01' }, offense: { value: '詐欺' }, handler: { value: '' } }[request.field];
  }
  return RESULTS[request.command] ?? [];
}

function fixture({ failSource = false } = {}) {
  const elements = new Map();
  let incoming;
  let inFlight = 0;
  let maxInFlight = 0;
  function el(id) {
    if (!elements.has(id)) elements.set(id, {
      id, value: '', textContent: '', hidden: true, checked: false, disabled: false,
      style: {}, dataset: {}, handlers: {}, classList: { add() {}, remove() {}, toggle() {} },
      addEventListener(type, fn) { this.handlers[type] = fn; },
      replaceChildren() {}, append() {}, querySelectorAll() { return []; },
    });
    return elements.get(id);
  }
  const context = vm.createContext({
    console, setTimeout, clearTimeout, crypto: { randomUUID },
    document: {
      getElementById: el, addEventListener() {}, querySelectorAll: () => [], querySelector: () => null,
      createElement: () => ({ textContent: '', style: {}, append() {} }),
    },
    window: {
      addEventListener() {},
      chrome: {
        webview: {
          addEventListener(_, fn) { incoming = fn; },
          postMessage(request) {
            inFlight += 1;
            maxInFlight = Math.max(maxInFlight, inFlight);
            setTimeout(() => {
              inFlight -= 1;
              if (failSource && request.command === 'source.list') {
                incoming({ data: { requestId: request.requestId, ok: false, error: 'boom' } });
              } else {
                incoming({ data: { requestId: request.requestId, ok: true, result: resultFor(request) } });
              }
            }, 10);
          },
        },
      },
    },
  });
  vm.runInContext(app, context);
  vm.runInContext(`
    renderBriefPreview = async () => {};
    renderBriefOutput = () => {};
    renderAiSourcePreview = () => {};
    renderSources = () => {};
    renderParticipants = () => {};
    renderFacts = () => {};
    renderReporterClaims = () => {};
    renderCandidates = () => {};
    renderAnalyses = () => {};
    renderOfflineResearchControls = () => {};
    renderAnalysisRuns = () => {};
    renderFollowUp = () => {};
    renderCoreIssues = () => {};
    renderEvidenceEvents = () => {};
    renderQuestionsAndAnswers = () => {};
    renderTransferList = async () => {};
    scanFiles = async () => null;
    applyStage = () => {};
  `, context);
  return { context, maxInFlight: () => maxInFlight };
}

test('reloadCaseDetails issues independent reads concurrently and assigns all results', async () => {
  const x = fixture();
  await vm.runInContext("reloadCaseDetails('case-1')", x.context);
  // 舊版逐筆 await 時 maxInFlight 恆為 1；並行版本應同時在飛多筆。
  assert.ok(x.maxInFlight() >= 10, `maxInFlight=${x.maxInFlight()}`);
  const state = vm.runInContext(`({
    participants: currentParticipants, candidates: currentCandidates,
    history: currentCandidateHistory, runs: currentAnalysisRuns,
    fields: caseFields, followUp: currentFollowUp,
  })`, x.context);
  assert.equal(JSON.stringify(state.participants), JSON.stringify([{ id: 'p1' }]));
  assert.equal(JSON.stringify(state.candidates), JSON.stringify([{ id: 'c1' }]));
  assert.equal(JSON.stringify(state.history), JSON.stringify([{ id: 'h1' }]));
  assert.equal(JSON.stringify(state.runs), JSON.stringify([{ id: 'r1' }]));
  assert.equal(JSON.stringify(state.followUp), JSON.stringify({ exists: true }));
  assert.equal(state.fields.accept_date, '2026-01-01');
  assert.equal(state.fields.offense, '詐欺');
  assert.equal(state.fields.handler, '王小官（偵查佐）'); // 未設定時帶入全局承辦警員
});

test('reloadCaseDetails required-call failure leaves previous state untouched', async () => {
  const x = fixture({ failSource: true });
  vm.runInContext("currentSources = [{ revision: 9 }]; caseFields = { handler: '舊承辦' };", x.context);
  await vm.runInContext("reloadCaseDetails('case-1')", x.context);
  const state = vm.runInContext('({ sources: currentSources, fields: caseFields })', x.context);
  assert.equal(JSON.stringify(state.sources), JSON.stringify([{ revision: 9 }]));
  assert.equal(JSON.stringify(state.fields), JSON.stringify({ handler: '舊承辦' }));
});
