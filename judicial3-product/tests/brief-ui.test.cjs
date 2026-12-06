'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const { randomUUID } = require('node:crypto');
const app = fs.readFileSync(path.join(__dirname, '../src/Judicial3.Desktop/ui/app.js'), 'utf8');

function fixture() {
  const elements = new Map();
  const toasts = [];
  function el(id) {
    if (!elements.has(id)) elements.set(id, {
      id, value: '', textContent: '', hidden: false, checked: false, disabled: false,
      style: {}, dataset: {}, handlers: {}, classList: { add() {}, remove() {}, toggle() {} },
      addEventListener(type, fn) { this.handlers[type] = fn; },
      replaceChildren() {}, append() {}, querySelectorAll() { return []; }
    });
    return elements.get(id);
  }
  const context = vm.createContext({ console, setTimeout, clearTimeout, crypto: { randomUUID }, toasts,
    document: { getElementById: el, addEventListener() {}, querySelectorAll: () => [], querySelector: () => null,
      createElement: () => ({ textContent: '', style: {}, append() {} }) },
    window: { addEventListener() {}, chrome: { webview: { addEventListener() {}, postMessage() {} } } } });
  vm.runInContext(app, context);
  el('brief-slot-select').value = 'Acceptance';
  el('brief-preview').textContent = '虛構受理條陳';
  vm.runInContext("selectedCase={caseId:'case-1'}; currentSources=[{revision:1}]; currentBriefs=[]; showToast=m=>toasts.push(m); initEventListeners();", context);
  return { context, el, toasts };
}

test('brief save reports success only after draft list refresh completes', async () => {
  const x = fixture();
  let finishReload;
  const reloading = new Promise(resolve => { finishReload = resolve; });
  x.context.reloading = reloading;
  vm.runInContext(`call=async command=>({}); reloadCaseDetails=async()=>{ await reloading; currentBriefs=[{id:'brief-1',slot:'Acceptance',state:'Draft'}]; };`, x.context);

  const saving = x.el('btn-save-brief').handlers.click();
  for (let i = 0; i < 5; i++) await Promise.resolve();
  assert.deepEqual(x.toasts, [], 'reload 未完成前不得先報保存成功');

  finishReload();
  await saving;
  assert.deepEqual(x.toasts, ['條陳已建立草稿版本（未確認）']);
  assert.equal(vm.runInContext('currentBriefs[0].id', x.context), 'brief-1');
});

test('brief confirmation reports success only after refresh and output rendering', async () => {
  const x = fixture();
  let finishReload;
  const reloading = new Promise(resolve => { finishReload = resolve; });
  x.context.reloading = reloading;
  x.context.rendered = false;
  vm.runInContext(`currentBriefs=[{id:'brief-1',slot:'Acceptance',state:'Draft'}]; call=async command=>({});
    reloadCaseDetails=async()=>{ await reloading; currentBriefs=[{id:'brief-1',slot:'Acceptance',state:'Confirmed'}]; };
    renderBriefOutput=()=>{ rendered=true; };`, x.context);

  const confirming = x.el('btn-confirm-brief').handlers.click();
  for (let i = 0; i < 5; i++) await Promise.resolve();
  assert.deepEqual(x.toasts, [], 'reload 與輸出渲染未完成前不得先報確認成功');

  finishReload();
  await confirming;
  assert.deepEqual(x.toasts, ['條陳已確認']);
  assert.equal(x.context.rendered, true);
});
