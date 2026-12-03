'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const app = fs.readFileSync(path.join(__dirname, '../src/Judicial3.Desktop/ui/app.js'), 'utf8');

function makeElement() {
  return {
    children: [], textContent: '', value: '', className: '', type: '', rows: 0, disabled: false,
    replaceChildren() { this.children = []; },
    append(...items) { this.children.push(...items); },
    addEventListener() {},
    setAttribute() {}
  };
}

function fixture(session, runs) {
  const elements = new Map();
  const get = id => {
    if (!elements.has(id)) elements.set(id, makeElement());
    return elements.get(id);
  };
  const context = vm.createContext({
    console, setTimeout, clearTimeout, crypto: {},
    document: { getElementById: get, addEventListener() {}, createElement: () => makeElement() },
    window: { addEventListener() {}, chrome: { webview: { addEventListener() {} } } }
  });
  vm.runInContext(app, context);
  vm.runInContext('currentParticipants=[{id:"11111111-1111-1111-1111-111111111111",name:"虛構人物",role:"Victim"}]', context);
  vm.runInContext('currentAnalysisRuns = ' + JSON.stringify(runs ?? []), context);
  vm.runInContext('currentFollowUp = ' + JSON.stringify(session), context);
  vm.runInContext('renderFollowUp()', context);
  return elements;
}

function textOf(node) {
  if (!node) return '';
  const own = typeof node.textContent === 'string' ? node.textContent : '';
  return own + (node.children ?? []).map(textOf).join('\n');
}

const pendingDraft = {
  questionId: '22222222-2222-2222-2222-222222222222',
  targetId: '11111111-1111-1111-1111-111111111111',
  followUpRound: 1,
  elementKey: '詐欺取財#施用詐術',
  elementName: '詐欺取財｜施用詐術',
  legalBasis: null,
  basisStatus: 'NOT_PROVIDED',
  evidenceGap: '分析未載明支持或反對依據，待查明具體事實',
  purpose: '釐清缺口',
  text: '請依親身見聞說明。',
  reason: '由要件缺口產生',
  intent: 'FillGap',
  triggerAnswerClass: 'None',
  sourceQuestionId: '00000000-0000-0000-0000-000000000000',
  disposition: 'PendingReview',
  requiresHumanReview: true,
  fieldUsePermitted: false,
  legalConclusion: 'WITHHELD',
  status: 'UNAPPROVED_RESEARCH_DRAFT'
};

function session(drafts, answers = []) {
  return {
    exists: true, followUpRound: 1, rightsExercised: false, humanEnded: false,
    maxFollowUpRounds: 3, maxQuestionsPerRound: 2,
    elements: [], drafts, answers,
    events: [{ kind: 'QuestionsProposed', followUpRound: 1, questionId: null, detail: '產生第 1 輪追問草稿', recordedAt: '2026-11-28T09:00:00+08:00' }]
  };
}

test('pending draft is shown as unapproved with withheld legal conclusion', () => {
  const elements = fixture(session([pendingDraft]));
  const output = textOf(elements.get('followup-drafts')).concat('\n', textOf(elements.get('followup-status')));
  assert.match(output, /待審查/);
  assert.match(output, /未核准研究草稿/);
  assert.match(output, /法律結論 WITHHELD/);
  assert.match(output, /請依親身見聞說明。/);
  assert.match(output, /法條依據：未提供（NOT_PROVIDED）/);
  assert.match(output, /第 1 輪｜進行中/);
});

test('answered draft shows unverified statement and no further answer box', () => {
  const answered = Object.assign({}, pendingDraft, { disposition: 'Accepted' });
  const elements = fixture(session([answered], [{ questionId: pendingDraft.questionId, answerClass: 'ClearStatement', text: '我於當日交付現金。', recordedAt: '2026-11-28T09:10:00+08:00' }]));
  const output = textOf(elements.get('followup-drafts'));
  assert.match(output, /已接受/);
  assert.match(output, /回答（未驗證陳述）｜分類：ClearStatement/);
  assert.match(output, /我於當日交付現金。/);
  assert.doesNotMatch(output, /記錄回答/);
});

test('no session and stale runs are labelled without actions', () => {
  const elements = fixture({ exists: false }, [{ runId: '33333333-3333-3333-3333-333333333333', revision: 1, ruleVersion: 'rules-v1', isStale: true }]);
  assert.match(textOf(elements.get('followup-status')), /尚未建立追問工作階段/);
  const runSelect = elements.get('followup-run-select');
  assert.equal(runSelect.children.length, 1);
  assert.equal(runSelect.children[0].disabled, true);
  assert.match(runSelect.children[0].textContent, /STALE/);
});