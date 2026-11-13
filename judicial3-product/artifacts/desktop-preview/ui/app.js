'use strict';

const pending = new Map();
let currentCases = [];
let selectedCase = null;
let currentSources = [];
let currentParticipants = [];
let currentAnalyses = [];
let currentQuestions = [];
let currentAnswers = [];
let currentBriefs = [];
let caseFields = {};
let briefDirty = false;
let busy = false;
let uncertain = false;
let settingsLoaded = false;

// 階段代碼由後端依實體卷證推導，前端只負責顯示
const STAGE_META = {
  Created: { label: '建立案件', badge: 'badge-stage-created' },
  Accepted: { label: '受理完成', badge: 'badge-stage-accept' },
  Solved: { label: '案件破獲', badge: 'badge-stage-solved' },
  Transferred: { label: '最後移送', badge: 'badge-stage-transfer' },
};
const STAGE_ORDER = { Created: 1, Accepted: 2, Solved: 3, Transferred: 4 };
const SETTING_KEYS = ['unit', 'phone', 'fax', 'address', 'officer', 'email'];

// IPC 通訊
function call(command, parameters = {}) {
  const requestId = crypto.randomUUID();
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => {
      pending.delete(requestId);
      uncertain = true;
      reject(new Error('操作逾時；結果可能已保存。請關閉並重啟程式核對後再操作。'));
    }, 15000);
    pending.set(requestId, { resolve, reject, timer });
    window.chrome.webview.postMessage({ version: 1, requestId, command, ...parameters });
  });
}

window.chrome.webview.addEventListener('message', event => {
  const response = event.data;
  const item = pending.get(response.requestId);
  if (!item) return;
  clearTimeout(item.timer);
  pending.delete(response.requestId);
  if (response.ok) item.resolve(response.result);
  else item.reject(new Error(response.error));
});

function showToast(message) {
  const toast = document.getElementById('toast-status');
  const msg = document.getElementById('toast-message');
  if (!toast || !msg) return;
  msg.textContent = message;
  toast.hidden = false;
  setTimeout(() => { toast.hidden = true; }, 3000);
}

// 視圖切換
function switchView(viewName) {
  const overview = document.getElementById('view-overview');
  const caseView = document.getElementById('view-case');
  if (viewName === 'overview') {
    overview.hidden = false;
    caseView.hidden = true;
    loadOverviewCases();
  } else {
    overview.hidden = true;
    caseView.hidden = false;
  }
}

async function loadBriefTemplateEditors() {
  for (const f of TPL_FIELDS) {
    const el = document.getElementById(f.elId);
    if (!el) continue;
    let value = BUILTIN_TEMPLATES[f.slotKey];
    try {
      const rec = await call('settings.get', { key: f.setting });
      if (rec?.value) value = rec.value;
    } catch { /* 未設定用內建 */ }
    el.value = value;
  }
}

// 頁籤切換
function switchTab(tabKey) {
  const tabButtons = document.querySelectorAll('.tab-btn');
  tabButtons.forEach(btn => {
    btn.classList.toggle('active', btn.dataset.tab === tabKey);
  });

  const panels = [
    { key: 'case-data', id: 'tab-panel-case-data' },
    { key: 'legal-analysis', id: 'tab-panel-legal-analysis' },
    { key: 'interview', id: 'tab-panel-interview' },
    { key: 'brief', id: 'tab-panel-brief' },
    { key: 'photos', id: 'tab-panel-photos' },
    { key: 'system-settings', id: 'tab-panel-system-settings' },
  ];

  panels.forEach(p => {
    const panelEl = document.getElementById(p.id);
    if (panelEl) panelEl.hidden = p.key !== tabKey;
  });

  if (tabKey === 'system-settings' && !settingsLoaded) {
    loadSystemSettings();
    loadBriefTemplateEditors();
  }
  if (tabKey === 'photos' && selectedCase) renderPhotoEntries();
}

// 載入案件總覽清單
async function loadOverviewCases(filterKeyword = '') {
  try {
    currentCases = await call('case.list');
    const tbody = document.getElementById('overview-cases-tbody');
    const countEl = document.getElementById('overview-case-count');
    tbody.replaceChildren();

    const filtered = filterKeyword
      ? currentCases.filter(c =>
          c.name.includes(filterKeyword) ||
          c.caseId.includes(filterKeyword) ||
          (c.caseNumber ?? '').includes(filterKeyword))
      : currentCases;

    countEl.textContent = `共 ${filtered.length} 件案件`;

    if (filtered.length === 0) {
      const tr = document.createElement('tr');
      tr.innerHTML = `<td colspan="5" style="text-align: center; color: var(--gray-500); padding: 2rem;">尚無案件紀錄，請點擊上方「+ 建立案件」</td>`;
      tbody.append(tr);
      return;
    }

    filtered.forEach(c => {
      const tr = document.createElement('tr');

      const stage = stageMeta(c.stage);
      const documents = `${c.documentsFound ?? 0} / ${c.documentsTotal ?? 0}`;

      tr.innerHTML = `
        <td style="font-weight: 600; color: var(--gray-900);">
          <button type="button" class="btn-link btn-open-case" data-id="${c.caseId}" style="text-align: left; font-size: 0.95rem;">
            ${escapeHtml(c.name)}（${c.caseId}）
          </button>
        </td>
        <td><span class="badge ${stage.badge}">${stage.label}</span></td>
        <td><span style="font-weight: 600; color: var(--gray-700);">${documents}</span></td>
        <td style="color: var(--gray-500);">${formatUpdatedAt(c.updatedAt)}</td>
        <td>
          <button type="button" class="btn-secondary btn-open-case" data-id="${c.caseId}">
            開啟
          </button>
        </td>
      `;

      tr.querySelectorAll('.btn-open-case').forEach(btn => {
        btn.addEventListener('click', () => selectAndOpenCase(c));
      });

      tbody.append(tr);
    });
  } catch (err) {
    showToast(err.message);
  }
}

