'use strict';

const pending = new Map();
let currentCases = [];
let selectedCase = null;
let currentSources = [];
let currentParticipants = [];
let currentFacts = [];
let currentReporterClaims = [];
let currentCandidates = [];
let currentCandidateHistory = [];
let currentAnalyses = [];
let currentQuestions = [];
let currentAnswers = [];
let currentBriefs = [];
let caseFields = {};
let briefDirty = false;
let busy = false;
let currentAnalysisRuns = [];
let currentFollowUp = { exists: false };
let currentIssues = [];
let currentGaps = [];
let currentEvidenceEvents = [];
let currentEvidenceElements = [];
let pendingEgress = null;
let egressGeneration = 0;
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
const SETTING_KEYS = ['unit', 'phone', 'fax', 'address', 'officer_title', 'officer_name', 'email'];

// IPC 通訊
function call(command, parameters = {}) {
  const requestId = crypto.randomUUID();
  // AI 送出（ai.send，provider 推理 30–90 秒）與連線測試需長逾時；預覽（ai.prepare）純本機，15 秒足夠。
  const timeoutMs = (command === 'ai.send' || command === 'ai.test_connection') ? 300000 : 15000;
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

    const sorted = currentCases.toSorted((a, b) => new Date(b.updatedAt) - new Date(a.updatedAt));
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
  // 欄位映射與法源清單載入器尚未移植；不得以未定義函式讓整個設定頁失敗。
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

// AI 設定（Gemini / NVIDIA）：Key 僅在目前行程記憶體中，不回傳明文。
async function loadAiSettings() {
  try {
    const s = await call('ai.get_settings', {});
    const provider = s.activeProvider ?? s.provider ?? 'Gemini';
    const model = s.activeModel ?? s.model ?? '';
    const providerSelect = document.getElementById('ai-provider-select');
    const modelInput = document.getElementById('ai-model-input');
    if (providerSelect) providerSelect.value = provider;
    if (modelInput) modelInput.value = model;
    const status = document.getElementById('ai-settings-status');
    if (status) status.textContent = s.hasKey ? `目前提供者：${provider}｜模型：${model}｜API Key：已設定` : `目前提供者：${provider}｜模型：${model}｜API Key：未設定`;
  } catch (err) {
    const status = document.getElementById('ai-settings-status');
    if (status) status.textContent = `讀取 AI 設定失敗：${err.message}`;
  }
}

// 開啟案件主畫面
async function selectAndOpenCase(caseItem) {
  if (pendingEgress || selectedCase?.caseId !== caseItem.caseId) void cancelEgress();
  selectedCase = caseItem;
  switchView('case');

  // 更新標題與中繼資料
  const displayName = document.getElementById('case-display-name');
  const displayMeta = document.getElementById('case-display-meta');
  const displayFolder = document.getElementById('display-folder-path');

  const formattedTitle = `${caseItem.name}（${caseItem.caseId}）`;
  displayName.textContent = formattedTitle;
  displayMeta.textContent = `案件編號：${caseItem.caseId} ｜ 資料版本：${caseItem.revision ?? 0} ｜ 最後更新：${formatUpdatedAt(caseItem.updatedAt)}`;
  if (displayFolder) displayFolder.textContent = `case_files/${caseItem.caseId}/`;

  applyStage(caseItem.stage);

  // 案件資料變動後：顯示分析／問句過期提示
  try {
    const staleRuns = (currentAnalysisRuns || []).filter(r => r.isStale);
    const staleBriefs = (currentBriefs || []).filter(b => b.state === 'Stale');
    const staleQuestions = (currentQuestions || []).filter(q => q.review === 'Stale');
    const hints = [];
    if (staleRuns.length > 0) hints.push(staleRuns.length + ' 筆元素級分析已過期');
    if (staleBriefs.length > 0) hints.push(staleBriefs.length + ' 份條陳已過期');
    if (staleQuestions.length > 0) hints.push(staleQuestions.length + ' 題問句已過期');
    const status = document.getElementById('case-display-meta');
    if (status && hints.length > 0) {
      status.textContent += ' ｜ ' + hints.join('；') + '（來源變更後需重新分析）';
    }
  } catch {}

  // 預設切至案件資料頁籤
  switchTab('case-data');

  // 載入子項目
  await reloadCaseDetails(caseItem.caseId);
}

// 重新整理案件細節與資料
async function reloadCaseDetails(caseId) {
  try {
    // Top-1：各子項目讀取彼此獨立，改為並行發出（宿主訊息派送仍序列化，加速上限見
    // docs/audit-20261211/BASELINE_AND_PERFORMANCE.md 第 9 節）。失敗語意與舊版一致：
    // 必要呼叫任一失敗即 throw 至外層 catch 且不做部分指派；可選呼叫失敗以預設值取代。
    const optional = async (produce, fallback) => {
      try { return await produce(); } catch { return fallback; }
    };
    const fields = ['accept_date', 'offense', 'handler'];
    const [
      sources, participants, facts, reporterClaims, candidatePair,
      analyses, questions, answers, briefs, analysisRuns, followUp,
      issues, gaps, evidenceEvents, evidenceElements,
      globalOfficerResult, fieldResults,
    ] = await Promise.all([
      call('source.list', { caseId }),
      call('participant.list', { caseId }),
      call('fact.list', { caseId }),
      optional(() => call('reporter.list', { caseId }), []),
      optional(async () => [
        await call('candidate.list', { caseId }),
        await call('candidate.history', { caseId }),
      ], [[], []]),
      call('analysis.list', { caseId }),
      call('question.list', { caseId }),
      call('answer.list', { caseId }),
      call('brief.list', { caseId }),
      // 元素級分析 runs（票 02）；STALE 依來源修訂即時標示。端點缺失時不影響既有草稿流。
      optional(async () => (await call('analysis.runs', { caseId }))?.runs ?? [], []),
      optional(() => call('followup.list', { caseId }), { exists: false }),
      call('issue.list', { caseId }),
      call('gap.list', { caseId }),
      call('evidence.event.list', { caseId }),
      call('evidence.element.list', { caseId }),
      // 每案欄位：受理日期／罪名／承辦人員（承辦人員未設定時帶入系統設定的全局承辦警員）
      optional(async () => {
        const officerTitleSetting = await call('settings.get', { key: 'officer_title' });
        const officerNameSetting = await call('settings.get', { key: 'officer_name' });
        return (officerNameSetting?.value || '') + (officerTitleSetting?.value ? '（' + officerTitleSetting.value + '）' : '');
      }, ''),
      Promise.all(fields.map(field => optional(() => call('case.field.get', { caseId, field }), null))),
    ]);
    currentSources = sources;
    currentParticipants = participants;
    currentFacts = facts;
    currentReporterClaims = reporterClaims;
    [currentCandidates, currentCandidateHistory] = candidatePair;
    currentAnalyses = analyses;
    currentQuestions = questions;
    currentAnswers = answers;
    currentBriefs = briefs;
    currentAnalysisRuns = analysisRuns;
    currentFollowUp = followUp;
    currentIssues = issues;
    currentGaps = gaps;
    currentEvidenceEvents = evidenceEvents;
    currentEvidenceElements = evidenceElements;
    caseFields = {};
    fields.forEach((field, index) => {
      caseFields[field] = fieldResults[index]?.value ?? '';
    });
    if (!caseFields.handler && globalOfficerResult) caseFields.handler = globalOfficerResult;

    await renderBriefPreview();
    renderBriefOutput();
    renderAiSourcePreview();

    renderSources();
    renderParticipants();
    renderFacts();
    renderReporterClaims();
    renderCandidates();
    renderAnalyses();
    renderOfflineResearchControls();
    renderAnalysisRuns();
    renderFollowUp();
    renderCoreIssues();
    renderEvidenceEvents();

    // 流程輔助：有已確認分析時顯示「下一步」按鈕
    const hasConfirmed = currentAnalyses.some(d => d.state === 'Confirmed');
    const nextBtn = document.getElementById('btn-next-to-interview');
    if (nextBtn) nextBtn.hidden = !hasConfirmed;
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
    const kind = s.kind === 'Statement' ? '陳述' : s.kind === 'Narrative' ? '敘事' : '';
    li.textContent = `來源 ${s.revision}${kind ? `｜${kind}` : ''}｜${s.recordedAt}｜${s.text}`;
    ul.append(li);
  });
  container.append(ul);
}

const FACT_KIND_LABEL = { KnownFact: '已知事實', PartyStatement: '當事人陳述', AiInference: 'AI 推論', Unknown: '未分類' };
const FACT_CONFIDENCE_LABEL = { Asserted: '主張', Corroborated: '已補強', Disputed: '有爭議', Unknown: '未知' };
const DISPOSITION_LABEL = { Undecided: '未處分', Adopted: '已採納', Excluded: '已排除', Restored: '已恢復' };

function latestSource() {
  return currentSources.length ? currentSources[currentSources.length - 1] : null;
}

