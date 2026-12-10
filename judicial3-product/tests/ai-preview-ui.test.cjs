'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const { randomUUID } = require('node:crypto');
const app = fs.readFileSync(path.join(__dirname, '../src/Judicial3.Desktop/ui/app.js'), 'utf8');

function fixture(decision = 'AllowApproved', delayed = false) {
  const elements = new Map(), messages = [];
  let incoming, pendingPrepare;
  const preview = { previewId: 'preview-1', provider: 'Gemini', model: 'test', revision: 1,
    decision, pendingApprovalFields: [], payloadSha256: 'payload', mappingSha256: 'mapping',
    dataClass: 'Analysis', egressContent: '虛構資料', systemPrompt: '虛構指令', tokens: [],
    limitations: ['未登錄的姓名、電話、地址及帳號可能仍留在載荷中。'] };
  // 最小 DOM stub：追蹤 children 以支援 lastElementChild（initializeResearchReviewForms 需要）。
  function makeEl(tag = 'div') {
    return {
      __judicialEl: true, tagName: tag.toUpperCase(), id: '', value: '', textContent: '',
      hidden: true, checked: false, disabled: false, style: {}, dataset: {}, handlers: {}, children: [],
      classList: { add() {}, remove() {}, toggle() {} },
      addEventListener(type, fn) { this.handlers[type] = fn; },
      replaceChildren(...nodes) { this.children = [...nodes]; },
      append(...nodes) { this.children.push(...nodes); },
      appendChild(node) { this.children.push(node); },
      querySelectorAll() { return []; }, querySelector() { return null; },
      get lastElementChild() {
        const els = this.children.filter(c => c && c.__judicialEl);
        return els.length ? els[els.length - 1] : null;
      },
    };
  }
  function el(id) {
    if (!elements.has(id)) { const node = makeEl(); node.id = id; elements.set(id, node); }
    return elements.get(id);
  }
  const context = vm.createContext({ console, setTimeout, clearTimeout, crypto: { randomUUID },
    document: { getElementById: el, addEventListener() {}, querySelectorAll: () => [], querySelector: () => null,
      createElement: (tag) => makeEl(tag), createTextNode: (text) => ({ textContent: text }) },
    window: { addEventListener() {}, chrome: { webview: {
      addEventListener(_, fn) { incoming = fn; },
      postMessage(request) {
        messages.push(request);
        if (request.command === 'ai.prepare' && delayed) { pendingPrepare = request; return; }
        const result = request.command === 'ai.prepare' ? preview
          : request.command === 'ai.prepare_connection'
            ? { ...preview, caseId: 'connection-case', kind: 'connection', decision: 'AllowSynthetic' }
            : {};
        incoming({ data: { requestId: request.requestId, ok: true, result } });
      }
    } } }
  });
  vm.runInContext(app, context);
  vm.runInContext("selectedCase={caseId:'case-1'}; currentSources=[{revision:1,text:'虛構資料'}]; currentParticipants=[{id:'person'}]; reloadCaseDetails=async()=>{}; initEventListeners();", context);
  return { context, el, messages, respond() { incoming({ data: { requestId: pendingPrepare.requestId, ok: true, result: preview } }); } };
}

test('blocked preview shows actual prompt and cancellation never sends', async () => {
  const x = fixture('Block');
  await vm.runInContext("prepareEgress('analysis')", x.context);
  assert.equal(x.el('egress-system-prompt').textContent, '虛構指令');
  assert.equal(x.el('egress-payload-text').textContent, '虛構資料');
  assert.match(x.el('egress-limitations').textContent, /電話、地址及帳號/);
  x.el('egress-confirm-check').checked = true;
  x.el('egress-confirm-check').handlers.change({ target: x.el('egress-confirm-check') });
  assert.equal(x.el('btn-egress-confirm').disabled, true);
  await vm.runInContext('cancelEgress()', x.context);
  assert.deepEqual(x.messages.map(m => m.command), ['ai.prepare', 'ai.cancel']);
});

test('explicit confirmation sends once and never resends on another click', async () => {
  const x = fixture();
  await vm.runInContext("prepareEgress('analysis')", x.context);
  assert.equal(x.el('btn-egress-confirm').disabled, true);
  x.el('egress-confirm-check').checked = true;
  x.el('egress-confirm-check').handlers.change({ target: x.el('egress-confirm-check') });
  assert.equal(x.el('btn-egress-confirm').disabled, false);
  await x.el('btn-egress-confirm').handlers.click();
  await x.el('btn-egress-confirm').handlers.click();
  assert.deepEqual(x.messages.map(m => m.command), ['ai.prepare', 'ai.send']);
});

test('case change before preview returns cancels instead of displaying or sending it', async () => {
  const x = fixture('AllowApproved', true);
  const prepared = vm.runInContext("prepareEgress('analysis')", x.context);
  await Promise.resolve();
  vm.runInContext("selectedCase={caseId:'case-2'}", x.context);
  x.respond();
  await prepared;
  assert.equal(x.el('modal-egress-preview').hidden, true);
  assert.deepEqual(x.messages.map(m => m.command), ['ai.prepare', 'ai.cancel']);
});

test('connection test shows actual request and sends only after confirmation', async () => {
  const x = fixture();
  await x.el('btn-ai-test').handlers.click();
  assert.deepEqual(x.messages.map(m => m.command), ['ai.prepare_connection']);
  assert.equal(x.el('egress-payload-text').textContent, '虛構資料');
  assert.equal(x.el('egress-system-prompt').textContent, '虛構指令');
  assert.equal(x.el('btn-egress-confirm').disabled, true);
  x.el('egress-confirm-check').checked = true;
  x.el('egress-confirm-check').handlers.change({ target: x.el('egress-confirm-check') });
  assert.equal(x.el('btn-egress-confirm').disabled, false);
  await x.el('btn-egress-confirm').handlers.click();
  await x.el('btn-egress-confirm').handlers.click();
  assert.deepEqual(x.messages.map(m => m.command), ['ai.prepare_connection', 'ai.test_connection']);
  assert.equal(x.messages[1].confirmed, true);
});

test('egress preview markup contains every element id used by showEgressPreview', () => {
  const html = fs.readFileSync(path.join(__dirname, '../src/Judicial3.Desktop/ui/index.html'), 'utf8');
  const required = [
    'egress-context', 'egress-limitations', 'egress-revision', 'egress-sha',
    'egress-system-prompt', 'egress-payload-text', 'egress-token-list',
    'egress-policy-line', 'egress-pending-fields', 'egress-confirm-check',
    'egress-send-error', 'modal-egress-preview', 'btn-egress-confirm'
  ];
  for (const id of required) {
    assert.ok(html.includes(`id="${id}"`), `index.html 缺少出站預覽元素 id="${id}"`);
  }
});