function stageMeta(stageCode) {
  return STAGE_META[stageCode] ?? { label: '未知階段', badge: 'badge-missing' };
}

function formatUpdatedAt(value) {
  if (!value) return '—';
  const stamp = new Date(value);
  if (Number.isNaN(stamp.getTime())) return '—';
  const pad = n => String(n).padStart(2, '0');
  return `${stamp.getFullYear()}/${pad(stamp.getMonth() + 1)}/${pad(stamp.getDate())} ${pad(stamp.getHours())}:${pad(stamp.getMinutes())}`;
}

// 以真實階段更新頁首標籤、基本資料與四階段里程碑
function applyStage(stageCode) {
  const meta = stageMeta(stageCode);
  const headerBadge = document.getElementById('case-display-badge');
  if (headerBadge) {
    headerBadge.className = `badge ${meta.badge}`;
    headerBadge.textContent = meta.label;
  }

  const stageCell = document.getElementById('info-val-stage');
  if (stageCell) {
    const badge = stageCell.querySelector('.badge');
    if (badge) {
      badge.className = `badge ${meta.badge}`;
      badge.textContent = meta.label;
    }
  }

  const reached = STAGE_ORDER[stageCode] ?? 0;
  for (let step = 1; step <= 4; step++) {
    const node = document.getElementById(`step-node-${step}`);
    if (!node) continue;
    node.classList.toggle('completed', step < reached);
    node.classList.toggle('active', step === reached);
    const circle = node.querySelector('.step-circle');
    if (circle) circle.textContent = step <= reached ? '✓' : String(step);
  }
}

function latestParticipant(role) {
  for (let i = currentParticipants.length - 1; i >= 0; i--) {
    if (currentParticipants[i].role === role) return currentParticipants[i];
  }
  return null;
}

// 系統設定實際存放於本機資料庫
async function loadSystemSettings() {
  const status = document.getElementById('system-settings-status');
  try {
    const rows = await call('settings.list');
    SETTING_KEYS.forEach(key => {
      const input = document.getElementById(`sys-setting-${key}`);
      if (!input) return;
      const row = rows.find(item => item.key === key);
      input.value = row ? row.value : '';
    });
    settingsLoaded = true;
    if (status) status.textContent = '';
  } catch (err) {
    if (status) status.textContent = `讀取設定失敗：${err.message}`;
  }
}

// 開啟案件主畫面
async function selectAndOpenCase(caseItem) {
  selectedCase = caseItem;
  switchView('case');

  // 更新標題與中繼資料
  const displayName = document.getElementById('case-display-name');
  const displayMeta = document.getElementById('case-display-meta');
  const displayFolder = document.getElementById('display-folder-path');

  const formattedTitle = `${caseItem.name}（${caseItem.caseId}）`;
  displayName.textContent = formattedTitle;
  displayMeta.textContent = `案件編號：${caseItem.caseId} ｜ 最後更新：${formatUpdatedAt(caseItem.updatedAt)}`;
  if (displayFolder) displayFolder.textContent = `case_files/${caseItem.caseId}/`;

  applyStage(caseItem.stage);

  // 預設切至案件資料頁籤
  switchTab('case-data');

  // 載入子項目
  await reloadCaseDetails(caseItem.caseId);
}

// 重新整理案件細節與資料
async function reloadCaseDetails(caseId) {
  try {
    currentSources = await call('source.list', { caseId });
    currentParticipants = await call('participant.list', { caseId });
    currentAnalyses = await call('analysis.list', { caseId });
    currentQuestions = await call('question.list', { caseId });
    currentAnswers = await call('answer.list', { caseId });
    currentBriefs = await call('brief.list', { caseId });

    // 每案欄位：受理日期／罪名／承辦人員（承辦人員未設定時帶入系統設定的全局承辦警員）
    let globalOfficer = '';
    try {
      const officerSetting = await call('settings.get', { key: 'officer' });
      globalOfficer = officerSetting?.value ?? '';
    } catch { globalOfficer = ''; }
    caseFields = {};
    for (const field of ['accept_date', 'offense', 'handler']) {
      try {
        const rec = await call('case.field.get', { caseId, field });
        caseFields[field] = rec.value ?? '';
      } catch { caseFields[field] = ''; }
    }
    if (!caseFields.handler && globalOfficer) caseFields.handler = globalOfficer;

    await renderBriefPreview();

    renderSources();
    renderParticipants();
    renderAnalyses();
    renderQuestionsAndAnswers();
    const scan = await scanFiles(caseId);
    applyStage(scan ? scan.stage : null);

    // 流程輔助：有已確認分析時顯示「下一步」與標題列匯出按鈕
    const hasConfirmed = currentAnalyses.some(d => d.state === 'Confirmed');
    const nextBtn = document.getElementById('btn-next-to-interview');
    const headerExport = document.getElementById('btn-export-brief-header');
    if (nextBtn) nextBtn.hidden = !hasConfirmed;
    if (headerExport) headerExport.hidden = !hasConfirmed;
  } catch (err) {
    showToast(err.message);
  }
}

// 實體檔案掃描
async function scanFiles(caseId) {
  try {
    const res = await call('case.scan_files', { caseId });
    const slots = res.slots;
    if (!slots || slots.length < 3) return null;

    // 槽位 1
    updateSlotUI('slot-1', slots[0]);
    // 槽位 2
    updateSlotUI('slot-2', slots[1]);
    // 槽位 3
    updateSlotUI('slot-3', slots[2]);
    return res;
  } catch { return null; }
}