// 只接受逐字出現在最新來源中的引用；回傳命令層要求的座標，找不到則回 null。
function locateQuoteInLatestSource(quote) {
  const source = latestSource();
  if (!source || !quote) return null;
  const start = source.text.indexOf(quote);
  if (start < 0) return null;
  return { sourceId: source.id, revision: source.revision, start, length: quote.length };
}

function excerptAt(sourceId, revision, start, length) {
  const source = currentSources.find(s => s.id === sourceId && s.revision === revision);
  if (!source) return '（來源版本無法讀取）';
  return source.text.slice(start, start + length);
}

function renderFacts() {
  const container = document.getElementById('facts-list');
  if (!container) return;
  container.replaceChildren();
  if (currentFacts.length === 0) {
    container.textContent = '尚無事實紀錄。';
    return;
  }
  for (const fact of currentFacts) {
    const li = document.createElement('li');
    const kind = FACT_KIND_LABEL[fact.kind] ?? fact.kind ?? '未分類';
    const confidence = FACT_CONFIDENCE_LABEL[fact.confidence] ?? fact.confidence;
    const excerpt = fact.sources.length
      ? excerptAt(fact.sources[0].id, fact.sources[0].revision, fact.sources[0].start, fact.sources[0].length)
      : '（無來源）';
    li.textContent = `【${kind}／${confidence}】${fact.text}\n來源：${excerpt}`;
    li.style.whiteSpace = 'pre-wrap';
    li.style.padding = '0.35rem 0';
    li.style.borderBottom = '1px solid var(--gray-100)';
    container.append(li);
  }
}

function renderReporterClaims() {
  const container = document.getElementById('reporter-list');
  const select = document.getElementById('reporter-participant-select');
  if (select) {
    const previous = select.value;
    select.replaceChildren();
    const placeholder = document.createElement('option');
    placeholder.value = '';
    placeholder.textContent = '報案人';
    select.append(placeholder);
    for (const participant of currentParticipants) {
      const option = document.createElement('option');
      option.value = participant.id;
      option.textContent = participant.name;
      select.append(option);
    }
    if (currentParticipants.some(p => p.id === previous)) select.value = previous;
  }
  if (!container) return;
  container.replaceChildren();
  if (currentReporterClaims.length === 0) {
    container.textContent = '尚無報案人主張紀錄。';
    return;
  }
  for (const claim of currentReporterClaims) {
    const li = document.createElement('li');
    const participant = currentParticipants.find(p => p.id === claim.participantId);
    const quote = excerptAt(claim.source.id, claim.source.revision, claim.source.start, claim.source.length);
    li.textContent = `${participant ? participant.name : '未知人物'}主張：${claim.offenseText}\n出處：${quote}`;
    li.style.whiteSpace = 'pre-wrap';
    li.style.padding = '0.35rem 0';
    li.style.borderBottom = '1px solid var(--gray-100)';
    container.append(li);
  }
}

function renderCandidates() {
  const container = document.getElementById('candidate-list');
  const historyContainer = document.getElementById('candidate-history-list');
  if (!container) return;
  container.replaceChildren();
  if (currentCandidates.length === 0) {
    container.textContent = '尚無候選罪名。AI 候選會在分析落庫後出現在此；亦可由人工另行建立。';
  }
  for (const candidate of currentCandidates) {
    const block = document.createElement('div');
    block.style.padding = '0.4rem 0';
    block.style.borderBottom = '1px solid var(--gray-100)';
    const text = document.createElement('p');
    const origin = candidate.origin === 'Ai' ? 'AI 候選' : '人工候選';
    const disposition = DISPOSITION_LABEL[candidate.disposition] ?? candidate.disposition;
    const sources = (candidate.sources ?? []).map(s => excerptAt(s.id, s.revision, s.start, s.length)).join('；');
    text.textContent = `${origin}：${candidate.offense}｜${disposition}\n支持理由：${candidate.reasonsFor || '未提供'}\n反向理由：${candidate.reasonsAgainst || '未提供'}\n來源：${sources || '無'}\n法源與適用版本待人工核對。`;
    text.style.whiteSpace = 'pre-wrap';
    block.append(text);

    const actions = document.createElement('div');
    actions.className = 'input-row';
    const decisions = [];
    if (candidate.disposition !== 'Adopted') decisions.push(['Adopted', '採納']);
    if (candidate.disposition !== 'Excluded') decisions.push(['Excluded', '排除']);
    if (candidate.disposition === 'Excluded') decisions.push(['Restored', '恢復']);
    for (const [value, label] of decisions) {
      const button = document.createElement('button');
      button.type = 'button';
      button.className = 'btn-secondary btn-compact';
      button.textContent = label;
      button.addEventListener('click', () => { void decideCandidate(candidate.id, value); });
      actions.append(button);
    }
    block.append(actions);
    container.append(block);
  }
  if (historyContainer) {
    historyContainer.replaceChildren();
    if (currentCandidateHistory.length === 0) {
      historyContainer.textContent = '尚無人工處分歷史。';
    } else {
      const lines = currentCandidateHistory.map(record => {
        const candidate = currentCandidates.find(c => c.id === record.candidateId);
        return `${candidate ? candidate.offense : record.candidateId}｜${DISPOSITION_LABEL[record.decision] ?? record.decision}｜${record.decidedBy}｜${record.decidedAt}｜${record.reason}`;
      });
      historyContainer.textContent = `人工處分歷史（只追加）：\n${lines.join('\n')}`;
      historyContainer.style.whiteSpace = 'pre-wrap';
    }
  }
}

