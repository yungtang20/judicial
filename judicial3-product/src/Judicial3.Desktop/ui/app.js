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
  // AI 生成（analysis/questions）實測需要 30–90 秒（reasoning 模型）；一般命令 15 秒足夠。
  const timeoutMs = (command === 'analysis.generate' || command === 'questions.generate' || command === 'ai.test_connection') ? 300000 : 15000;
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => {
      pending.delete(requestId);
      uncertain = true;
      reject(new Error('操作逾時；結果可能已保存。請關閉並重啟程式核對後再操作。'));
    }, timeoutMs);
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
  // 案件總覽已移除：程式一律停留在案件工作台；案件切換用左上角下拉選單
  const caseView = document.getElementById('view-case');
  if (caseView) caseView.hidden = false;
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

  if (tabKey === 'system-settings') {
    if (!settingsLoaded) {
      loadSystemSettings();
      loadBriefTemplateEditors();
      loadAiSettings();
    }
    void loadBackupList();
  }
  if (tabKey === 'photos' && selectedCase) renderPhotoEntries();
}

// 載入案件下拉選單（取代案件總覽）
async function loadOverviewCases(filterKeyword = '') {
  try {
    currentCases = await call('case.list');
    const selector = document.getElementById('case-selector');
    if (!selector) return;
    const previous = selectedCase ? selectedCase.caseId : selector.value;
    selector.replaceChildren();

    const placeholder = document.createElement('option');
    placeholder.value = '';
    placeholder.textContent = '— 選擇案件 —';
    selector.append(placeholder);

    const sorted = [...currentCases].sort((a, b) => new Date(b.updatedAt) - new Date(a.updatedAt));
    sorted.forEach(c => {
      const opt = document.createElement('option');
      opt.value = c.caseId;
      const stage = stageMeta(c.stage);
      opt.textContent = `${c.name}（${stage.label}）`;
      if (c.caseId === previous) opt.selected = true;
      selector.append(opt);
    });

    if (!selectedCase && sorted.length > 0) {
      await selectAndOpenCase(sorted[0]);
    }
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

// 備份清單：只列本程式產生的備份檔名（檔案路徑不會從前端送出）
async function loadBackupList() {
  const select = document.getElementById('restore-backup-select');
  const status = document.getElementById('restore-status');
  try {
    const backups = await call('backup.list', {});
    if (select) {
      select.replaceChildren();
      for (const backup of backups) {
        const option = document.createElement('option');
        option.value = backup.fileName;
        option.textContent = `${backup.fileName}（${(backup.bytes / 1024).toFixed(0)} KB，${backup.sha256.slice(0, 12)}…）`;
        select.append(option);
      }
    }
    if (status) {
      status.textContent = backups.length
        ? `可還原備份 ${backups.length} 份；還原只寫入你選擇的空資料夾，原資料庫與原目錄不會被修改。`
        : '目前沒有本程式產生的備份；請先按「建立資料備份」。';
    }
  } catch (err) {
    if (status) status.textContent = `讀取備份清單失敗：${err.message}`;
  }
}

// 還原：備份檔名或外部檔案由後端解析／對話框選擇，目標資料夾一律由對話框選擇
async function runRestore(command, parameters) {
  const status = document.getElementById('restore-status');
  if (status) status.textContent = '還原中…請在對話框選擇還原目標資料夾。';
  try {
    const result = await call(command, parameters);
    if (result?.cancelled) {
      if (status) status.textContent = '已取消還原；未寫入任何檔案。';
      return;
    }
    if (status) status.textContent = `已還原到 ${result.targetDirectory}（SHA-256 ${result.sha256.slice(0, 12)}…）；原資料庫與原目錄未被修改。`;
    showToast('還原完成');
  } catch (err) {
    if (status) status.textContent = `還原失敗：${err.message}`;
    showToast(err.message);
  }
}

// AI 設定（Gemini / NVIDIA）：載入現值；Key 只以 DPAPI 存於本機，不回傳明文
async function loadAiSettings() {
  try {
    const s = await call('ai.get_settings', {});
    const providerSelect = document.getElementById('ai-provider-select');
    const modelInput = document.getElementById('ai-model-input');
    if (providerSelect) providerSelect.value = s.provider;
    if (modelInput) modelInput.value = s.model;
    const status = document.getElementById('ai-settings-status');
    if (status) status.textContent = s.hasKey ? `目前提供者：${s.provider}｜模型：${s.model}｜API Key：已設定` : `目前提供者：${s.provider}｜模型：${s.model}｜API Key：未設定`;
  } catch (err) {
    const status = document.getElementById('ai-settings-status');
    if (status) status.textContent = `讀取 AI 設定失敗：${err.message}`;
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
    renderBriefOutput();
    renderAiSourcePreview();

    renderSources();
    renderParticipants();
    renderAnalyses();

    // 流程輔助：有已確認分析時顯示「下一步」與標題列匯出按鈕
    const hasConfirmed = currentAnalyses.some(d => d.state === 'Confirmed');
    const nextBtn = document.getElementById('btn-next-to-interview');
    const headerExport = document.getElementById('btn-export-brief-header');
    if (nextBtn) nextBtn.hidden = !hasConfirmed;
    if (headerExport) headerExport.hidden = !hasConfirmed;
    renderQuestionsAndAnswers();
    await renderTransferList();
    const scan = await scanFiles(caseId);
    applyStage(scan ? scan.stage : null);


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
    li.textContent = `來源 ${s.revision}｜${s.recordedAt}｜${s.text}`;
    ul.append(li);
  });
  container.append(ul);
}

// 渲染條陳輸出（唯讀顯示已確認條陳）
function renderBriefOutput() {
  const output = document.getElementById('brief-output');
  const meta = document.getElementById('brief-output-meta');
  if (!output || !meta) return;
  // T04③：輸出面板依目前檢視的槽位過濾，避免跨槽位串流（破獲頁顯示到受理條陳）
  const slotSelect = document.getElementById('brief-slot-select');
  const slot = slotSelect ? slotSelect.value : 'Acceptance';
  const slotLabel = slot === 'Solved' ? '破獲條陳' : '受理條陳';
  const confirmed = currentBriefs.filter(b => b.state === 'Confirmed' && b.slot === slot);
  if (confirmed.length === 0) {
    output.textContent = `尚未有已確認${slotLabel}。請在「案件資料」頁籤保存條陳草稿，並按「確認條陳」。`;
    meta.textContent = `尚未有已確認${slotLabel}。`;
    return;
  }
  const latest = confirmed[confirmed.length - 1];
  output.textContent = latest.sections.map(sec => sec.text).join('\n\n');
  meta.textContent = `條陳版本 ${latest.sourceRevision}｜狀態：已確認｜槽位：${slot}`;
}

// 渲染 AI 來源預覽（顯示最新案情摘要，供 AI 生成引用）
function renderAiSourcePreview() {
  const preview = document.getElementById('ai-source-preview');
  if (!preview) return;
  if (currentSources.length === 0) {
    preview.textContent = '尚未載入案情。請先在「來源與事實」頁籤輸入案情並按「保存案情」。';
    return;
  }
  const latest = currentSources[currentSources.length - 1];
  preview.textContent = latest.text || '';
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
    const latest = confirmed[confirmed.length - 1];
    text = latest.sections.map(s => s.text).join('\n\n');
  } else {
    text = await assembleBriefFromTemplate(slot);
  }
  preview.textContent = text;
}