function updateSlotUI(slotPrefix, slotData) {
  const nameEl = document.getElementById(`${slotPrefix}-name`);
  const badgeEl = document.getElementById(`${slotPrefix}-badge`);
  if (!badgeEl) return;
  if (nameEl) nameEl.textContent = slotData.fileName;

  // 緊湊狀態列：badge 文字含槽位名，如「受理資料：✓ 已放入」
  const slotLabel = slotData.slot ?? slotPrefix;
  if (slotData.status === 'Found') {
    badgeEl.className = 'badge badge-found';
    badgeEl.textContent = `${slotLabel}：✓ ${slotData.fileName}`;
  } else if (slotData.status === 'Corrupted') {
    badgeEl.className = 'badge badge-corrupted';
    badgeEl.textContent = `${slotLabel}：⚠ 檔案異常`;
  } else {
    badgeEl.className = 'badge badge-missing';
    badgeEl.textContent = `${slotLabel}：尚未放入`;
  }

  // 進度條節點同步：slot-1→step2（受理）、slot-2→step3（破獲）、slot-3→step4（移送）
  const stepUploadMap = { 'slot-1': 'step-upload-2', 'slot-2': 'step-upload-3', 'slot-3': 'step-upload-4' };
  const stepEl = document.getElementById(stepUploadMap[slotPrefix]);
  if (stepEl) {
    if (slotData.status === 'Found') {
      stepEl.textContent = '存卷已上傳';
      stepEl.classList.add('uploaded');
    } else if (slotData.status === 'Corrupted') {
      stepEl.textContent = '存卷異常';
      stepEl.classList.remove('uploaded');
    } else {
      stepEl.textContent = '存卷未上傳';
      stepEl.classList.remove('uploaded');
    }
  }
}

// 渲染來源列表
function renderSources() {
  const container = document.getElementById('sources-list');
  if (!container) return;
  container.replaceChildren();

  if (currentSources.length === 0) {
    container.textContent = '尚無來源紀錄。';
    return;
  }

  const ul = document.createElement('ul');
  ul.style.listStyle = 'none';
  ul.style.padding = '0';

  currentSources.forEach(s => {
    const li = document.createElement('li');
    li.style.padding = '0.35rem 0';
    li.style.borderBottom = '1px solid var(--gray-100)';
    li.textContent = `版本 ${s.revision}｜id=${s.id}｜${s.recordedAt} ${s.text}`;
    ul.append(li);
  });
  container.append(ul);
}

// 渲染條陳預覽（固定格式來源：D:\工作用\judicial\條陳.txt；禁止修改格式，除非使用者變更該檔）
async function renderBriefPreview() {
  const preview = document.getElementById('brief-preview');
  const saveBtn = document.getElementById('btn-save-brief');
  if (!preview || !saveBtn) return;
  briefDirty = false;
  saveBtn.hidden = true;

  const slotSelect = document.getElementById('brief-slot-select');
  const slot = slotSelect ? slotSelect.value : 'Acceptance';
  const slotLabel = slot === 'Solved' ? '破獲條陳' : '受理條陳';
  const titleH3 = document.querySelector('#tab-panel-case-data h3.card-title');
  if (titleH3) titleH3.innerHTML = `<span>📋</span> ${slotLabel}預覽`;

  let text = '';
  const confirmed = currentBriefs.filter(b => b.state === 'Confirmed' && b.slot === slot);
  if (confirmed.length > 0) {
    // 已確認的條陳：顯示其已存內容（使用者曾保存過的版本）
    const latest = confirmed[confirmed.length - 1];
    text = latest.sections.map(s => s.text).join('\n\n');
  } else {
    text = await assembleBriefFromTemplate(slot);
  }
  preview.textContent = text;
}

// 條陳模板：從外部檔 brief-formats.txt 載入；使用者修改該檔＋重開程式即變更格式
let briefTemplates = null;

const BUILTIN_TEMPLATES = {
  '受理條陳': `{unit}報告
一、受理案由：{offense}(受理)
二、發生時間：{datetime}
三、發生地點：
四、報案時間：
五、案情摘要：
{sources}
六、後續處置：
（一）依規定陳報（證明單案號：、婦幼案號：、165案號：）
（二）本案管轄：
（三）處理員警：警員 {handler}。`,
  '破獲條陳-有被害人版': `{unit}報告
一、受理案由：{offense}(破獲)
二、發生時間：民國年月日時分
三、發生地點：
四、報案時間：
五、破獲時間：民國年月日時分
六、案情摘要：
{sources}
七、後續處置：
（一）依規定陳報（證明單案號：、婦幼案號：、165案號：）
（二）本案管轄：
（三）處理員警：警員 {handler}。`,
  '破獲條陳-無被害人版': `{unit}報告
一、查獲案由：{offense}(破獲)
二、查獲時間：民國年月日時分
三、查獲地點：
四、案情摘要：
{sources}
五、處理員警：警員 {handler}。`
};

async function loadBriefTemplates() {
  const keys = ['brief_tpl_acceptance', 'brief_tpl_solved_victim', 'brief_tpl_solved_novictim'];
  briefTemplates = {};
  for (const key of keys) {
    try {
      const rec = await call('settings.get', { key });
      if (rec?.value) briefTemplates[key] = rec.value;
    } catch { /* 未設定，使用內建 */ }
  }
}

function tplKeyToSetting(slotKey) {
  if (slotKey === '受理條陳') return 'brief_tpl_acceptance';
  if (slotKey === '破獲條陳-有被害人版') return 'brief_tpl_solved_victim';
  return 'brief_tpl_solved_novictim';
}