async function decideCandidate(candidateId, decision) {
  if (!selectedCase) return;
  const decidedBy = window.prompt('承辦人（決策者）', caseFields.handler || '');
  if (!decidedBy) return;
  const reason = window.prompt('決策理由（必填）');
  if (!reason) return;
  try {
    await call('candidate.decide', { caseId: selectedCase.caseId, candidateId, decision, decidedBy, reason });
    await reloadCaseDetails(selectedCase.caseId);
    showToast('已記錄候選罪名處分');
  } catch (err) {
    showToast(`處分失敗：${err.message}`);
  }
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

async function cancelEgress() {
  egressGeneration++;
  const preview = pendingEgress;
  pendingEgress = null;
  const modal = document.getElementById('modal-egress-preview');
  if (modal) modal.hidden = true;
  if (preview) {
    try { await call('ai.cancel', { caseId: preview.caseId, previewId: preview.previewId }); }
    catch (err) { showToast(`無法確認取消：${err.message}`); }
  }
}

async function prepareEgress(kind) {
  if (!selectedCase || currentSources.length === 0) { showToast('請先開啟案件並保存案情'); return; }
  if (kind === 'questions' && currentParticipants.length === 0) { showToast('請先加入參與者'); return; }
  await cancelEgress();
  const generation = egressGeneration;
  const caseId = selectedCase.caseId;
  const revision = currentSources[currentSources.length - 1].revision;
  try {
    const preview = await call('ai.prepare', { caseId, revision, kind });
    if (generation !== egressGeneration || selectedCase?.caseId !== caseId ||
        currentSources[currentSources.length - 1]?.revision !== revision) {
      await call('ai.cancel', { caseId, previewId: preview.previewId });
      return;
    }
    showEgressPreview({ ...preview, caseId }, `案件 ${caseId}｜版本 ${revision}｜${preview.provider}｜${preview.model}｜${kind}`);
  } catch (err) { showToast(`預覽失敗：${err.message}`); }
}

function showEgressPreview(preview, context) {
  pendingEgress = preview;
  document.getElementById('egress-context').textContent = context;
  document.getElementById('egress-payload-text').textContent = preview.egressContent;
  document.getElementById('egress-system-prompt').textContent = preview.systemPrompt;
  document.getElementById('egress-policy-line').textContent = `政策結果：${preview.decision}`;
  document.getElementById('egress-revision').textContent = preview.revision;
  document.getElementById('egress-limitations').textContent = Array.isArray(preview.limitations) && preview.limitations.length
    ? preview.limitations.join(' ') : '自動遮蔽範圍未知；請逐字檢查本次外傳內容。';
  document.getElementById('egress-sha').textContent = preview.payloadSha256;
  const tokenList = document.getElementById('egress-token-list');
  tokenList.replaceChildren();
  for (const item of preview.tokens) {
    const li = document.createElement('li');
    li.textContent = `${item.token}：${item.original}`;
    tokenList.append(li);
  }
  const fields = document.getElementById('egress-pending-fields');
  fields.textContent = preview.pendingApprovalFields.join('、');
  fields.hidden = preview.pendingApprovalFields.length === 0;
  document.getElementById('egress-confirm-check').checked = false;
  document.getElementById('btn-egress-confirm').disabled = true;
  document.getElementById('egress-send-error').hidden = true;
  document.getElementById('modal-egress-preview').hidden = false;
}

function renderOfflineResearchControls() {
  const select = document.getElementById('offline-research-target');
  if (!select) return;
  const previous = select.value;
  select.replaceChildren();
  const placeholder = document.createElement('option');
  placeholder.value = '';
  placeholder.textContent = currentParticipants.length ? '選擇問句對象' : '請先加入人物';
  select.append(placeholder);
  for (const participant of currentParticipants) {
    const option = document.createElement('option');
    option.value = participant.id;
    option.textContent = `${participant.name}（${participant.role}）`;
    select.append(option);
  }
  if (previous && currentParticipants.some(participant => participant.id === previous)) select.value = previous;
}

function renderAnalysisRuns() {
  const container = document.getElementById('analysis-runs-container');
  if (!container) return;
  container.replaceChildren();
  for (const run of currentAnalysisRuns) {
    const section = document.createElement('section');
    const heading = document.createElement('h4');
    heading.textContent = `元素級分析草稿｜來源版本 ${run.revision}${run.isStale ? '｜STALE' : ''}｜須人工查核`;
    section.append(heading);
    const verifiedCount = run.elements.filter(e => e.verificationStatus === 'VERIFIED').length;
    const unverifiedCount = run.elements.length - verifiedCount;
    const legalSummary = document.createElement('p');
    const digest = run.legalSourceDigest ? `${run.legalSourceDigest.slice(0, 12)}…` : '未產生';
    legalSummary.textContent = run.legalSourceLegacy
      ? `法源摘要：legacy（舊 run 未記錄法源）｜已核驗 ${verifiedCount} 件／未核驗 ${unverifiedCount} 件`
      : `法源摘要：${digest}｜已核驗 ${verifiedCount} 件／未核驗 ${unverifiedCount} 件`;
    section.append(legalSummary);
    for (const source of run.researchSources ?? []) {
      const line = document.createElement('p');
      line.textContent = source.found
        ? `離線法源：${source.name}（${source.id}）｜版本：${source.eventDateApplicability}｜已核驗：${source.isVerified}\nSHA-256：${source.textSha256}\n${source.url}`
        : `離線法源：${source.id}｜找不到公開快照｜版本與內容均未核驗`;
      line.style.whiteSpace = 'pre-wrap';
      section.append(line);
    }
    const summary = run.candidateSummary;
    if (!summary?.available) {
      const unavailable = document.createElement('p');
      unavailable.textContent = '候選罪名摘要無法由原始分析與來源重建；請人工查核，法源待核對。';
      section.append(unavailable);
    } else {
      for (const candidate of summary.candidates) {
        const item = document.createElement('p');
        const disposition = { true: '可能符合，待查證', false: '可能不成立，待查證', unknown: '無法判定，待查證' }[candidate.status] ?? '狀態未知，待查證';
        item.textContent = `AI 候選：${candidate.offense}｜${disposition}\n支持理由：${candidate.reasonsFor || '未提供'}\n反向理由：${candidate.reasonsAgainst || '未提供'}\n法源與適用版本待人工核對。`;
        item.style.whiteSpace = 'pre-wrap';
        section.append(item);
      }
    }
    for (const element of run.elements) {
      const text = document.createElement('p');
      const quotes = element.quotes.map(q => {
        const source = currentSources.find(s => s.id === q.sourceId && s.revision === q.revision);
        return source ? source.text.slice(q.start, q.start + q.length) : '來源無法讀取';
      });
      const status = { Satisfied: '來源支持（非事實認定）', NotSatisfied: '來源不支持', Unknown: '未知', Disputed: '資料有爭議' }[element.status] ?? element.status;
      const inference = { ConfirmedFact: '來源有記載，尚需查證', AiInference: 'AI 推論，尚需查證', SourceMissing: '來源未載明' }[element.inference] ?? element.inference;
      const legal = element.verificationStatus === 'VERIFIED'
        ? `法源：${element.articleKey}｜版本 ${element.lawVersionId}｜已核對`
        : `法源：待核對（模型主張：${element.articleKey && element.articleKey !== '（未提供條號）' ? element.articleKey : '未提供條號'}；查無凍結快照）`;
      const linkedFacts = Array.isArray(element.facts) ? element.facts : [];
      const factLine = linkedFacts.length > 0
        ? `事實連結：${linkedFacts.map(fact => fact.text || `（事實 ${fact.id}）`).join('；')}`
        : '事實連結：僅來源座標（未結構化為事實）';
      text.textContent = `${element.offense}｜${element.element}｜${status}／${inference}\n${legal}\n${factLine}\n支持：${element.support}\n反對：${element.against}\n來源：${quotes.join('；') || '無'}`;
      text.style.whiteSpace = 'pre-wrap';
      section.append(text);
    }
    for (const gap of run.gaps) {
      const text = document.createElement('p');
      text.textContent = `待查證（${gap.category}）：${gap.text}`;
      section.append(text);
    }
    container.append(section);
  }
}

function coreIssueStatus(message) {
  const status = document.getElementById('core-issue-status');
  if (status) status.textContent = message;
}

function fillSelect(select, items, placeholder) {
  if (!select) return;
  select.replaceChildren();
  if (placeholder !== null) {
    const option = document.createElement('option');
    option.value = '';
    option.textContent = placeholder;
    select.append(option);
  }
  for (const item of items) {
    const option = document.createElement('option');
    option.value = item.value;
    option.textContent = item.text;
    select.append(option);
  }
}

function selectedIssueRun() {
  const runId = document.getElementById('issue-run-select')?.value ?? '';
  return currentAnalysisRuns.find(run => run.runId === runId) ?? null;
}

function renderCoreElementOptions() {
  const run = selectedIssueRun();
  const elements = (run?.elements ?? []).map(element => ({
    value: element.elementId,
    text: `${element.offense}｜${element.element}`
  }));
  fillSelect(document.getElementById('issue-element-select'), elements, '不連結要件');
  fillSelect(document.getElementById('gap-element-select'), elements, '不連結要件');
  fillSelect(document.getElementById('issue-candidate-select'), (run?.candidates ?? []).map(candidate => ({
    value: candidate.id,
    text: candidate.offense
  })), '不連結候選');
}

function renderCoreIssues() {
  fillSelect(document.getElementById('issue-run-select'), currentAnalysisRuns.map(run => ({
    value: run.runId,
    text: `來源版本 ${run.revision}${run.isStale ? '｜STALE' : ''}`
  })), '不連結分析紀錄');
  renderCoreElementOptions();
  fillSelect(document.getElementById('gap-issue-select'), currentIssues.map(issue => ({
    value: issue.id,
    text: issue.text
  })), currentIssues.length === 0 ? '請先新增核心爭點' : '選擇爭點');

  const issueList = document.getElementById('issue-list');
  if (issueList) {
    issueList.replaceChildren();
    for (const issue of currentIssues) {
      const item = document.createElement('li');
      item.className = 'item';
      const summary = document.createElement('p');
      summary.textContent = `${issue.kind === 'Fact' ? '事實' : '法律'}爭點｜${issue.text}｜${issue.status}${issue.confirmedBy ? `｜已由 ${issue.confirmedBy} 確認` : ''}`;
      item.append(summary);

      const controls = document.createElement('div');
      controls.className = 'input-row';
      const statusLabel = document.createElement('label');
      statusLabel.htmlFor = `issue-status-${issue.id}`;
      statusLabel.textContent = '狀態';
      const status = document.createElement('select');
      status.id = `issue-status-${issue.id}`;
      status.className = 'form-control w-130';
      fillSelect(status, ['Uninvestigated', 'Investigating', 'Clarified', 'Conflicting'].map(value => ({ value, text: value })), null);
      status.value = issue.status;
      const basisLabel = document.createElement('label');
      basisLabel.htmlFor = `issue-basis-${issue.id}`;
      basisLabel.textContent = '依據';
      const basis = document.createElement('input');
      basis.id = `issue-basis-${issue.id}`;
      basis.className = 'form-control';
      basis.maxLength = 2000;
      basis.required = true;
      const reviewerLabel = document.createElement('label');
      reviewerLabel.htmlFor = `issue-reviewer-${issue.id}`;
      reviewerLabel.textContent = '記錄人';
      const reviewer = document.createElement('input');
      reviewer.id = `issue-reviewer-${issue.id}`;
      reviewer.className = 'form-control w-130';
      reviewer.maxLength = 200;
      reviewer.required = true;
      const save = document.createElement('button');
      save.type = 'button';
      save.className = 'btn-secondary btn-compact';
      save.textContent = '保存狀態';
      save.addEventListener('click', async () => {
        if (!basis.value.trim() || !reviewer.value.trim()) {
          coreIssueStatus('狀態變更須填寫依據與記錄人。');
          (basis.value.trim() ? reviewer : basis).focus();
          return;
        }
        try {
          await call('issue.status', {
            caseId: selectedCase.caseId, issueId: issue.id, status: status.value,
            basis: basis.value.trim(), recordedBy: reviewer.value.trim()
          });
          coreIssueStatus('爭點狀態已追加歷史。');
          await reloadCaseDetails(selectedCase.caseId);
        } catch (err) { coreIssueStatus(err.message); }
      });
      const confirm = document.createElement('button');
      confirm.type = 'button';
      confirm.className = 'btn-secondary btn-compact';
      confirm.textContent = '人工確認';
      confirm.disabled = Boolean(issue.confirmedAt) || issue.status === 'Conflicting';
      confirm.addEventListener('click', async () => {
        if (!reviewer.value.trim()) {
          coreIssueStatus('人工確認須填寫記錄人。');
          reviewer.focus();
          return;
        }
        try {
          await call('issue.confirm', {
            caseId: selectedCase.caseId, issueId: issue.id, confirmedBy: reviewer.value.trim()
          });
          coreIssueStatus('爭點已由人工確認；不代表法律審查通過。');
          await reloadCaseDetails(selectedCase.caseId);
        } catch (err) { coreIssueStatus(err.message); }
      });
      controls.append(statusLabel, status, basisLabel, basis, reviewerLabel, reviewer, save, confirm);
      item.append(controls);
      issueList.append(item);
    }
  }

  const gapList = document.getElementById('gap-list');
  if (gapList) {
    gapList.replaceChildren();
    for (const gap of currentGaps) {
      const item = document.createElement('li');
      item.className = 'item';
      const summary = document.createElement('p');
      summary.textContent = `${gap.category}｜${gap.text}｜${gap.status}`;
      item.append(summary);
      const controls = document.createElement('div');
      controls.className = 'input-row';
      const statusLabel = document.createElement('label');
      statusLabel.htmlFor = `gap-status-${gap.id}`;
      statusLabel.textContent = '狀態';
      const status = document.createElement('select');
      status.id = `gap-status-${gap.id}`;
      status.className = 'form-control w-130';
      fillSelect(status, ['Open', 'Obtained', 'Unavailable'].map(value => ({ value, text: value })), null);
      status.value = gap.status;
      const basisLabel = document.createElement('label');
      basisLabel.htmlFor = `gap-basis-${gap.id}`;
      basisLabel.textContent = '依據';
      const basis = document.createElement('input');
      basis.id = `gap-basis-${gap.id}`;
      basis.className = 'form-control';
      basis.maxLength = 2000;
      basis.required = true;
      const reviewerLabel = document.createElement('label');
      reviewerLabel.htmlFor = `gap-reviewer-${gap.id}`;
      reviewerLabel.textContent = '記錄人';
      const reviewer = document.createElement('input');
      reviewer.id = `gap-reviewer-${gap.id}`;
      reviewer.className = 'form-control w-130';
      reviewer.maxLength = 200;
      reviewer.required = true;
      const save = document.createElement('button');
      save.type = 'button';
      save.className = 'btn-secondary btn-compact';
      save.textContent = '保存狀態';
      save.addEventListener('click', async () => {
        if (!basis.value.trim() || !reviewer.value.trim()) {
          coreIssueStatus('缺口狀態變更須填寫依據與記錄人。');
          (basis.value.trim() ? reviewer : basis).focus();
          return;
        }
        try {
          await call('gap.status', {
            caseId: selectedCase.caseId, gapId: gap.id, status: status.value,
            basis: basis.value.trim(), recordedBy: reviewer.value.trim()
          });
          coreIssueStatus('缺口狀態已追加歷史；關閉缺口不等於要件成立。');
          await reloadCaseDetails(selectedCase.caseId);
        } catch (err) { coreIssueStatus(err.message); }
      });
      controls.append(statusLabel, status, basisLabel, basis, reviewerLabel, reviewer, save);
      item.append(controls);
      gapList.append(item);
    }
  }
}

async function submitIssue(event) {
  event.preventDefault();
  if (!selectedCase) return;
  const form = event.currentTarget;
  if (!form.reportValidity()) return;
  const run = selectedIssueRun();
  const elementId = document.getElementById('issue-element-select')?.value ?? '';
  const candidateId = document.getElementById('issue-candidate-select')?.value ?? '';
  const element = run?.elements.find(item => item.elementId === elementId);
  const payload = {
    caseId: selectedCase.caseId,
    kind: document.getElementById('issue-kind-select').value,
    text: document.getElementById('issue-text-input').value.trim(),
    elementIds: elementId ? [elementId] : [],
    candidateOffenseIds: candidateId ? [candidateId] : [],
    sources: element?.quotes ?? []
  };
  if (run) payload.runId = run.runId;
  try {
    await call('issue.add', payload);
    form.reset();
    coreIssueStatus('核心爭點已建立，仍待調查。');
    await reloadCaseDetails(selectedCase.caseId);
  } catch (err) { coreIssueStatus(err.message); }
}

async function submitGap(event) {
  event.preventDefault();
  if (!selectedCase) return;
  const form = event.currentTarget;
  if (!form.reportValidity()) return;
  const issueId = document.getElementById('gap-issue-select')?.value ?? '';
  const issue = currentIssues.find(item => item.id === issueId);
  if (!issue) {
    coreIssueStatus('請先選擇同一案件的爭點。');
    document.getElementById('gap-issue-select')?.focus();
    return;
  }
  const elementId = document.getElementById('gap-element-select')?.value ?? '';
  const payload = {
    caseId: selectedCase.caseId,
    category: document.getElementById('gap-category-select').value,
    text: document.getElementById('gap-text-input').value.trim(),
    issueIds: [issueId],
    elementIds: elementId ? [elementId] : []
  };
  if (issue.runId) payload.runId = issue.runId;
  try {
    await call('gap.add', payload);
    form.reset();
    coreIssueStatus('證據缺口已建立，仍待查證。');
    await reloadCaseDetails(selectedCase.caseId);
  } catch (err) { coreIssueStatus(err.message); }
}

// 渲染動態追問（研究草稿）：草稿一律待人工審查，回答僅為未驗證陳述
function renderFollowUp() {
  const draftContainer = document.getElementById('followup-drafts');
  const statusEl = document.getElementById('followup-status');
  const eventsEl = document.getElementById('followup-events');
  if (!draftContainer || !statusEl || !eventsEl) return;

  const targetSelect = document.getElementById('followup-target-select');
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

  const runSelect = document.getElementById('followup-run-select');
  if (runSelect) {
    const previous = runSelect.value;
    runSelect.replaceChildren();
    currentAnalysisRuns.forEach(run => {
      const option = document.createElement('option');
      option.value = run.runId;
      option.textContent = `來源版本 ${run.revision}｜${run.ruleVersion}${run.isStale ? '｜STALE' : ''}`;
      option.disabled = Boolean(run.isStale);
      runSelect.append(option);
    });
    if (previous && currentAnalysisRuns.some(r => r.runId === previous && !r.isStale)) runSelect.value = previous;
  }

  draftContainer.replaceChildren();
  eventsEl.replaceChildren();

  if (!currentFollowUp?.exists) {
    statusEl.textContent = '尚未建立追問工作階段。';
    return;
  }

  const stateLabel = currentFollowUp.humanEnded ? '已由人工結束'
    : currentFollowUp.rightsExercised ? '因行使權利停止' : '進行中';
  statusEl.textContent = `第 ${currentFollowUp.followUpRound} 輪｜${stateLabel}｜上限 ${currentFollowUp.maxFollowUpRounds} 輪／每輪 ${currentFollowUp.maxQuestionsPerRound} 題`;
  const active = !currentFollowUp.humanEnded && !currentFollowUp.rightsExercised;
  const answers = Array.isArray(currentFollowUp.answers) ? currentFollowUp.answers : [];
  const dispositionLabels = { PendingReview: '待審查', Accepted: '已接受', Modified: '已修改', Rejected: '已拒絕' };

  for (const draft of currentFollowUp.drafts ?? []) {
    const card = document.createElement('div');
    card.className = 'followup-draft';

    const head = document.createElement('div');
    head.className = 'followup-draft-head';
    const disposition = document.createElement('span');
    disposition.className = 'badge';
    disposition.textContent = dispositionLabels[draft.disposition] ?? draft.disposition;
    const draftBadge = document.createElement('span');
    draftBadge.className = 'badge badge-stage-created';
    draftBadge.textContent = '未核准研究草稿';
    const withheld = document.createElement('span');
    withheld.className = 'badge badge-corrupted';
    withheld.textContent = '法律結論 WITHHELD';
    head.append(disposition, draftBadge, withheld);
    card.append(head);

    const text = document.createElement('p');
    text.className = 'followup-draft-text';
    text.textContent = draft.text;
    card.append(text);

    const meta = document.createElement('p');
    meta.className = 'followup-draft-meta';
    meta.textContent =
      `第 ${draft.followUpRound} 輪｜要件：${draft.elementName}｜意圖：${draft.intent}\n` +
      `法條依據：${draft.legalBasis || '未提供'}（${draft.basisStatus}）\n` +
      `證據缺口：${draft.evidenceGap}\n理由：${draft.reason}`;
    card.append(meta);

    const answer = answers.find(a => a.questionId === draft.questionId);
    if (draft.disposition === 'PendingReview' && active) {
      const editor = document.createElement('textarea');
      editor.className = 'form-control mb-0-5';
      editor.rows = 2;
      editor.value = draft.text;
      editor.setAttribute('aria-label', '追問文字（可修改）');
      card.append(editor);

      const actions = document.createElement('div');
      actions.className = 'followup-actions';
      actions.append(
        followUpButton('接受', () => reviewFollowUp(draft.questionId, 'accept')),
        followUpButton('修改', () => reviewFollowUp(draft.questionId, 'modify', editor.value)),
        followUpButton('拒絕', () => reviewFollowUp(draft.questionId, 'reject'))
      );
      card.append(actions);
    } else if (answer) {
      const recorded = document.createElement('p');
      recorded.className = 'pre-wrap mb-0-5';
      recorded.textContent = `回答（未驗證陳述）｜分類：${answer.answerClass}\n${answer.text}`;
      card.append(recorded);
    } else if (active) {
      const row = document.createElement('div');
      row.className = 'followup-actions';
      const input = document.createElement('textarea');
      input.className = 'form-control followup-answer';
      input.rows = 2;
      input.setAttribute('aria-label', '回答內容');
      input.placeholder = '記錄對象回答；僅存為未驗證陳述';
      row.append(input, followUpButton('記錄回答', () => answerFollowUp(draft.questionId, input.value)));
      card.append(row);
    }
    draftContainer.append(card);
  }

  for (const answer of answers) {
    const li = document.createElement('li');
    li.textContent = `回答（未驗證陳述）｜${answer.answerClass}｜${new Date(answer.recordedAt).toLocaleString()}｜${answer.text}`;
    eventsEl.append(li);
  }
  for (const event of currentFollowUp.events ?? []) {
    const li = document.createElement('li');
    li.textContent = `第 ${event.followUpRound} 輪｜${event.kind}｜${new Date(event.recordedAt).toLocaleString()}｜${event.detail}`;
    eventsEl.append(li);
  }
}

function followUpButton(label, handler) {
  const button = document.createElement('button');
  button.type = 'button';
  button.className = 'btn-secondary btn-compact';
  button.textContent = label;
  button.addEventListener('click', handler);
  return button;
}

function followUpReviewer() {
  return document.getElementById('followup-reviewer-input')?.value.trim() ?? '';
}

async function reviewFollowUp(questionId, action, newText) {
  if (!selectedCase) return;
  const reviewer = followUpReviewer();
  if (!reviewer) { showToast('請先輸入審查者'); return; }
  const payload = { caseId: selectedCase.caseId, questionId, action, reviewer };
  if (action === 'modify') payload.text = newText;
  try {
    await call('followup.review', payload);
    showToast(action === 'accept' ? '已接受追問草稿' : action === 'modify' ? '已修改追問草稿' : '已拒絕追問草稿');
    await reloadCaseDetails(selectedCase.caseId);
  } catch (err) { showToast(err.message); }
}

async function answerFollowUp(questionId, text) {
  if (!selectedCase) return;
  try {
    const decision = await call('followup.answer', { caseId: selectedCase.caseId, questionId, text });
    showToast(decision.action === 'Stop'
      ? `已記錄回答並停止追問：${decision.reason}`
      : `已記錄回答（未驗證陳述），產生第 ${decision.nextFollowUpRound} 輪草稿`);
    await reloadCaseDetails(selectedCase.caseId);
  } catch (err) { showToast(err.message); }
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

// 渲染條陳預覽（固定格式來源：D:\工作用\judicial\docs\reference-forms\條陳.txt；禁止修改格式，除非使用者變更該檔）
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

// 條陳模板：DB 自訂設定優先；未設定時採下方新版內建範本（須與 templates/brief-formats.txt 同步）
let briefTemplates = null;

const TPL_FIELDS = [
  { setting: 'brief_tpl_acceptance', elId: 'tpl-acceptance', slotKey: '受理條陳' },
  { setting: 'brief_tpl_solved_victim', elId: 'tpl-solved-victim', slotKey: '破獲條陳-有被害人版' },
  { setting: 'brief_tpl_solved_novictim', elId: 'tpl-solved-novictim', slotKey: '破獲條陳-無被害人版' },
];

const BUILTIN_TEMPLATES = {
  '受理條陳': `{unit}報告
一、受理案由：{offense}案(受理)
二、發生時間：○○○年○○月○○日○○時○○分
三、發生地點：〇〇市〇〇區〇〇路〇號
四、報案時間：〇〇〇年〇〇月〇〇日〇〇時〇〇分
五、案情摘要：
    報案人{victim}(姓別、〇〇年次)
{sources}
六、後續處置：
（一）依規定陳報（證明單號：)
（二）本案管轄：
（三）處理員警：警員 {handler}。`,
  '破獲條陳-有被害人版': `{unit}報告
一、受理案由：{offense}案(破獲)
二、發生時間：○○○年○○月○○日○○時○○分
三、發生地點：〇〇市〇〇區〇〇路〇號
四、報案時間：〇〇〇年〇〇月〇〇日〇〇時〇〇分
五、破獲時間：〇〇〇年〇〇月〇〇日〇〇時〇〇分
六、案情摘要：
報案人{victim}(姓別、〇〇年次)
{sources}
七、後續處置：
（一）依規定陳報（證明單號：)
（二）警方依規定受理後，調閱店家及公家道路監視器影像，尋線找到嫌疑人並聯繫嫌疑人至所說明，嫌於警詢筆錄中表示「涉嫌人描述案情過程」，其他內容詳如筆錄，函送偵查隊續辦。
（三）處理員警：警員 {handler}。`,
  '破獲條陳-無被害人版': `{unit}報告
一、查獲案由：{offense}(破獲)
二、查獲時間：〇〇〇年〇〇月〇〇日〇〇時〇〇分
三、查獲地點：〇〇市〇〇區〇〇路〇號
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
      if (rec?.value) {
        const saved = String(rec.value);
        // 舊版預設模板若曾存進本機設定，應回退到最新核定的內建模板；保留其他自訂值。
        const oldDefault = saved.includes('證明單案號：、婦幼案號：、165案號：')
          || (key === 'brief_tpl_solved_novictim' && saved.includes('二、查獲時間：民國年月日時分'));
        if (!oldDefault) briefTemplates[key] = saved;
      }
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
  const offense = String(caseFields.offense || '').trim().replace(/案$/, '') || (victim ? '○○' : '〇〇');
  const handler = caseFields.handler || '〇〇〇';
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
    .replaceAll('{unit}', '〇〇所')
    .replaceAll('{offense}', offense)
    .replaceAll('{handler}', handler)
    .replaceAll('{datetime}', datetime)
    .replaceAll('{sources}', sourcesText)
    .replaceAll('{victim}', victimName || '〇〇〇')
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

  // 票 Core 03：問句建立者（與受詢人分離）。未指定時送出空值，由後端存 NULL。
  const creatorSelect = document.getElementById('qa-creator-select');
  if (creatorSelect) {
    const previousCreator = creatorSelect.value;
    creatorSelect.replaceChildren();
    const unspecified = document.createElement('option');
    unspecified.value = '';
    unspecified.textContent = '建立者（未指定）';
    creatorSelect.append(unspecified);
    currentParticipants.forEach(p => {
      const option = document.createElement('option');
      option.value = p.id;
      option.textContent = `${p.name}（${p.role}）`;
      creatorSelect.append(option);
    });
    if (previousCreator && currentParticipants.some(p => p.id === previousCreator)) creatorSelect.value = previousCreator;
  }

  const answersByQuestion = Object.groupBy(currentAnswers, a => a.questionId);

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
    // 升級前既有資料保留未知狀態，不由回答或確認狀態回填。
    const originLabel = q.origin === 'Ai' ? 'AI 草稿' : q.origin === 'Manual' ? '人工建立' : '升級前既有';
    const openingMark = q.openingState === 'Opening' ? '<span class="badge">開放式第一題</span>' : '';
    // 升級前既有問句的 is_opening=0 只是相容預設，順序角色是未知，不可顯示成「非第一題」。
    const roleNote = q.openingState === 'Unknown' ? '｜順序角色未記錄' : '';
    // 票 Core 03：三態不得混用——升級前既有問句是「未知」，不可顯示成「尚未實際提出」。
    const askedLabel = q.askedState === 'Asked'
      ? `已實際提出：${new Date(q.askedAt).toLocaleString()}`
      : q.askedState === 'NotAsked' ? '尚未實際提出' : '提出狀態未知（升級前既有問句，未回填）';
    const traceLine = `<small style="color:var(--gray-500)">${originLabel}｜建立：${q.createdAt ? new Date(q.createdAt).toLocaleString() : '未記錄'}${roleNote}｜${askedLabel}</small>`;
    const metaLine = q.meta
      ? `<small style="color:var(--gray-500)">要件：${escapeHtml(q.meta.element || '未提供')}｜依據：${escapeHtml(q.meta.legalBasis || '未提供')}<br>法源：${escapeHtml(q.meta.articleKey || '未提供')}｜版本：${escapeHtml(q.meta.lawVersionId || 'UNRESOLVED')}｜要件成立核驗：${q.meta.elementVerified ? '是' : '否'}</small><br>`
      : '';
    const markAskedButton = q.review === 'Confirmed' && !q.askedAt
      ? '<button type="button" class="btn-secondary btn-qa-asked" data-qid="' + q.id + '" style="font-size: 0.8rem;">標記已提出</button>'
      : '';
    box.innerHTML = `
      <div style="display: flex; justify-content: space-between; align-items: center; gap: 0.5rem; flex-wrap: wrap;">
        <strong>問句：</strong>${escapeHtml(q.text)}
        <span>${openingMark}<span class="badge ${stateClass}">${reviewLabel}</span></span>
      </div>
      <small style="color:var(--gray-500)">目的：${escapeHtml(q.purpose)}</small><br>
      ${metaLine}
      ${traceLine}
      ${staleNotice}
      ${answerItems}
      ${q.review === 'Draft' ? '<button type="button" class="btn-secondary btn-qa-confirm" data-qid="' + q.id + '" style="margin-top: 0.4rem; font-size: 0.8rem;">人工確認問句</button>' : ''}
      ${q.review === 'Confirmed' ? '<div style="display: flex; gap: 0.5rem; margin-top: 0.4rem; align-items: center;"><input type="text" class="form-control qa-answer-input" data-qid="' + q.id + '" placeholder="實際回答" aria-label="實際回答" ' + (q.askedAt ? '' : 'disabled title="請先標記已提出"') + '><button type="button" class="btn-secondary btn-qa-answer" data-qid="' + q.id + '" style="font-size: 0.8rem;" ' + (q.askedAt ? '' : 'disabled title="請先標記已提出"') + '>記錄回答</button>' + markAskedButton + '</div>' : ''}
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
  container.querySelectorAll('.btn-qa-asked').forEach(btn => {
    btn.addEventListener('click', async () => {
      const targetSelect = document.getElementById('qa-target-select');
      try {
        await call('question.mark_asked', { caseId: selectedCase.caseId, questionId: btn.dataset.qid, targetId: targetSelect ? targetSelect.value : undefined });
        showToast('已標記為實際提出');
        await reloadCaseDetails(selectedCase.caseId);
      } catch (err) { showToast(err.message); }
    });
  });
  container.querySelectorAll('.btn-qa-answer').forEach(btn => {
    btn.addEventListener('click', async () => {
      const input = container.querySelector('.qa-answer-input[data-qid="' + btn.dataset.qid + '"]');
      const text = input ? input.value.trim() : '';
      if (!text) { showToast('請輸入實際回答'); return; }
      const targetSelect = document.getElementById('qa-target-select');
      try {
        // 票 Core 03：帶入目前受詢人；跨角色混答與「開放式第一題須先提出」由儲存層阻擋。
        await call('answer.add', { caseId: selectedCase.caseId, questionId: btn.dataset.qid, text, targetId: targetSelect ? targetSelect.value : undefined });
        showToast('已記錄回答');
        await reloadCaseDetails(selectedCase.caseId);
      } catch (err) { showToast(err.message); }
    });
  });
  renderOpeningStatus();
}

// 票 Core 03：顯示目前受詢人的正式詢問狀態（開放式第一題是否已建立、是否已實際提出）。
function renderOpeningStatus() {
  const el = document.getElementById('qa-opening-status');
  if (!el) return;
  const targetSelect = document.getElementById('qa-target-select');
  const targetId = targetSelect ? targetSelect.value : '';
  if (!targetId) { el.textContent = '請先加入詢問對象。'; return; }
  const opening = currentQuestions.find(q => q.openingState === 'Opening' && q.targetId === targetId);
  if (!opening) {
    el.textContent = '正式詢問尚未開始：請先建立並提出開放式第一題（不預設罪名）；未提出前，其他問句會被阻擋。';
  } else if (!opening.askedAt) {
    el.textContent = '開放式第一題已建立，尚未標記已提出；其他問句在提出前會被阻擋。';
  } else {
    el.textContent = `開放式第一題已於 ${new Date(opening.askedAt).toLocaleString()} 標記已提出。`;
  }
}

function escapeHtml(str) {
  if (!str) return '';
  return str.replace(/[&<>'"]/g, tag => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', "'": '&#39;', '"': '&quot;'
  }[tag] || tag));
}

// 初始化所有按鈕與事件綁定
function renderEvidenceEvents() {
  const elementSelect = document.getElementById('evidence-element-select');
  if (elementSelect) {
    const previous = new Set([...elementSelect.selectedOptions].map(option => option.value));
    elementSelect.replaceChildren();
    for (const element of currentEvidenceElements) {
      const option = document.createElement('option');
      option.value = element.id;
      option.textContent = `${element.id}｜${element.name}`;
      option.selected = previous.has(element.id);
      elementSelect.append(option);
    }
  }
  const list = document.getElementById('evidence-event-list');
  if (!list) return;
  list.replaceChildren();
  for (const view of currentEvidenceEvents) {
    const item = document.createElement('li');
    item.className = 'item';
    const impacts = view.runImpacts.map(impact =>
      `${impact.elementId}（候選：${impact.candidateIds.join('、') || '無'}；${impact.reasons.join('、')}）`).join('；');
    item.textContent = `${view.kind}｜${view.evidenceId}｜${impacts || '無已評估影響'}\n` +
      `問句影響：${view.questionIds.length}｜未評估分析：${view.unassessedRunIds.length}${view.note ? `｜${view.note}` : ''}`;
    item.style.whiteSpace = 'pre-wrap';
    list.append(item);
  }
}

async function submitEvidenceEvent(event) {
  event.preventDefault();
  if (!selectedCase) return;
  const form = event.currentTarget;
  if (!form.reportValidity()) return;
  const kind = document.getElementById('evidence-kind-select').value;
  const elementIds = [...document.getElementById('evidence-element-select').selectedOptions].map(option => option.value);
  if (kind === 'Added' && elementIds.length === 0) {
    document.getElementById('evidence-event-status').textContent = '新增證據至少選擇一個關聯要件。';
    document.getElementById('evidence-element-select').focus();
    return;
  }
  try {
    const result = await call('evidence.event.add', {
      caseId: selectedCase.caseId,
      evidenceId: document.getElementById('evidence-id-input').value.trim(),
      kind,
      elementIds,
      note: document.getElementById('evidence-note-input').value.trim() || null,
    });
    document.getElementById('evidence-event-status').textContent =
      `已追加事件｜分析影響 ${result.runImpactCount}｜問句影響 ${result.questionImpactCount}｜未評估 ${result.unassessedRunIds.length}`;
    await reloadCaseDetails(selectedCase.caseId);
  } catch (error) {
    document.getElementById('evidence-event-status').textContent = error.message;
  }
}

const PROCEDURE_REVIEW_FIELDS = [
  { key: 'intake', label: '受理形式', options: ['UNKNOWN', 'REPORT', 'COMPLAINT', 'DENUNCIATION'] },
  { key: 'intake_form', label: '陳述方式', options: ['UNKNOWN', 'ORAL', 'WRITTEN'] },
  { key: 'criminal_suspicion', label: '犯罪嫌疑', options: ['UNKNOWN', 'YES', 'NO'] },
  { key: 'complaint_required', label: '告訴乃論', options: ['UNKNOWN', 'YES', 'NO'] },
  { key: 'role', label: '受詢身分', options: ['UNKNOWN', 'SUSPECT', 'WITNESS', 'VICTIM', 'REPORTER'] },
  { key: 'role_change_pending', label: '身分轉換中', options: ['UNKNOWN', 'YES', 'NO'] },
  { key: 'rights_expression', label: '行使權利', options: ['UNKNOWN', 'YES', 'NO'] },
  { key: 'victim_protection_scope', label: '被害保護範圍', options: ['UNKNOWN', 'YES', 'NO'] },
  { key: 'voluntary_material_received', label: '收受自願資料', options: ['UNKNOWN', 'YES', 'NO'] },
];
const PROCEDURE_OPTION_LABELS = {
  UNKNOWN: '未確認', YES: '是', NO: '否', REPORT: '報案', COMPLAINT: '告訴', DENUNCIATION: '告發',
  ORAL: '言詞', WRITTEN: '書面', SUSPECT: '涉嫌人', WITNESS: '證人', VICTIM: '被害人', REPORTER: '報案人',
};
const POLICE_POWERS_BOOL_FIELDS = [
  ['location_is_public_or_lawfully_entered', '公共場所或合法進入'],
  ['designated_site_by_competent_supervisor', '主管長官指定場所'],
  ['obvious_fact_of_carrying_harmful_object', '明顯危險物事實'],
  ['brought_to_duty_post', '帶往勤務處所'],
  ['identity_unverifiable_by_questioning_or_document', '詢問或文件仍無法查證身分'],
  ['resisted', '發生抗拒'],
  ['used_coercion', '使用強制力'],
  ['command_center_notified', '已通報勤務指揮中心'],
  ['designated_person_notified', '已通知指定親友或律師'],
  ['objection_raised', '當場表示異議'],
];
const POLICE_POWERS_GROUNDS = [
  ['reasonable_suspicion_of_crime', '合理懷疑犯罪嫌疑或之虞'],
  ['known_information_about_crime', '對已發生或即將發生犯罪知情'],
  ['prevent_specific_danger_to_life_or_body', '防止生命或身體具體危害'],
  ['staying_where_major_crime_prepared_or_offender_hidden', '滯留重大犯罪預備或人犯藏匿處所'],
  ['no_residence_or_stay_permit', '應有停居留許可而無許可'],
  ['designated_place_or_checkpoint', '行經指定場所、路段或管制站'],
];
const POLICE_POWERS_MEASURES = [
  ['stop_person_vehicle_or_craft', '攔停人、車、船或交通工具'],
  ['ask_identity_data', '詢問身分資料'],
  ['demand_identity_document', '令出示身分證明文件'],
  ['inspect_body_or_belongings', '檢查身體或所攜帶物品'],
];

function createResearchSelect(prefix, key, labelText, items) {
  const row = document.createElement('div');
  row.className = 'input-row';
  const label = document.createElement('label');
  label.htmlFor = `${prefix}-${key}`;
  label.textContent = labelText;
  const select = document.createElement('select');
  select.id = `${prefix}-${key}`;
  select.className = 'form-control';
  fillSelect(select, items.map(value => ({ value, text: PROCEDURE_OPTION_LABELS[value] ?? value })), null);
  row.append(label, select);
  return row;
}

function createPoliceCheckList(name, legendText, items) {
  const fieldset = document.createElement('fieldset');
  const legend = document.createElement('legend');
  legend.textContent = legendText;
  fieldset.append(legend);
  for (const [value, text] of items) {
    const label = document.createElement('label');
    const input = document.createElement('input');
    input.type = 'checkbox';
    input.name = name;
    input.value = value;
    label.append(input, document.createTextNode(text));
    fieldset.append(label);
  }
  return fieldset;
}

function initializeResearchReviewForms() {
  const procedure = document.getElementById('procedure-review-fields');
  if (procedure) {
    procedure.replaceChildren(...PROCEDURE_REVIEW_FIELDS.map(field =>
      createResearchSelect('procedure', field.key, field.label, field.options)));
  }
  const police = document.getElementById('police-powers-fields');
  if (police) {
    const rows = POLICE_POWERS_BOOL_FIELDS.map(([key, label]) =>
      createResearchSelect('police', key, label, ['', 'true', 'false']));
    for (const [key] of POLICE_POWERS_BOOL_FIELDS) {
      const select = rows.find(row => row.lastElementChild.id === `police-${key}`).lastElementChild;
      fillSelect(select, [
        { value: '', text: '未提供' }, { value: 'true', text: '是' }, { value: 'false', text: '否' },
      ], null);
    }
    const elapsedRow = document.createElement('div');
    elapsedRow.className = 'input-row';
    const elapsedLabel = document.createElement('label');
    elapsedLabel.htmlFor = 'police-elapsed-minutes-from-stop';
    elapsedLabel.textContent = '攔停後經過分鐘數';
    const elapsed = document.createElement('input');
    elapsed.id = 'police-elapsed-minutes-from-stop';
    elapsed.className = 'form-control';
    elapsed.type = 'number';
    elapsed.min = '0';
    elapsed.step = '1';
    elapsedRow.append(elapsedLabel, elapsed);
    police.replaceChildren(
      createPoliceCheckList('article_6_grounds', '查證身分事由（虛構輸入）', POLICE_POWERS_GROUNDS),
      createPoliceCheckList('article_7_measures', '採取措施（虛構輸入）', POLICE_POWERS_MEASURES),
      ...rows,
      elapsedRow);
  }
}

function showResearchResult(kind, result) {
  const status = document.getElementById(`${kind}-status`);
  const output = document.getElementById(`${kind}-output`);
  if (status) status.textContent = `${result.status}｜${result.legal_assessment}｜${result.product_field_use}`;
  if (output) {
    output.textContent = JSON.stringify(result, null, 2);
    output.hidden = false;
  }
}

async function submitProcedureReview(event) {
  event.preventDefault();
  const state = Object.fromEntries(PROCEDURE_REVIEW_FIELDS.map(field => [
    field.key, document.getElementById(`procedure-${field.key}`).value,
  ]));
  try {
    showResearchResult('procedure-review', await call('procedure.review', { state }));
  } catch (error) {
    document.getElementById('procedure-review-status').textContent = error.message;
    document.getElementById('procedure-review-output').hidden = true;
  }
}

async function submitPolicePowersReview(event) {
  event.preventDefault();
  const checks = {};
  for (const [key] of POLICE_POWERS_BOOL_FIELDS) {
    const value = document.getElementById(`police-${key}`).value;
    if (value) checks[key] = value === 'true';
  }
  for (const name of ['article_6_grounds', 'article_7_measures']) {
    const selected = [...document.querySelectorAll(`input[name="${name}"]:checked`)].map(input => input.value);
    if (selected.length) checks[name] = selected;
  }
  const elapsed = document.getElementById('police-elapsed-minutes-from-stop').value;
  if (elapsed) checks.elapsed_minutes_from_stop = Number(elapsed);
  try {
    showResearchResult('police-powers', await call('police-powers.review', {
      published_version: document.getElementById('police-powers-version').value,
      checks,
    }));
  } catch (error) {
    document.getElementById('police-powers-status').textContent = error.message;
    document.getElementById('police-powers-output').hidden = true;
  }
}

function initEventListeners() {
  initializeResearchReviewForms();
  document.getElementById('procedure-review-form')?.addEventListener('submit', submitProcedureReview);
  document.getElementById('police-powers-form')?.addEventListener('submit', submitPolicePowersReview);
  document.getElementById('evidence-event-form')?.addEventListener('submit', submitEvidenceEvent);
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
    const officerNameSetting = await call('settings.get', { key: 'officer_name' }).catch(() => null);
    document.getElementById('edit-input-handler').value = officerNameSetting ? officerNameSetting.value : '';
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

  // 加入事實：只接受逐字出現在最新來源的引用，座標由前端定位、後端再驗。
  document.getElementById('btn-add-fact')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const textInput = document.getElementById('fact-text-input');
    const kindSelect = document.getElementById('fact-kind-select');
    const confidenceSelect = document.getElementById('fact-confidence-select');
    const quoteInput = document.getElementById('fact-quote-input');
    const text = textInput.value.trim();
    const quote = quoteInput.value.trim();
    if (!text) { showToast('請輸入事實描述'); return; }
    if (!quote) { showToast('請輸入引用文字'); return; }
    const source = locateQuoteInLatestSource(quote);
    if (!source) { showToast('引用文字未逐字出現在最新案情中'); return; }
    try {
      await call('fact.add', {
        caseId: selectedCase.caseId,
        text,
        confidence: confidenceSelect.value,
        kind: kindSelect.value,
        sources: [source]
      });
      textInput.value = '';
      quoteInput.value = '';
      showToast('已加入事實');
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      showToast(err.message);
    }
  });

  // 記錄報案人主張罪名（與 AI 候選分離）
  document.getElementById('btn-add-reporter-claim')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const participantSelect = document.getElementById('reporter-participant-select');
    const offenseInput = document.getElementById('reporter-offense-input');
    const quoteInput = document.getElementById('reporter-quote-input');
    if (!participantSelect.value) { showToast('請先選擇報案人'); return; }
    const offenseText = offenseInput.value.trim();
    const quote = quoteInput.value.trim();
    if (!offenseText) { showToast('請輸入報案人主張罪名'); return; }
    if (!quote) { showToast('請輸入引用文字'); return; }
    const source = locateQuoteInLatestSource(quote);
    if (!source) { showToast('引用文字未逐字出現在最新案情中'); return; }
    try {
      await call('reporter.add', {
        caseId: selectedCase.caseId,
        participantId: participantSelect.value,
        offenseText,
        source
      });
      offenseInput.value = '';
      quoteInput.value = '';
      showToast('已記錄報案人主張');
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

  // 票 Core 03：開始正式詢問——建立該受詢人的開放式第一題（問句內容留空時由後端套用中立範本，不預設罪名）。
  document.getElementById('qa-target-select')?.addEventListener('change', () => { renderOpeningStatus(); });
  document.getElementById('btn-start-opening-question')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const targetSelect = document.getElementById('qa-target-select');
    const targetId = targetSelect ? targetSelect.value : '';
    if (!targetId) { showToast('請先加入詢問對象'); return; }
    const textInput = document.getElementById('qa-text-input');
    const purposeInput = document.getElementById('qa-purpose-input');
    const text = textInput ? textInput.value.trim() : '';
    const purpose = purposeInput ? purposeInput.value.trim() : '';
    const latest = currentSources.length ? currentSources[currentSources.length - 1] : null;
    const creatorValue = document.getElementById('qa-creator-select')?.value ?? '';
    const payload = {
      caseId: selectedCase.caseId,
      targetId,
      createdById: creatorValue || undefined,
      sources: latest ? [{ sourceId: latest.id, revision: latest.revision, start: 0, length: Math.min(latest.text.length, 200) }] : []
    };
    if (text) payload.text = text;
    if (purpose) payload.purpose = purpose;
    try {
      await call('question.add_opening', payload);
      if (textInput) textInput.value = '';
      if (purposeInput) purposeInput.value = '';
      showToast('已建立開放式第一題草稿；請人工確認後標記已提出');
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) { showToast(err.message); }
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
      const creatorValue = document.getElementById('qa-creator-select')?.value ?? '';
      await call('question.add', {
        caseId: selectedCase.caseId,
        targetId,
        createdById: creatorValue || undefined,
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
        await reloadCaseDetails(selectedCase.caseId);
        showToast('條陳已建立草稿版本（未確認）');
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





  document.getElementById('offline-research-form')?.addEventListener('submit', async event => {
    event.preventDefault();
    if (!selectedCase) return;
    const form = event.currentTarget;
    if (!form.reportValidity()) return;
    const revision = currentSources.at(-1)?.revision;
    const targetId = document.getElementById('offline-research-target')?.value ?? '';
    const status = document.getElementById('offline-research-status');
    if (!revision || !targetId) {
      if (status) status.textContent = '請先保存案情並選擇問句對象。';
      return;
    }
    const button = document.getElementById('btn-offline-research');
    if (button) button.disabled = true;
    try {
      const result = await call('research.run', { caseId: selectedCase.caseId, revision, targetId });
      if (status) status.textContent = `離線研究已保存：${result.runId}｜法律結論 ${result.legalConclusion}｜問句 ${result.questionIds.length} 題（人工 Draft）`;
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) {
      if (status) status.textContent = `離線研究失敗：${err.message}`;
    } finally {
      if (button) button.disabled = false;
    }
  });

  const providerResearchSelection = () => {
    const revision = currentSources.at(-1)?.revision;
    const targetId = document.getElementById('offline-research-target')?.value ?? '';
    return revision && targetId ? { revision, targetId } : null;
  };

  document.getElementById('btn-provider-analyze')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const status = document.getElementById('offline-research-status');
    const sel = providerResearchSelection();
    if (!sel) { if (status) status.textContent = '請先保存案情並選擇問句對象。'; return; }
    try {
      const r = await call('research.analyze', { caseId: selectedCase.caseId, revision: sel.revision, targetId: sel.targetId });
      const charges = (r.candidateCharges ?? []).map(c => `${c.name}（滿足 ${c.elementsSatisfied}／缺口 ${c.elementsMissing}）`).join('、');
      if (status) status.textContent = `provider 分析（唯讀，未落庫）：結論 ${r.legalConclusion}｜包 ${r.packId ?? '—'}｜候選 ${charges || '無'}｜要件連結 ${r.elementLinks}｜追溯邊 ${r.traceEdges}`;
    } catch (err) {
      if (status) status.textContent = `provider 分析失敗：${err.message}`;
    }
  });

  document.getElementById('btn-provider-replay')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const status = document.getElementById('offline-research-status');
    const sel = providerResearchSelection();
    if (!sel) { if (status) status.textContent = '請先保存案情並選擇問句對象。'; return; }
    try {
      const r = await call('research.interview-replay', { caseId: selectedCase.caseId, revision: sel.revision, targetId: sel.targetId });
      if (status) status.textContent = `provider 問答重播（唯讀，未落庫）：包 ${r.packId ?? '—'}｜產生問句 ${r.generatedQuestions}｜已套用答案 ${r.answeredCount}｜未配對 ${r.unpairedAnswers}｜候選 ${r.candidateCharges}`;
    } catch (err) {
      if (status) status.textContent = `provider 重播失敗：${err.message}`;
    }
  });

  document.getElementById('btn-law-lookup')?.addEventListener('click', async () => {
    const status = document.getElementById('offline-research-status');
    const pcode = document.getElementById('law-lookup-pcode')?.value.trim() ?? '';
    const article = document.getElementById('law-lookup-article')?.value.trim() ?? '';
    if (!pcode) { if (status) status.textContent = '請輸入法規代碼（如 C0000001）。'; return; }
    try {
      const r = await call('research.law-lookup', { pcode, article: article || null });
      const first = r.articles?.[0];
      if (status) status.textContent = `條文查詢：${r.status}｜${r.lawName ?? r.pcode}${first ? `｜第${first.number}條 ${first.content ?? ''}` : ''}`;
    } catch (err) {
      if (status) status.textContent = `條文查詢失敗：${err.message}`;
    }
  });

  document.getElementById('btn-ai-generate')?.addEventListener('click', () => { void prepareEgress('analysis'); });
  document.getElementById('btn-ai-generate-questions')?.addEventListener('click', () => { void prepareEgress('questions'); });

  document.getElementById('issue-add-form')?.addEventListener('submit', submitIssue);
  document.getElementById('gap-add-form')?.addEventListener('submit', submitGap);
  document.getElementById('issue-run-select')?.addEventListener('change', renderCoreElementOptions);

  document.getElementById('btn-followup-start')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const targetId = document.getElementById('followup-target-select')?.value ?? '';
    const runId = document.getElementById('followup-run-select')?.value ?? '';
    if (!targetId) { showToast('請先加入詢問對象'); return; }
    if (!runId) { showToast('請先完成元素級分析，或該分析已因來源修訂過期'); return; }
    const maxFollowUpRounds = Number(document.getElementById('followup-max-rounds')?.value || 3);
    const maxQuestionsPerRound = Number(document.getElementById('followup-max-questions')?.value || 2);
    try {
      await call('followup.start', {
        caseId: selectedCase.caseId, targetId, runId, maxFollowUpRounds, maxQuestionsPerRound
      });
      showToast('已依要件缺口建立追問草稿；請逐題人工審查');
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) { showToast(err.message); }
  });

  document.getElementById('btn-followup-refresh')?.addEventListener('click', async () => {
    if (selectedCase) await reloadCaseDetails(selectedCase.caseId);
  });

  document.getElementById('btn-followup-end')?.addEventListener('click', async () => {
    if (!selectedCase) return;
    const reviewer = followUpReviewer();
    if (!reviewer) { showToast('請先輸入審查者'); return; }
    try {
      await call('followup.end', { caseId: selectedCase.caseId, reviewer });
      showToast('已由人工結束追問工作階段');
      await reloadCaseDetails(selectedCase.caseId);
    } catch (err) { showToast(err.message); }
  });
  for (const id of ['btn-egress-cancel', 'btn-close-egress-modal'])
    document.getElementById(id)?.addEventListener('click', () => { void cancelEgress(); });
  document.getElementById('egress-confirm-check')?.addEventListener('change', event => {
    const allowed = pendingEgress?.decision === 'AllowApproved' ||
      (pendingEgress?.kind === 'connection' && pendingEgress?.decision === 'AllowSynthetic');
    document.getElementById('btn-egress-confirm').disabled = !event.target.checked || !allowed;
  });
  document.getElementById('btn-egress-confirm')?.addEventListener('click', async () => {
    const preview = pendingEgress;
    const connection = preview?.kind === 'connection';
    if (!preview || !(preview.decision === 'AllowApproved' || (connection && preview.decision === 'AllowSynthetic')) ||
        !document.getElementById('egress-confirm-check').checked) return;
    if (!connection && (selectedCase?.caseId !== preview.caseId ||
        currentSources[currentSources.length - 1]?.revision !== preview.revision)) {
      await cancelEgress();
      showToast('案件或來源已變更，請重新預覽');
      return;
    }
    pendingEgress = null;
    egressGeneration++;
    document.getElementById('modal-egress-preview').hidden = true;
    try {
      const result = await call(connection ? 'ai.test_connection' : 'ai.send', {
        caseId: preview.caseId, revision: preview.revision, previewId: preview.previewId,
        payloadSha256: preview.payloadSha256, mappingSha256: preview.mappingSha256,
        dataClass: preview.dataClass, confirmed: true,
      });
      if (connection) {
        const status = document.getElementById('ai-settings-status');
        if (status) status.textContent = `連線成功：${result.provider}｜${result.model}`;
        showToast('AI 連線測試成功');
      } else {
        showToast('AI 草稿已產生，請人工查核');
        if (selectedCase?.caseId === preview.caseId) await reloadCaseDetails(preview.caseId);
      }
    } catch (err) { showToast(`送出失敗：${err.message}`); }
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
      const result = await call('ai.save_settings', { name: 'default', provider, model, baseUrl: '', apiKey, isDefault: true });
      document.getElementById('ai-key-input').value = '';
      if (status) status.textContent = `已儲存：${result.provider}｜${result.model}${result.keySaved ? '｜Key 僅暫存於本次執行記憶體' : result.hasKey ? '｜Key 維持原設定' : '｜尚未設定 Key'}`;
      showToast('已儲存 AI 設定');
    } catch (err) {
      if (status) status.textContent = `儲存失敗：${err.message}`;
      showToast(err.message);
    }
  });

  document.getElementById('btn-ai-test')?.addEventListener('click', async () => {
    const status = document.getElementById('ai-settings-status');
    await cancelEgress();
    const generation = egressGeneration;
    try {
      const preview = await call('ai.prepare_connection', {});
      if (generation !== egressGeneration) {
        await call('ai.cancel', { caseId: preview.caseId, previewId: preview.previewId });
        return;
      }
      if (status) status.textContent = '請先確認連線測試外傳預覽';
      showEgressPreview(preview, `虛構連線測試｜${preview.provider}｜${preview.model}`);
    } catch (err) {
      if (status) status.textContent = `預覽失敗：${err.message}`;
      showToast('連線測試預覽失敗');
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