// 條陳模板：來源為 DB 設定（brief_tpl_* 三鍵），未設定時用 BUILTIN_TEMPLATES 內建；不讀外部檔
let briefTemplates = null;

const TPL_FIELDS = [
  { setting: 'brief_tpl_acceptance', elId: 'tpl-acceptance', slotKey: '受理條陳' },
  { setting: 'brief_tpl_solved_victim', elId: 'tpl-solved-victim', slotKey: '破獲條陳-有被害人版' },
  { setting: 'brief_tpl_solved_novictim', elId: 'tpl-solved-novictim', slotKey: '破獲條陳-無被害人版' },
];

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

// 依使用者固定格式組裝條陳；格式來源：DB 設定 brief_tpl_* 或 BUILTIN_TEMPLATES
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

// 渲染當事人// 渲染當事人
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

// F-08：移送書（Transfer 槽位）版本清單；版本只追加，顯示版本號／檔名／SHA-256 前 12 碼
async function renderTransferList() {
  const el = document.getElementById('transfer-list');
  if (!el || !selectedCase) return;
  try {
    const versions = await call('document.list', { caseId: selectedCase.caseId });
    const transfers = versions.filter(v => v.slot === 'Transfer');
    if (transfers.length === 0) { el.textContent = '尚未登記移送書版本。'; return; }
    el.textContent = transfers
      .sort((a, b) => a.versionNumber - b.versionNumber)
      .map(v => `v${v.versionNumber}｜${v.fileName}｜sha256 ${String(v.sha256).slice(0, 12)}…${v.isActive ? '｜當前有效' : ''}`)
      .join('；');
  } catch { el.textContent = '版本清單載入失敗。'; }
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
    // 票 03 F-03：問句過期時明示回答仍保留，不得讓使用者誤認回答被清除。
    const staleNotice = q.review === 'Stale' && answers.length > 0
      ? '<div style="margin-top: 0.35rem; font-size: 0.8rem; color: var(--warning, #b45309);">問句已過期，回答仍保留</div>'
      : '';
    const answerItems = answers.map(a =>
      `<div style="margin-top: 0.35rem; padding: 0.35rem 0.5rem; background: var(--gray-100); border-radius: 4px;"><strong>回答：</strong>${escapeHtml(a.text)}<br><small style="color:var(--gray-500)">${new Date(a.recordedAt).toLocaleString()}</small></div>`
    ).join('');
    box.innerHTML = `
      <div style="display: flex; justify-content: space-between; align-items: center; gap: 0.5rem;">
        <strong>問句：</strong>${escapeHtml(q.text)}
        <span class="badge ${stateClass}">${reviewLabel}</span>
      </div>
      <small style="color:var(--gray-500)">目的：${escapeHtml(q.purpose)}</small>
      ${staleNotice}
      ${answerItems}
      ${q.review === 'Draft' ? '<button type="button" class="btn-secondary btn-qa-confirm" data-qid="' + q.id + '" style="margin-top: 0.4rem; font-size: 0.8rem;">人工確認問句</button>' : ''}
      ${q.review === 'Confirmed' ? '<div style="display: flex; gap: 0.5rem; margin-top: 0.4rem;"><input type="text" class="form-control qa-answer-input" data-qid="' + q.id + '" placeholder="實際回答" aria-label="實際回答"><button type="button" class="btn-secondary btn-qa-answer" data-qid="' + q.id + '" style="font-size: 0.8rem;">記錄回答</button></div>' : ''}
      ${q.review === 'Draft' ? '<div style="display: flex; gap: 0.5rem; margin-top: 0.4rem; align-items: center;"><input type="text" class="form-control qa-answer-pending-input" data-qid="' + q.id + '" placeholder="問句需先人工確認" aria-label="實際回答（待確認）" title="問句需先人工確認" disabled><button type="button" class="btn-secondary qa-answer-pending" data-qid="' + q.id + '" style="font-size: 0.8rem;" title="問句需先人工確認" disabled>待確認</button></div>' : ''}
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
  document.getElementById('btn-stat-create')?.addEventListener('click', openCreateModal);
  document.getElementById('btn-workspace-create')?.addEventListener('click', openCreateModal);

  // 案件切換下拉選單
  document.getElementById('case-selector')?.addEventListener('change', async (e) => {
    const caseId = e.target.value;
    if (!caseId) return;
    const target = currentCases.find(c => c.caseId === caseId);
    if (target) await selectAndOpenCase(target);
  });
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
        const renameResult = await call('case.rename', { caseId: selectedCase.caseId, name: newName });
        selectedCase = { ...selectedCase, name: newName };
        saved.push('案件名稱');
        // v8 §4：遮蔽規則未核定的姓名情境（單字／複姓等）顯示 NAME_PENDING 待人工確認（持久提示＋toast）。
        const nameHint = document.getElementById('name-pending-hint');
        if (nameHint) nameHint.hidden = !renameResult?.namePending;
        if (renameResult?.namePending) showToast('NAME_PENDING：此姓名的遮蔽格式待人工確認（單字／複姓／外文規則未核定）。');
        // R-09 F-04：更名後顯示名稱歷史（含建立時首名），證明「更名只動名稱並留歷史」。
        try {
          const history = await call('case.name_history', { caseId: selectedCase.caseId });
          const histEl = document.getElementById('name-history');
          if (histEl) { histEl.textContent = `名稱歷史：${history.map(h => h.name).join(' → ')}`; histEl.hidden = false; }
        } catch { /* 歷史載入失敗不阻斷更名 */ }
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
      // 空白＝該角色本次不變更（欄位於開啟彈窗時以最新人物預填；尚未建立人物時為空）。
      for (const item of requested) {
        if (item.name.length > 200) { showToast(`${item.label}需為 1 至 200 字`); return; }
        if (!item.name) continue;
        const current = latestParticipant(item.role);
        if (current && current.name === item.name) continue;
        await call('participant.add', { caseId: selectedCase.caseId, name: item.name, role: item.role, aliases: [] });
        saved.push(item.label);
      }

      modalEdit.hidden = true;
      if (saved.length === 0) { showToast('沒有需要寫入的變更。'); return; }
      showToast(`${saved.join('、')}已保存。`);
      await reloadCaseDetails(selectedCase.caseId);
      // 更名後同步頁首標題與案件下拉選單（reloadCaseDetails 只重載子項目，不動名稱顯示）
      const displayNameEl = document.getElementById('case-display-name');
      if (displayNameEl) displayNameEl.textContent = `${selectedCase.name}（${selectedCase.caseId}）`;
      await loadOverviewCases();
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
      await loadOverviewCases();
      if (currentCases.length > 0) {
        await selectAndOpenCase(currentCases[0]);
      } else {
        document.getElementById('case-display-name').textContent = '尚未選擇案件';
      }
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
  document.getElementById('btn-export-brief-docx')?.addEventListener('click', async () => {
    if (!selectedCase) { showToast('請先開啟案件'); return; }
    try {
      const briefs = await call('brief.list', { caseId: selectedCase.caseId });
      const confirmed = briefs.filter(b => b.state === 'Confirmed');
      if (confirmed.length === 0) {
        showToast('沒有已人工確認的條陳；請先在分析頁籤建立並確認草稿。');
        return;
      }
      // 匯出目前檢視的槽位（票 07 F-01 修正）：不得固定取 confirmed[0]，否則破獲條陳永遠無法匯出。
      const slotSelect = document.getElementById('brief-slot-select');
      const currentSlot = slotSelect ? slotSelect.value : 'Acceptance';
      const target = confirmed.find(b => b.slot === currentSlot);
      if (!target) {
        showToast(`目前槽位沒有已人工確認的條陳；請先保存並確認。`);
        return;
      }
      const exported = await call('document.export', { caseId: selectedCase.caseId, slot: target.slot, briefId: target.id });
      showToast(`已匯出 Word：${exported.fileName}（v${exported.versionNumber}，sha256 ${exported.sha256.slice(0, 12)}…）`);
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      showToast(err.message);
    }
  });

  document.getElementById('btn-export-brief-header')?.addEventListener('click', async () => {
    document.getElementById('btn-export-brief-docx')?.click();
  });

  // 條陳編輯：編輯預覽文字後顯示「保存條陳」；保存建立草稿版本，人工確認另設
  const briefPreview = document.getElementById('brief-preview');
  const saveBriefBtn = document.getElementById('btn-save-brief');
  const slotSelectEl = document.getElementById('brief-slot-select');
  let lastBriefSlot = slotSelectEl ? slotSelectEl.value : 'Acceptance';
  slotSelectEl?.addEventListener('change', () => {
    if (briefDirty) {
      // T04③：未存修改切換槽位會覆蓋預覽 → 阻止切換、保留目前編輯內容
      slotSelectEl.value = lastBriefSlot;
      showToast('有未保存的條陳修改；先「保存條陳」再切換槽位。');
      return;
    }
    lastBriefSlot = slotSelectEl.value;
    void renderBriefPreview();
    renderBriefOutput();
  });
  if (briefPreview && saveBriefBtn) {
    briefPreview.addEventListener('input', () => {
      briefDirty = true;
      saveBriefBtn.hidden = false;
    });
    saveBriefBtn.addEventListener('click', async () => {
      if (!selectedCase) { showToast('請先開啟案件'); return; }
      // T04①：保存內容保留原空白與換行（不 trim）；僅拒絕全空白
      const text = briefPreview.textContent ?? '';
      if (!text.trim()) { showToast('條陳內容不可空白'); return; }
      const revision = currentSources.length ? currentSources[currentSources.length - 1].revision : 0;
      if (revision <= 0) { showToast('請先保存案情，條陳需引用來源版本。'); return; }
      try {
        await call('brief.add', {
          caseId: selectedCase.caseId,
          slot: lastBriefSlot,
          revision,
          sections: briefTextToSections(text),
        });
        briefDirty = false;
        saveBriefBtn.hidden = true;
        showToast('條陳已建立草稿版本（未確認）');
        await reloadCaseDetails(selectedCase.caseId);
      } catch (err) {
        showToast(err.message);
      }
    });
  }

  // T04②：人工確認鈕——把目前槽位最新草稿轉 Confirmed
  document.getElementById('btn-confirm-brief')?.addEventListener('click', async () => {
    if (!selectedCase) { showToast('請先開啟案件'); return; }
    const drafts = currentBriefs.filter(b => b.state === 'Draft' && b.slot === lastBriefSlot);
    if (drafts.length === 0) { showToast('沒有可確認的草稿；請先在「案件資料」頁籤保存條陳。'); return; }
    const target = drafts[drafts.length - 1];
    try {
      await call('brief.review', { caseId: selectedCase.caseId, briefId: target.id, approve: true });
      showToast('條陳已確認');
      await reloadCaseDetails(selectedCase.caseId);
      renderBriefOutput();
    } catch (err) {
      showToast(err.message);
    }
  });

  // T04①：複製預覽目前內容（不需保存、空白換行不 trim）
  document.getElementById('btn-copy-brief')?.addEventListener('click', async () => {
    if (!selectedCase) { showToast('請先開啟案件'); return; }
    const current = briefPreview?.innerText ?? '';
    if (!current.trim() || current.trim() === '尚未選擇案件') { showToast('沒有可複製的條陳內容'); return; }
    try {
      await navigator.clipboard.writeText(current);
      showToast('條陳已複製到剪貼簿');
    } catch {
      const ta = document.createElement('textarea');
      ta.value = current;
      document.body.append(ta);
      ta.select();
      document.execCommand('copy');
      ta.remove();
      showToast('條陳已複製到剪貼簿');
    }
  });

  // 下一步：分析確認後前往詢問筆錄
  document.getElementById('btn-next-to-interview')?.addEventListener('click', () => {
    switchTab('interview');
  });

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





  // AI 生成分析草稿：以最新案情摘要送出，假名化後出站
  document.getElementById('btn-ai-generate')?.addEventListener('click', async () => {
    if (!selectedCase) { showToast('請先開啟案件'); return; }
    if (currentSources.length === 0) { showToast('尚無案情，請先在「來源與事實」輸入並保存案情'); return; }
    const latestRev = currentSources[currentSources.length - 1].revision;
    const status = document.getElementById('ai-generate-status');
    const btn = document.getElementById('btn-ai-generate');
    try {
      if (btn) { btn.disabled = true; btn.textContent = '生成中…（約需數秒到數十秒）'; }
      if (status) status.textContent = 'AI 生成中，先假名化再出站…';
      await call('analysis.generate', { caseId: selectedCase.caseId, revision: latestRev, text: currentSources[currentSources.length - 1].text });
      showToast('AI 分析草稿已產生');
      if (status) status.textContent = 'AI 生成會先將來源文字假名化後出站；虛構案件直接允許，真實案件須機關核准。結果僅為草稿，必須人工確認。';
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      showToast(err.message);
      if (status) status.textContent = `生成失敗：${err.message}`;
    } finally {
      if (btn) { btn.disabled = false; btn.textContent = '🤖 AI 生成分析草稿'; }
    }
  });

  // F-06：AI 問句生成（questions.generate）UI 入口；草稿一律經人工確認。
  document.getElementById('btn-ai-generate-questions')?.addEventListener('click', async () => {
    if (!selectedCase) { showToast('請先開啟案件'); return; }
    if (currentParticipants.length === 0) { showToast('尚無人物，請先加入參與者'); return; }
    if (currentSources.length === 0) { showToast('尚無案情，請先輸入並保存案情'); return; }
    const latestRev = currentSources[currentSources.length - 1].revision;
    const status = document.getElementById('ai-questions-status');
    const btn = document.getElementById('btn-ai-generate-questions');
    try {
      if (btn) { btn.disabled = true; btn.textContent = '生成中…（約需數秒到數十秒）'; }
      if (status) status.textContent = 'AI 問句生成中，先假名化再出站…';
      await call('questions.generate', { caseId: selectedCase.caseId, revision: latestRev, text: currentSources[currentSources.length - 1].text });
      showToast('AI 問句草稿已產生');
      if (status) status.textContent = 'AI 問句草稿已產生並寫入下方清單（草稿狀態）；逐題人工確認後始可使用。';
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      showToast(err.message);
      if (status) status.textContent = `生成失敗：${err.message}`;
    } finally {
      if (btn) { btn.disabled = false; btn.textContent = '🤖 AI 生成問句草稿'; }
    }
  });

  // 複製條陳輸出到剪貼簿
  document.getElementById('btn-copy-brief-output')?.addEventListener('click', async () => {
    const output = document.getElementById('brief-output');
    const text = output?.textContent?.trim() ?? '';
    if (!text || text.startsWith('尚未')) { showToast('沒有可複製的條陳內容'); return; }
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

  // 登記移送書版本
  document.getElementById('btn-register-transfer')?.addEventListener('click', async () => {
    if (!selectedCase) { showToast('請先開啟案件'); return; }
    const input = document.getElementById('transfer-file-name');
    const fileName = input?.value.trim() ?? '';
    if (!fileName) { showToast('請輸入移送書檔名'); return; }
    try {
      await call('document.register_transfer', { caseId: selectedCase.caseId, fileName });
      input.value = '';
      showToast('移送書版本已登記');
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      showToast(err.message);
    }
  });

  document.getElementById('btn-create-backup')?.addEventListener('click', async () => {
    try {
      const result = await call('backup.create', {});
      const status = document.getElementById('system-settings-status');
      if (status) status.textContent = `備份已建立：${result.backupPath}（${(result.bytes / 1024).toFixed(0)} KB）`;
      showToast('已建立資料備份');
      await loadBackupList();
    } catch (err) {
      showToast(err.message);
    }
  });

  // 備份還原：清單與還原流程在頂層 loadBackupList／runRestore；此處只註冊按鈕
  document.getElementById('btn-restore-refresh')?.addEventListener('click', () => { void loadBackupList(); });

  document.getElementById('btn-restore-selected')?.addEventListener('click', async () => {
    const fileName = document.getElementById('restore-backup-select')?.value;
    if (!fileName) { showToast('尚無可還原的備份'); return; }
    await runRestore('backup.restore', { backupFile: fileName });
  });

  document.getElementById('btn-restore-from-file')?.addEventListener('click', async () => {
    await runRestore('backup.restore_from_file', {});
  });

  // AI 設定（Gemini / NVIDIA）：載入在頂層 loadAiSettings；此處註冊儲存／測試／清除
  document.getElementById('btn-ai-save')?.addEventListener('click', async () => {
    const status = document.getElementById('ai-settings-status');
    try {
      const provider = document.getElementById('ai-provider-select')?.value ?? 'Gemini';
      const model = document.getElementById('ai-model-input')?.value.trim() ?? '';
      const apiKey = document.getElementById('ai-key-input')?.value ?? '';
      const result = await call('ai.save_settings', { provider, model, apiKey });
      document.getElementById('ai-key-input').value = '';
      if (status) status.textContent = `已儲存：${result.provider}｜${result.model}${result.keySaved ? '｜Key 已以 DPAPI 加密儲存' : result.hasKey ? '｜Key 維持原設定' : '｜尚未設定 Key'}`;
      showToast('已儲存 AI 設定');
    } catch (err) {
      if (status) status.textContent = `儲存失敗：${err.message}`;
      showToast(err.message);
    }
  });

  document.getElementById('btn-ai-test')?.addEventListener('click', async () => {
    const status = document.getElementById('ai-settings-status');
    if (status) status.textContent = '測試連線中…（第一次呼叫約需數秒）';
    try {
      const result = await call('ai.test_connection', {});
      if (status) status.textContent = `連線成功：${result.provider}｜${result.model}`;
      showToast('AI 連線測試成功');
    } catch (err) {
      if (status) status.textContent = `連線失敗：${err.message}`;
      showToast('AI 連線測試失敗');
    }
  });

  document.getElementById('btn-ai-clear-key')?.addEventListener('click', async () => {
    const status = document.getElementById('ai-settings-status');
    try {
      await call('ai.clear_key', {});
      if (status) status.textContent = 'API Key 已清除';
      showToast('已清除 API Key');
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
    card.className = 'photo-card';
    card.innerHTML = `
      <div style="display: flex; align-items: center; gap: 0.5rem;">
        <span class="photo-card-title">照片編號 ${index + 1}</span>
        <span class="hint-text" style="margin: 0;">${escapeHtml(entry.fileName)}</span>
        <span style="flex: 1;"></span>
        <button type="button" class="btn-secondary btn-compact btn-photo-remove" data-index="${index}" style="color: var(--danger, #dc2626);">移除</button>
      </div>
      <div style="display: flex; gap: 0.5rem;">
        <div style="flex: 1;"><label>時間</label><input type="text" class="form-control photo-time" data-index="${index}" placeholder="115年09月12日" value="${escapeHtml(entry.time ?? '')}" aria-label="相片時間"></div>
        <div style="flex: 1;"><label>地點</label><input type="text" class="form-control photo-place" data-index="${index}" placeholder="地點" value="${escapeHtml(entry.place ?? '')}" aria-label="相片地點"></div>
      </div>
      <label>說明</label>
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
window.addEventListener('error', e => { document.title = 'JSERR: ' + e.message; });
document.addEventListener('unhandledrejection', e => { document.title = 'PROMISE_ERR: ' + (e.reason && e.reason.message || e.reason); });
document.addEventListener('DOMContentLoaded', async () => {
  initEventListeners();

  await loadBriefTemplates();
  switchView('case');
  await loadOverviewCases();
});