// 依使用者固定格式組裝條陳；格式來源：templates/brief-formats.txt
async function assembleBriefFromTemplate(slot) {
  const victim = latestParticipant('Victim');
  const suspect = latestParticipant('Suspect');
  const offense = caseFields.offense || '○○○';
  const handler = caseFields.handler || '○○○';
  const acceptDate = caseFields.accept_date || '';
  const datetime = acceptDate ? rocDateTime(acceptDate) : '民國年月日時分';
  const sourcesText = currentSources.length > 0
    ? currentSources.map(s => s.text.trim()).join('\n')
    : '';
  const victimName = victim ? victim.name : '';
  const suspectName = suspect ? suspect.name : '';

  const key = slot === 'Acceptance'
    ? '受理條陳'
    : (victim ? '破獲條陳-有被害人版' : '破獲條陳-無被害人版');
  const template = briefTemplates?.[tplKeyToSetting(key)] ?? BUILTIN_TEMPLATES[key];
  return template
    .replaceAll('{unit}', '○○所')
    .replaceAll('{offense}', offense)
    .replaceAll('{handler}', handler)
    .replaceAll('{datetime}', datetime)
    .replaceAll('{sources}', sourcesText || '（待輸入案情）。')
    .replaceAll('{victim}', victimName)
    .replaceAll('{suspect}', suspectName);
}

// 西元 yyyy-MM-dd → 民國YYY年MM月DD日
function rocDateTime(isoDate) {
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(isoDate);
  if (!m) return isoDate;
  const rocYear = parseInt(m[1], 10) - 1911;
  return `民國${rocYear}年${parseInt(m[2], 10)}月${parseInt(m[3], 10)}日`;
}

// 條陳內容組裝為 sections（單段落）
function briefTextToSections(text) {
  return [{ heading: '受理條陳', text }];
}

// 追蹤條陳編輯變更
function initBriefEditing() {
  const preview = document.getElementById('brief-preview');
  const saveBtn = document.getElementById('btn-save-brief');
  if (!preview || !saveBtn) return;
  document.getElementById('brief-slot-select')?.addEventListener('change', () => renderBriefPreview());
  preview.addEventListener('input', () => {
    briefDirty = true;
    saveBtn.hidden = false;
  });
  saveBtn.addEventListener('click', async () => {
    if (!selectedCase) return;
    const text = preview.innerText.trim();
    if (!text) { showToast('條陳內容不可空白'); return; }
    const slotSelect = document.getElementById('brief-slot-select');
    const slot = slotSelect ? slotSelect.value : 'Acceptance';
    const latestRev = currentSources.length ? currentSources[currentSources.length - 1].revision : 1;
    try {
      const created = await call('brief.add', {
        caseId: selectedCase.caseId,
        slot,
        revision: latestRev,
        sections: briefTextToSections(text)
      });
      await call('brief.review', { caseId: selectedCase.caseId, briefId: created.id, approve: true });
      briefDirty = false;
      saveBtn.hidden = true;
      showToast('條陳已建立新版本並確認');
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      showToast(err.message);
    }
  });
  document.getElementById('btn-copy-brief')?.addEventListener('click', async () => {
    const text = document.getElementById('brief-preview')?.innerText ?? '';
    if (!text) { showToast('沒有可複製的條陳內容'); return; }
    try {
      await navigator.clipboard.writeText(text);
      showToast('條陳已複製到剪貼簿');
    } catch {
      const ta = document.createElement('textarea');
      ta.value = text;
      document.body.append(ta);
      ta.select();
      document.execCommand('copy');
      ta.remove();
      showToast('條陳已複製到剪貼簿');
    }
  });
}

// 渲染當事人
function renderParticipants() {
  const ul = document.getElementById('participant-list');
  if (!ul) return;
  ul.replaceChildren();

  currentParticipants.forEach(p => {
    const li = document.createElement('li');
    li.style.padding = '0.4rem 0';
    li.style.borderBottom = '1px solid var(--gray-100)';
    li.textContent = `${p.name}｜角色=${p.role}｜id=${p.id}`;
    ul.append(li);
  });

  // 同步更新基本資料卡；同一角色以最新一筆為準（人物紀錄為追加式）
  // 基本資料卡已改為條陳預覽，人物顯示在預覽組裝中，此處不再寫入 DOM
}

// 渲染法律分析與人工覆核
function renderAnalyses() {
  const container = document.getElementById('analysis-drafts-container');
  const reviewContainer = document.getElementById('review-items-container');
  if (!container || !reviewContainer) return;

  container.replaceChildren();
  reviewContainer.replaceChildren();

  const labels = { Draft: '草稿', Confirmed: '已採用', Rejected: '已拒絕', Stale: 'STALE｜來源已變更' };

  currentAnalyses.forEach(draft => {
    // 法律分析頁籤卡片
    const card = document.createElement('div');
    card.style.padding = '0.75rem';
    card.style.background = 'var(--gray-50)';
    card.style.borderRadius = 'var(--radius)';
    card.style.marginBottom = '0.75rem';
    card.style.border = '1px solid var(--gray-200)';

    const p = document.createElement('p');
    p.style.fontSize = '0.9rem';
    p.textContent = `${labels[draft.state] ?? '未知狀態'}｜來源版本 ${draft.sourceRevision}\n${draft.text}`;
    card.append(p);

    if (draft.state === 'Draft') {
      const btnConfirm = document.createElement('button');
      btnConfirm.type = 'button';
      btnConfirm.className = 'btn-secondary';
      btnConfirm.style.marginRight = '0.5rem';
      btnConfirm.textContent = '確認測試分析';
      btnConfirm.addEventListener('click', async () => {
        await call('analysis.review', { caseId: selectedCase.caseId, draftId: draft.id, approve: true });
        showToast('已確認分析');
        await reloadCaseDetails(selectedCase.caseId);
      });

      const btnReject = document.createElement('button');
      btnReject.type = 'button';
      btnReject.className = 'btn-secondary';
      btnReject.textContent = '拒絕測試分析';
      btnReject.addEventListener('click', async () => {
        await call('analysis.review', { caseId: selectedCase.caseId, draftId: draft.id, approve: false });
        showToast('已拒絕分析');
        await reloadCaseDetails(selectedCase.caseId);
      });

      card.append(btnConfirm, btnReject);
    }
    container.append(card);

    // 人工覆核頁籤項目
    const reviewItem = document.createElement('div');
    reviewItem.style.padding = '0.75rem';
    reviewItem.style.borderBottom = '1px solid var(--gray-200)';

    const isStale = draft.state === 'Stale';
    reviewItem.innerHTML = `
      <div style="display: flex; align-items: center; gap: 0.5rem; margin-bottom: 0.25rem;">
        <span class="badge ${isStale ? 'badge-corrupted' : 'badge-stage-solved'}">${labels[draft.state]}</span>
        <strong>分析版本 ${draft.sourceRevision}</strong>
      </div>
      <p style="font-size: 0.9rem; color: var(--gray-700);">${escapeHtml(draft.text)}</p>
    `;
    reviewContainer.append(reviewItem);
  });
}

// 渲染問答
function renderQuestionsAndAnswers() {
  const container = document.getElementById('qa-container');
  if (!container) return;
  container.replaceChildren();

  const targetSelect = document.getElementById('qa-target-select');
  if (targetSelect) {
    const previous = targetSelect.value;
    targetSelect.replaceChildren();
    currentParticipants.forEach(p => {
      const option = document.createElement('option');
      option.value = p.id;
      option.textContent = `${p.name}（${p.role}）`;
      targetSelect.append(option);
    });
    if (previous && currentParticipants.some(p => p.id === previous)) targetSelect.value = previous;
  }

  const answersByQuestion = {};
  currentAnswers.forEach(a => {
    (answersByQuestion[a.questionId] ||= []).push(a);
  });

  currentQuestions.forEach(q => {
    const box = document.createElement('div');
    box.style.padding = '0.75rem';
    box.style.background = 'var(--gray-50)';
    box.style.borderRadius = 'var(--radius)';
    box.style.marginBottom = '0.5rem';
    const reviewLabel = q.review === 'Confirmed' ? '已確認' : q.review === 'Stale' ? '已過期' : q.review === 'Rejected' ? '已拒絕' : '草稿';
    const stateClass = q.review === 'Confirmed' ? 'badge-stage-solved' : q.review === 'Stale' ? 'badge-corrupted' : '';
    const answers = answersByQuestion[q.id] || [];
    const answerItems = answers.map(a =>
      `<div style="margin-top: 0.35rem; padding: 0.35rem 0.5rem; background: var(--gray-100); border-radius: 4px;"><strong>回答：</strong>${escapeHtml(a.text)}<br><small style="color:var(--gray-500)">${new Date(a.recordedAt).toLocaleString()}</small></div>`
    ).join('');
    box.innerHTML = `
      <div style="display: flex; justify-content: space-between; align-items: center; gap: 0.5rem;">
        <strong>問句：</strong>${escapeHtml(q.text)}
        <span class="badge ${stateClass}">${reviewLabel}</span>
      </div>
      <small style="color:var(--gray-500)">目的：${escapeHtml(q.purpose)}</small>
      ${answerItems}
      ${q.review === 'Draft' ? '<button type="button" class="btn-secondary btn-qa-confirm" data-qid="' + q.id + '" style="margin-top: 0.4rem; font-size: 0.8rem;">人工確認問句</button>' : ''}
      ${q.review === 'Confirmed' ? '<div style="display: flex; gap: 0.5rem; margin-top: 0.4rem;"><input type="text" class="form-control qa-answer-input" data-qid="' + q.id + '" placeholder="實際回答" aria-label="實際回答"><button type="button" class="btn-secondary btn-qa-answer" data-qid="' + q.id + '" style="font-size: 0.8rem;">記錄回答</button></div>' : ''}
    `;
    container.append(box);
  });

  container.querySelectorAll('.btn-qa-confirm').forEach(btn => {
    btn.addEventListener('click', async () => {
      try {
        await call('question.review', { caseId: selectedCase.caseId, questionId: btn.dataset.qid, approve: true });
        showToast('已確認問句');
        await reloadCaseDetails(selectedCase.caseId);
      } catch (err) { showToast(err.message); }
    });
  });
  container.querySelectorAll('.btn-qa-answer').forEach(btn => {
    btn.addEventListener('click', async () => {
      const input = container.querySelector('.qa-answer-input[data-qid="' + btn.dataset.qid + '"]');
      const text = input ? input.value.trim() : '';
      if (!text) { showToast('請輸入實際回答'); return; }
      try {
        await call('answer.add', { caseId: selectedCase.caseId, questionId: btn.dataset.qid, text });
        showToast('已記錄回答');
        await reloadCaseDetails(selectedCase.caseId);
      } catch (err) { showToast(err.message); }
    });
  });
}

function escapeHtml(str) {
  if (!str) return '';
  return str.replace(/[&<>'"]/g, tag => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', "'": '&#39;', '"': '&quot;'
  }[tag] || tag));
}

// 初始化所有按鈕與事件綁定
function initEventListeners() {
  // 返回總覽
  document.getElementById('btn-back-overview')?.addEventListener('click', () => switchView('overview'));

  // 頂部全域搜尋
  const searchInput = document.getElementById('global-search-input');
  document.getElementById('btn-global-search')?.addEventListener('click', () => {
    loadOverviewCases(searchInput.value.trim());
  });
  searchInput?.addEventListener('keyup', e => {
    if (e.key === 'Enter') loadOverviewCases(searchInput.value.trim());
  });

  // 頁籤點擊
  document.querySelectorAll('.tab-btn').forEach(btn => {
    btn.addEventListener('click', () => switchTab(btn.dataset.tab));
  });

  // 新建案件彈窗
  const modalCreate = document.getElementById('modal-create-case');
  const inputCaseName = document.getElementById('modal-input-case-name');

  const openCreateModal = () => {
    const now = new Date();
    const pad = n => String(n).padStart(2, '0');
    inputCaseName.value = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`;
    modalCreate.hidden = false;
  };

  document.getElementById('btn-open-create-modal')?.addEventListener('click', openCreateModal);
  document.getElementById('btn-workspace-create')?.addEventListener('click', openCreateModal);
  document.getElementById('btn-close-create-modal')?.addEventListener('click', () => { modalCreate.hidden = true; });
  document.getElementById('btn-cancel-create-modal')?.addEventListener('click', () => { modalCreate.hidden = true; });

  // 提交新建案件
  document.getElementById('btn-submit-create-case')?.addEventListener('click', async () => {
    const name = inputCaseName.value.trim();
    if (!name) { showToast('請輸入案件名稱'); return; }
    if (name.length > 200) { showToast('案件名稱不可超過 200 字'); return; }
    try {
      const created = await call('case.create', { name });
      modalCreate.hidden = true;
      showToast('已建立新案件');
      await selectAndOpenCase(created);
    } catch (err) {
      showToast(err.message);
    }
  });

  // 編輯基本資料彈窗
  const modalEdit = document.getElementById('modal-edit-case');
  document.getElementById('btn-edit-basic-info')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const victim = latestParticipant('Victim');
    const suspect = latestParticipant('Suspect');
    const nameInput = document.getElementById('edit-input-name');
    if (nameInput) nameInput.value = selectedCase.name;
    document.getElementById('edit-input-accept-date').value = '';
    document.getElementById('edit-input-victim').value = victim ? victim.name : '';
    document.getElementById('edit-input-suspect').value = suspect ? suspect.name : '';
    document.getElementById('edit-input-offense').value = '';
    const handlerSetting = await call('settings.get', { key: 'officer' }).catch(() => null);
    document.getElementById('edit-input-handler').value = handlerSetting ? handlerSetting.value : '';
    modalEdit.hidden = false;
  });
  document.getElementById('btn-close-edit-modal')?.addEventListener('click', () => { modalEdit.hidden = true; });
  document.getElementById('btn-cancel-edit-modal')?.addEventListener('click', () => { modalEdit.hidden = true; });
  document.getElementById('btn-save-edit-case')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    try {
      const saved = [];

      // 案件名稱（改名）
      const newName = document.getElementById('edit-input-name')?.value.trim() ?? '';
      if (newName && newName !== selectedCase.name) {
        if (newName.length > 200) { showToast('案件名稱不可超過 200 字'); return; }
        await call('case.rename', { caseId: selectedCase.caseId, name: newName });
        saved.push('案件名稱');
      }

      // 每案欄位：受理日期／罪名／承辦人員
      const acceptDate = document.getElementById('edit-input-accept-date').value;
      const offense = document.getElementById('edit-input-offense').value.trim();
      const handler = document.getElementById('edit-input-handler').value.trim();
      if (acceptDate) { await call('case.field.set', { caseId: selectedCase.caseId, field: 'accept_date', value: acceptDate }); saved.push('受理日期'); }
      if (offense) { await call('case.field.set', { caseId: selectedCase.caseId, field: 'offense', value: offense }); saved.push('罪名'); }
      if (handler) { await call('case.field.set', { caseId: selectedCase.caseId, field: 'handler', value: handler }); saved.push('承辦人員'); }

      // 人物：被害人／涉嫌人
      const requested = [
        { role: 'Victim', label: '被害人姓名', name: document.getElementById('edit-input-victim').value.trim() },
        { role: 'Suspect', label: '涉嫌人姓名', name: document.getElementById('edit-input-suspect').value.trim() },
      ];
      for (const item of requested) {
        if (!item.name || item.name.length > 200) { showToast(`${item.label}需為 1 至 200 字`); return; }
        const current = latestParticipant(item.role);
        if (current && current.name === item.name) continue;
        await call('participant.add', { caseId: selectedCase.caseId, name: item.name, role: item.role, aliases: [] });
        saved.push(item.label);
      }

      modalEdit.hidden = true;
      if (saved.length === 0) { showToast('沒有需要寫入的變更。'); return; }
      showToast(`${saved.join('、')}已保存。`);
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      showToast(err.message);
    }
  });

  // 追加來源
  document.getElementById('btn-append-source')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const txtEl = document.getElementById('source-text');
    const content = txtEl.value.trim();
    if (!content) { showToast('請輸入案情內容'); return; }

    try {
      const latestRev = currentSources.length ? currentSources[currentSources.length - 1].revision : 0;
      await call('source.append', { caseId: selectedCase.caseId, revision: latestRev, text: content });
      txtEl.value = '';
      showToast('已保存案情');
      await reloadCaseDetails(selectedCase.caseId);
      document.getElementById('btn-ai-generate')?.focus();
    } catch (err) {
      showToast(err.message);
    }
  });

  // 保存分析草稿
  document.getElementById('btn-save-analysis-draft')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const txtEl = document.getElementById('analysis-text');
    const content = txtEl.value.trim();
    if (!content) { showToast('請輸入法律分析草稿'); return; }

    try {
      const latestRev = currentSources.length ? currentSources[currentSources.length - 1].revision : 0;
      await call('analysis.add', { caseId: selectedCase.caseId, revision: latestRev, text: content });
      txtEl.value = '';
      showToast('已保存分析草稿');
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      showToast(err.message);
    }
  });

  // 加入人物
  document.getElementById('btn-add-participant')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const nameInput = document.getElementById('participant-name-input');
    const roleSelect = document.getElementById('participant-role-select');
    const name = nameInput.value.trim();
    if (!name) { showToast('請輸入人物姓名'); return; }

    try {
      await call('participant.add', { caseId: selectedCase.caseId, name, role: roleSelect.value, aliases: [] });
      nameInput.value = '';
      showToast('已加入當事人');
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      showToast(err.message);
    }
  });

  document.getElementById('btn-delete-case')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const confirmed = window.confirm(
      `確定要封存案件「${selectedCase.name}」嗎？\n\n` +
      '依 v8 規則，案件證據不會被刪除：\n' +
      '1. 先建立整案備份（資料庫 + 檔案資料夾）到 backups/\n' +
      '2. 案件會從清單隱藏（可從備份還原）'
    );
    if (!confirmed) return;
    try {
      const result = await call('case.archive', { caseId: selectedCase.caseId });
      showToast(`已封存並備份：${result.databaseBackup}`);
      selectedCase = null;
      switchView('overview');
    } catch (err) {
      showToast(err.message);
    }
  });

  document.getElementById('btn-add-question')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const targetSelect = document.getElementById('qa-target-select');
    const textInput = document.getElementById('qa-text-input');
    const purposeInput = document.getElementById('qa-purpose-input');
    const targetId = targetSelect ? targetSelect.value : '';
    const text = textInput ? textInput.value.trim() : '';
    const purpose = purposeInput ? purposeInput.value.trim() : '';
    if (!targetId) { showToast('請先加入詢問對象'); return; }
    if (!text) { showToast('請輸入問句內容'); return; }
    if (!purpose) { showToast('請輸入問句目的'); return; }
    const latest = currentSources.length ? currentSources[currentSources.length - 1] : null;
    if (!latest) { showToast('請先輸入案情，問句需引用來源。'); return; }
    try {
      await call('question.add', {
        caseId: selectedCase.caseId,
        targetId,
        text,
        purpose,
        sources: [{ sourceId: latest.id, revision: latest.revision, start: 0, length: Math.min(latest.text.length, 200) }]
      });
      if (textInput) textInput.value = '';
      if (purposeInput) purposeInput.value = '';
      showToast('已加入問句');
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      showToast(err.message);
    }
  });

  // 實體檔案操作
  document.getElementById('btn-rescan-files')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const scan = await scanFiles(selectedCase.caseId);
    applyStage(scan ? scan.stage : null);
    showToast('已重新掃描檔案目錄');
  });

  const openFolderHandler = async () => {
    if (!selectedCase) return;
    await call('case.open_folder', { caseId: selectedCase.caseId });
  };
  document.getElementById('btn-open-case-folder')?.addEventListener('click', openFolderHandler);
  document.getElementById('btn-goto-folder')?.addEventListener('click', openFolderHandler);

  // 系統設定實際寫入本機開發資料庫
  document.getElementById('btn-save-system-settings')?.addEventListener('click', async () => {
    const status = document.getElementById('system-settings-status');
    try {
      const saved = [];
      for (const key of SETTING_KEYS) {
        const input = document.getElementById(`sys-setting-${key}`);
        if (!input) continue;
        const value = input.value.trim();
        if (value.length > 200) { showToast('單一設定值不可超過 200 字'); return; }
        await call('settings.set', { key, value });
        saved.push(key);
      }
      if (status) status.textContent = `已儲存 ${saved.length} 項設定（本機開發資料庫）。`;
      showToast('已儲存系統設定');
    } catch (err) {
      showToast(err.message);
    }
  });

  document.getElementById('btn-export-brief-docx')?.addEventListener('click', async () => {
    if (!selectedCase) { showToast('請先開啟案件'); return; }
    try {
      const briefs = await call('brief.list', { caseId: selectedCase.caseId });
      const confirmed = briefs.filter(b => b.state === 'Confirmed');
      if (confirmed.length === 0) {
        showToast('沒有已人工確認的條陳；請先在分析頁籤建立並確認草稿。');
        return;
      }
      const slot = confirmed[0].slot;
      const exported = await call('document.export', { caseId: selectedCase.caseId, slot, briefId: confirmed[0].id });
      showToast(`已匯出 Word：${exported.fileName}（v${exported.versionNumber}，sha256 ${exported.sha256.slice(0, 12)}…）`);
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      showToast(err.message);
    }
  });

  document.getElementById('btn-export-brief-header')?.addEventListener('click', async () => {
    document.getElementById('btn-export-brief-docx')?.click();
  });

  // 下一步：分析確認後前往詢問筆錄
  document.getElementById('btn-next-to-interview')?.addEventListener('click', () => {
    switchTab('interview');
  });

  document.getElementById('btn-create-backup')?.addEventListener('click', async () => {
    try {
      const result = await call('backup.create', {});
      const status = document.getElementById('system-settings-status');
      if (status) status.textContent = `備份已建立：${result.backupPath}（${(result.bytes / 1024).toFixed(0)} KB）`;
      showToast('已建立資料備份');
    } catch (err) {
      showToast(err.message);
    }
  });

  // 相片紀錄表
let photoEntries = [];

function photoStorageKey() {
  return selectedCase ? `case:${selectedCase.caseId}:photos` : '';
}

async function loadPhotoEntries() {
  if (!selectedCase) { photoEntries = []; return; }
  try {
    const rec = await call('case.field.get', { caseId: selectedCase.caseId, field: 'photos' });
    photoEntries = rec?.value ? JSON.parse(rec.value) : [];
  } catch { photoEntries = []; }
}

async function savePhotoEntries() {
  if (!selectedCase) return;
  await call('case.field.set', { caseId: selectedCase.caseId, field: 'photos', value: JSON.stringify(photoEntries) });
}

function renderPhotoEntries() {
  const container = document.getElementById('photo-entries-container');
  if (!container) return;
  container.replaceChildren();
  const folderEl = document.getElementById('photos-folder-path');
  if (folderEl && selectedCase) folderEl.textContent = `case_files/${selectedCase.caseId}/photos`;

  if (!selectedCase) {
    const p = document.createElement('p');
    p.style.color = 'var(--gray-500)';
    p.textContent = '請先開啟案件。';
    container.append(p);
    return;
  }

  photoEntries.forEach((entry, index) => {
    const card = document.createElement('div');
    card.style.cssText = 'border: 1px solid var(--gray-200); border-radius: var(--radius); padding: 0.75rem; margin-bottom: 0.75rem; background: var(--gray-50);';
    card.innerHTML = `
      <div style="display: flex; align-items: center; gap: 0.5rem; margin-bottom: 0.5rem;">
        <strong>照片編號 ${index + 1}</strong>
        <span style="font-size: 0.8rem; color: var(--gray-500);">${escapeHtml(entry.fileName)}</span>
        <span style="flex: 1;"></span>
        <button type="button" class="btn-secondary btn-photo-remove" data-index="${index}" style="padding: 0.2rem 0.5rem; font-size: 0.8rem; color: var(--danger, #dc2626);">移除</button>
      </div>
      <div style="display: flex; gap: 0.5rem; margin-bottom: 0.5rem;">
        <input type="text" class="form-control photo-time" data-index="${index}" placeholder="時間（例：115年09月12日）" value="${escapeHtml(entry.time ?? '')}" aria-label="相片時間">
        <input type="text" class="form-control photo-place" data-index="${index}" placeholder="地點" value="${escapeHtml(entry.place ?? '')}" aria-label="相片地點">
      </div>
      <input type="text" class="form-control photo-desc" data-index="${index}" placeholder="說明（例：報案人稱該紅圈中的男子…）" value="${escapeHtml(entry.description ?? '')}" aria-label="相片說明">
    `;
    container.append(card);
  });

  container.querySelectorAll('.photo-time,.photo-place,.photo-desc').forEach(input => {
    input.addEventListener('change', async () => {
      const i = parseInt(input.dataset.index, 10);
      if (input.classList.contains('photo-time')) photoEntries[i].time = input.value.trim();
      if (input.classList.contains('photo-place')) photoEntries[i].place = input.value.trim();
      if (input.classList.contains('photo-desc')) photoEntries[i].description = input.value.trim();
      try { await savePhotoEntries(); showToast('相片紀錄已保存'); } catch (err) { showToast(err.message); }
    });
  });
  container.querySelectorAll('.btn-photo-remove').forEach(btn => {
    btn.addEventListener('click', async () => {
      photoEntries.splice(parseInt(btn.dataset.index, 10), 1);
      try { await savePhotoEntries(); renderPhotoEntries(); showToast('已移除相片紀錄'); } catch (err) { showToast(err.message); }
    });
  });

  if (photoEntries.length === 0) {
    const p = document.createElement('p');
    p.style.color = 'var(--gray-500)';
    p.textContent = '尚無相片紀錄；將照片放入 photos 子資料夾後按「掃描照片」。';
    container.append(p);
  }
}

// 條陳格式編輯：載入現值 → 儲存 → 還原預設
  const TPL_FIELDS = [
    { setting: 'brief_tpl_acceptance', elId: 'tpl-acceptance', slotKey: '受理條陳' },
    { setting: 'brief_tpl_solved_victim', elId: 'tpl-solved-victim', slotKey: '破獲條陳-有被害人版' },
    { setting: 'brief_tpl_solved_novictim', elId: 'tpl-solved-novictim', slotKey: '破獲條陳-無被害人版' },
  ];
  document.getElementById('btn-save-brief-templates')?.addEventListener('click', async () => {
    try {
      let savedCount = 0;
      for (const f of TPL_FIELDS) {
        const el = document.getElementById(f.elId);
        if (!el) continue;
        await call('settings.set', { key: f.setting, value: el.value });
        savedCount++;
      }
      await loadBriefTemplates();
      const status = document.getElementById('brief-tpl-status');
      if (status) status.textContent = `已儲存 ${savedCount} 個條陳格式；重開案件即套用。`;
      showToast('條陳格式已儲存');
    } catch (err) {
      showToast(err.message);
    }
  });
  document.getElementById('btn-scan-photos')?.addEventListener('click', async () => {
    if (!selectedCase) { showToast('請先開啟案件'); return; }
    try {
      const result = await call('photo.scan', { caseId: selectedCase.caseId });
      photoEntries = result.entries;
      renderPhotoEntries();
      showToast(`掃描完成：${result.count} 張照片`);
    } catch (err) {
      showToast(err.message);
    }
  });
  document.getElementById('btn-export-photos-docx')?.addEventListener('click', async () => {
    if (!selectedCase) { showToast('請先開啟案件'); return; }
    if (photoEntries.length === 0) { showToast('沒有相片紀錄可匯出'); return; }
    try {
      const result = await call('photo.export', { caseId: selectedCase.caseId });
      showToast(`相片紀錄表已匯出：${result.fileName}（v${result.versionNumber}）`);
    } catch (err) {
      showToast(err.message);
    }
  });
  document.getElementById('btn-reset-brief-templates')?.addEventListener('click', async () => {
    for (const f of TPL_FIELDS) {
      const el = document.getElementById(f.elId);
      if (el) el.value = BUILTIN_TEMPLATES[f.slotKey];
    }
    const status = document.getElementById('brief-tpl-status');
    if (status) status.textContent = '已還原為預設格式（尚未儲存；按「儲存條陳格式」生效）。';
  });
}

// 啟動載入
document.addEventListener('DOMContentLoaded', async () => {
  initEventListeners();
  initBriefEditing();
  await loadBriefTemplates();
  switchView('overview');
});
