(function() {
  'use strict';

  // 案情→stateMap 映射（研究用關鍵詞骨架；不作事實或法律結論）
  // 情境詞庫：依元件 id 比對案情中的關鍵詞
  const CONTEXT_KEYWORDS = {
    'E-221-001': ['性交', '性行為', '做那件事', '性關係', '姦'],
    'E-221-002': ['強暴', '暴力', '勒住', '壓', '打', '毆'],
    'E-221-003': ['脅迫', '恐嚇', '威脅', '叫我不', '逼'],
    'E-221-004': ['恐嚇', '威脅', '警告'],
    'E-221-005': ['催眠', '麻醉', '下藥', '藥劑', '迷姦'],
    'E-221-006': ['不同意', '不願意', '違反', '拒絕', '不敢', '不能抗拒', '動不了', '無法抗拒'],
    'E-221-007': ['故意', '明知', '知道'],
    'E-TE-001': ['竊取', '偷', '拿走', '取走', '未結帳', '順手'],
    'E-TE-002': ['離開', '消失', '不見', '短少', '遺失'],
    'E-TE-003': ['故意', '打算', '意圖', '為了', '未結帳', '未付錢', '沒付'],
    'E-TE-004': ['受託', '保管', '託付', '交給我'],
    'E-TE-005': ['業務', '職務'],
    'E-TE-006': ['故意', '打算', '意圖'],
    'E-TE-007': ['遺失物', '拾得', '撿到', '撿'],
    'E-TE-008': ['據為己有', '拿走'],
    'E-TE-009': ['未遂', '還沒'],
    'E-TE-010': ['侵入住宅', '闖入', '潛入'],
    'E-TE-011': ['毀越', '破壞門', '撬開'],
    'E-TE-012': ['兇器', '刀', '武器'],
    'E-TE-013': ['結夥', '三人以上', '共同'],
    'E-TE-014': ['災害', '火災', '水災'],
    'E-TE-015': ['車站', '機場', '公共場所'],
    'E-FR-001': ['詐', '騙', '假', '冒'],
    'E-FR-002': ['交付', '匯款', '轉帳', '付款', '給錢'],
    'E-FR-003': ['意圖', '故意', '打算'],
    'E-FR-004': ['取得', '到帳', '收', '收到'],
    'E-FR-005': ['不正方法', '虛偽資料', '輸入'],
    'E-FR-006': ['100萬', '一百萬', '高額', '級距'],
    'E-FR-007': ['冒用', '公務員', '三人以上', '傳播', '散布', '電腦合成', 'deepfake'],
    'E-FR-008': ['複合', '加重二分之一', '境外'],
    'E-HD-001': ['傷害', '打', '毆', '推', '掌摑', '撞'],
    'E-HD-002': ['故意', '明知'],
    'E-HD-003': ['傷', '瘀', '骨折', '就醫', '驗傷'],
    'E-HD-004': ['重傷', '殘廢', '機能'],
    'E-HD-005': ['死亡', '死了', '身亡'],
    'E-HD-006': ['以物', '藥', '電', '光', '熱氣'],
    'E-HD-007': ['過失', '不小心', '疏忽'],
    'E-HD-008': ['過失', '注意'],
    'E-HD-009': ['重傷', '過失'],
    'E-HD-010': ['死亡', '過失致死'],
    'E-HD-011': ['過失', '注意'],
    'E-HD-012': ['家暴', '家庭暴力', '夫妻', '配偶', '家庭成員'],
    'E-HD-013': ['未遂'],
    'E-HD-014': ['保護令', '違反保護令'],
    'E-HD-015': ['緊急安置', '安置'],
    'E-HD-016': ['通報'],
    'E-DF-011': ['侮辱', '罵', '白目', '羞辱', '公然'],
    'E-DF-012': ['故意', '明知'],
    'E-DF-013': ['公然', '公開', '眾人', '多人', '在場'],
    'E-DF-014': ['誹謗', '散布', '指摘', '傳述'],
    'E-DF-015': ['意圖散布', '故意'],
    'E-DF-016': ['事實', '具體', '指摘'],
    'E-DF-017': ['名譽', '受損', '影響'],
    'E-PD-001': ['吐氣', '酒測', '0.25', '酒精濃度'],
    'E-PD-002': ['血液', '0.5', '酒精濃度'],
    'E-PD-003': ['毒品', '愷他命', '安非他命', '服藥', '管制'],
    'E-PD-004': ['駕駛', '騎', '開車', '動力交通'],
    'E-PD-005': ['飲酒', '喝酒', '服藥'],
    'E-PD-006': ['公共危險', '事故', '肇事'],
    'E-PD-007': ['死傷', '死亡', '受傷'],
    'E-TR-001': ['0.15', '0.18', '0.2', '酒測'],
    'E-TR-002': ['0.25', '0.5', '酒測'],
    'E-TR-003': ['毒品', '服藥'],
    'E-TR-004': ['追越', '闖紅燈', '逆道', '危險駕駛', '蛇行'],
    'E-TR-005': ['公共危險'],
    'E-TR-006': ['逃逸', '離開現場', '未停'],
    'E-TR-007': ['受傷'],
    'E-TR-008': ['死亡'],
    'E-TR-009': ['拒測', '拒絕'],
    'E-TR-010': ['無照', '未取得駕照'],
    'E-DR-001': ['海洛因', '鴉片', '嗎啡'],
    'E-DR-002': ['甲基安非他命', 'LSD', '愷他命', '搖頭丸'],
    'E-DR-003': ['安非他命', '安非他酮'],
    'E-DR-004': ['第四級', 'FM2'],
    'E-DR-005': ['持有', '第一級'],
    'E-DR-006': ['持有', '第二級'],
    'E-DR-007': ['販賣', '賣', '第一級'],
    'E-DR-008': ['販賣', '賣', '第二級'],
    'E-DR-009': ['販賣', '賣', '第三級'],
    'E-DR-010': ['販賣', '賣', '第四級'],
    'E-DR-011': ['意圖販賣', '賣'],
    'E-DR-012': ['數量', '公克'],
    'E-DR-013': ['知道', '知道在用'],
    'E-SH-001': ['性騷擾', '摸', '觸摸', '襲胸', '親', '抱'],
    'E-SH-002': ['不願意', '不要', '拒絕', '不爽'],
    'E-SH-003': ['性', '性別', '性暗示'],
    'E-SH-004': ['不及抗拒', '來不及', '親吻', '擁抱', '觸摸'],
    'E-SH-005': ['意圖', '故意'],
    'E-SH-006': ['職場', '公司', '同事', '主管', '僱傭'],
    'E-SH-007': ['學校', '老師', '學生', '教育'],
    'E-FG-001': ['偽造', '假造', '製作假'],
    'E-FG-002': ['變造', '修改'],
    'E-FG-003': ['印章', '印文', '署押', '簽名'],
    'E-FG-004': ['損害', '損失', '去借'],
    'E-FG-005': ['故意', '明知'],
    'E-FG-006': ['行使', '使用'],
    'E-FG-007': ['公務員', '登載', '明知不實'],
    'E-FG-008': ['公印', '政府'],
    'E-GB-001': ['賭博', '賭', '麻將', '撲克', '簽賭'],
    'E-GB-002': ['意圖', '想贏'],
    'E-GB-003': ['財物', '現金', '錢', '籌碼'],
    'E-GB-004': ['公眾', '場所', '店'],
    'E-GB-005': ['供給場所', '場所', '租'],
    'E-GB-006': ['聚眾', '多人'],
    'E-GB-007': ['意圖營利', '營利'],
    'E-IN-001': ['恐嚇', '威脅', '警告', '讓我出不了'],
    'E-IN-002': ['意圖', '故意'],
    'E-IN-003': ['害怕', '畏怖', '恐懼', '不安'],
    'E-IN-004': ['交付', '給錢', '錢'],
    'E-IN-005': ['強制', '強暴', '脅迫'],
    'E-IN-006': ['拘禁', '關', '鎖', '不准離開'],
    'E-CP-001': ['入侵', '駭', '破解', '盜用帳號', '登入'],
    'E-CP-002': ['刪除', '變更', '取得', '電磁紀錄', '帳號資料'],
    'E-CP-003': ['干擾', '當機', '癱瘓'],
    'E-CP-004': ['損害', '損失'],
    'E-CP-005': ['營利', '意圖'],
    'E-CP-006': ['病毒', '程式', '木馬'],
    'E-OB-001': ['公然', '猥褻', '裸露'],
    'E-OB-002': ['意圖', '供人觀覽', '故意'],
    'E-OB-003': ['散布', '販賣', '陳列', '傳給'],
    'E-OB-004': ['意圖', '故意'],
    'E-OB-005': ['兒少', '未滿十八', '性剝削', '性交易'],
    'E-OB-006': ['性', '性別'],
    'E-OB-007': ['拍攝', '製造', '重製', '性影像'],
    'E-RB-001': ['搶奪', '搶'],
    'E-RB-002': ['意圖', '故意'],
    'E-RB-003': ['強暴', '脅迫', '藥劑', '催眠'],
    'E-RB-004': ['意圖', '故意'],
    'E-RB-005': ['擄人', '勒贖', '綁架'],
    'E-RB-006': ['勒贖', '意圖'],
    'E-RB-007': ['防護贓物', '脫免逮捕', '湮滅', '當場施以'],
    'E-RB-008': ['兇器', '侵入'],
    'E-RB-009': ['死亡', '重傷'],
  };

  function mapTextToState(text, elements) {
    const stateMap = {};
    for (const el of (elements.elements || [])) {
      const kws = CONTEXT_KEYWORDS[el.id] || [];
      const matched = kws.some(k => text.includes(k));
      stateMap[el.id] = {
        status: matched ? '推論符合' : '資料不足',
        source_raw: matched ? ['案情摘要'] : [],
        source_type: '被害人陳述',
        source_count: matched ? 1 : 0,
      };
    }
    return stateMap;
  }

  window.__ruleEngineRunFromState = function(chapterId, ch, stateMap) {
    return window.RuleEngine.runFromData(ch.charges, ch.elements, ch.exclusions, stateMap).s14_output;
  };

  window.__ruleEngineRun = function(chapterId, ch, text) {
    return window.__ruleEngineRunFromState(chapterId, ch, mapTextToState(text, ch.elements));
  };

  window.__questionEngineRunFromState = function(chapterId, ch, stateMap, identity) {
    return window.QuestionEngine.generateQuestions(chapterId, stateMap, ch.charges, ch.elements, identity);
  };

  window.__questionEngineRun = function(chapterId, ch, text, identity) {
    return window.__questionEngineRunFromState(chapterId, ch, mapTextToState(text, ch.elements), identity);
  };

  // ===== 狀態 =====
  const state = {
    chapters: {},       // chapter_id -> {elements, charges, exclusions}
    role: null,
    chapter: null,
    lastOutput: null,
  };
  const ROLES = ['被害人', '被告', '證人', '關係人'];

  // ===== 工具 =====
  function $(id) { return document.getElementById(id); }
  function showError(msg) {
    $('error-box').textContent = msg;
    $('error-box').hidden = false;
    $('main').hidden = true;
  }
  function clearError() { $('error-box').hidden = true; }

  async function fetchJson(path) {
    const response = await fetch(path);
    if (!response.ok) throw new Error(`${path}（HTTP ${response.status}）`);
    return response.json();
  }

  // ===== 載入全部罪章 =====
  async function loadAll() {
    try {
      const known = ['criminal_221','criminal_computer','criminal_defame','criminal_drugs','criminal_forgery','criminal_fraud','criminal_gambling','criminal_harm_dv','criminal_intimidation','criminal_obscenity','criminal_public_danger','criminal_robbery','criminal_sexual_harassment','criminal_theft_embezzle','criminal_traffic'];
      for (const ch of known) {
        const [els, chs, exs] = await Promise.all([
          fetchJson(`../00_資料/罪章/${ch}/elements.json`),
          fetchJson(`../00_資料/罪章/${ch}/charges.json`),
          fetchJson(`../00_資料/罪章/${ch}/exclusions.json`),
        ]);
        state.chapters[ch] = { elements: els, charges: chs, exclusions: exs };
      }
      $('loading').hidden = true;
      $('main').hidden = false;
      renderRoles();
      renderChapters();
    } catch (e) {
      $('loading').hidden = true;
      showError(`載入失敗：${e.message}。請確認由倉庫根目錄提供靜態檔案，且未輸入任何真實案件資料。`);
    }
  }

  // ===== 渲染 =====
  function renderRoles() {
    const group = $('role-group');
    group.replaceChildren();
    ROLES.forEach((role, index) => {
      const input = document.createElement('input');
      input.type = 'radio';
      input.id = `role-${index}`;
      input.name = 'role';
      input.value = role;
      input.required = true;
      const label = document.createElement('label');
      label.htmlFor = input.id;
      label.append(input, document.createTextNode(role));
      group.append(label);
    });
    group.addEventListener('change', event => { state.role = event.target.value; });
  }

  function renderChapters() {
    const select = $('chapter-select');
    for (const [id, data] of Object.entries(state.chapters)) {
      const option = document.createElement('option');
      option.value = id;
      option.textContent = (data.elements.chapter_name || id).replace('族群', '');
      select.append(option);
    }
    select.addEventListener('change', event => { state.chapter = event.target.value; });
  }

  function run() {
    if (!$('case-form').reportValidity()) return;
    const text = $('case-text').value.trim();
    clearError();
    const ch = state.chapters[state.chapter];
    const ruleResult = window.__ruleEngineRun(state.chapter, ch, text);
    const questions = window.__questionEngineRun(state.chapter, ch, text, state.role);
    state.lastOutput = { ruleResult, questions, chapter: state.chapter, role: state.role, text };
    renderResult();
  }

  function appendHeading(container, text) {
    const heading = document.createElement('h3');
    heading.className = 'section-title';
    heading.textContent = text;
    container.append(heading);
  }

  function appendWarnings(container, title, items) {
    if (!items?.length) return;
    appendHeading(container, title);
    const list = document.createElement('ul');
    list.className = 'warnings';
    for (const item of items) {
      const row = document.createElement('li');
      row.textContent = item;
      list.append(row);
    }
    container.append(list);
  }

  function chargeState(charge, ruleResult) {
    if (charge.is_variant_of) {
      return (ruleResult.candidate_charges || []).includes(charge.id) ? '可能涉及' : '資料不足';
    }
    return ruleResult.charge_states?.[charge.id] || '資料不足';
  }

  function renderResult() {
    const { ruleResult, questions, chapter, role } = state.lastOutput;
    const ch = state.chapters[chapter];
    const summary = $('result-summary');
    summary.replaceChildren();
    for (const text of [`角色：${role}`, `罪章：${ch.elements.chapter_name || chapter}`]) {
      const badge = document.createElement('span');
      badge.className = 'badge';
      badge.textContent = text;
      summary.append(badge);
    }

    const charges = $('result-charges');
    charges.replaceChildren();
    appendHeading(charges, '規則候選、要件狀態與反證自檢');
    const scroll = document.createElement('div');
    scroll.className = 'table-scroll';
    const table = document.createElement('table');
    const caption = document.createElement('caption');
    caption.textContent = '候選僅為研究草稿，不代表犯罪成立';
    table.append(caption);
    const header = document.createElement('tr');
    for (const text of ['罪名', '條號', '狀態', '反證自檢']) {
      const cell = document.createElement('th');
      cell.scope = 'col';
      cell.textContent = text;
      header.append(cell);
    }
    const thead = document.createElement('thead');
    thead.append(header);
    table.append(thead);
    const tbody = document.createElement('tbody');
    for (const charge of ch.charges.charges) {
      const row = document.createElement('tr');
      for (const text of [charge.name, charge.article, chargeState(charge, ruleResult)]) {
        const cell = document.createElement('td');
        cell.textContent = text;
        row.append(cell);
      }
      const check = document.createElement('td');
      const evidence = ruleResult.counter_evidence?.[charge.id];
      check.textContent = evidence ? (evidence.has_doubt ? '判定疑義' : '通過') : '—';
      row.append(check);
      tbody.append(row);
    }
    table.append(tbody);
    scroll.append(table);
    charges.append(scroll);
    appendWarnings(charges, '反證自檢警告', (ruleResult.warnings || []).map(item => `${item.charge}：${item.message}`));
    appendWarnings(charges, 'R43 法人警告', (ruleResult.actor_warnings || []).map(item => item.message));
    appendWarnings(charges, '開放構成要件（6C/R21）',
      (ruleResult.open_constitution || []).map(item => `${item.element_name}：${item.message}`));

    const resultQuestions = $('result-questions');
    resultQuestions.replaceChildren();
    appendHeading(resultQuestions, `S-11 問句佇列（${questions.length} 題）`);
    const stageNames = { A: '自由陳述段', E: '證據保全段', B: '缺口聚焦段', C: '結尾開放段' };
    let lastStage = null;
    for (const question of questions) {
      if (question.stage !== lastStage) {
        appendHeading(resultQuestions, stageNames[question.stage] || question.stage);
        lastStage = question.stage;
      }
      const item = document.createElement('div');
      item.className = 'q-item';
      const text = document.createElement('div');
      text.className = 'q';
      text.textContent = `${question.type === '封閉' ? '〔確認〕' : ''}${question.text}`;
      const answer = document.createElement('div');
      answer.className = 'a';
      answer.textContent = '答：';
      const meta = document.createElement('div');
      meta.className = 'meta';
      const generator = question.generated_by === 'rule_fallback' ? '[離線通用問句]' : '[規則庫]';
      const bindings = question.bound_elements || (question.bound_element ? [question.bound_element] : []);
      meta.textContent = `${generator}${bindings.length ? ` 綁定 ${bindings.join('、')}` : ''}`;
      item.append(text, answer, meta);
      resultQuestions.append(item);
    }

    $('step4').hidden = false;
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    $('step4').scrollIntoView({ behavior: reducedMotion ? 'auto' : 'smooth' });
  }

  // ===== 匯出/複製 =====
  function buildText() {
    const { ruleResult, questions, chapter, role, text } = state.lastOutput;
    const ch = state.chapters[chapter];
    const lines = [];
    lines.push('一、案件內容');
    lines.push(text);
    lines.push('');
    lines.push('二、角色與版本');
    lines.push(`角色：${role}`);
    lines.push(`罪章：${ch.elements.chapter_name || chapter}`);
    lines.push('');
    lines.push('三、規則候選、要件狀態與反證自檢');
    for (const c of ch.charges.charges) {
      const evidence = ruleResult.counter_evidence?.[c.id];
      const check = evidence ? (evidence.has_doubt ? '判定疑義' : '通過') : '—';
      lines.push(`- ${c.name}（${c.article}）：${chargeState(c, ruleResult)}；反證自檢：${check}`);
    }
    lines.push('');
    lines.push('四、S-11 問句佇列');
    const stageNames = { A: 'A 自由陳述段', E: 'E 證據保全段', B: 'B 缺口聚焦段', C: 'C 結尾開放段' };
    let lastStage = null;
    for (const q of questions) {
      if (q.stage !== lastStage) { lines.push(''); lines.push(`─── ${stageNames[q.stage] || q.stage} ───`); lines.push(''); lastStage = q.stage; }
      lines.push(`問：${q.text}`);
      lines.push('答：');
    }
    return lines.join('\n');
  }

  // ===== 事件綁定 =====
  $('case-form').addEventListener('submit', event => {
    event.preventDefault();
    run();
  });
  document.addEventListener('keydown', event => {
    if (event.ctrlKey && event.key === 'Enter' && !event.isComposing) {
      event.preventDefault();
      run();
    }
  });
  $('btn-clear').addEventListener('click', () => {
    $('case-form').reset();
    state.role = null;
    state.chapter = null;
    state.lastOutput = null;
    $('step4').hidden = true;
    $('export-area').hidden = true;
    $('export-area').textContent = '';
    $('case-text').focus();
  });
  $('btn-copy').addEventListener('click', async () => {
    const t = buildText();
    try { await navigator.clipboard.writeText(t); alert('已複製'); }
    catch (e) {
      $('export-area').textContent = t;
      $('export-area').hidden = false;
      alert('剪貼簿不可用，已顯示全文請手動複製');
    }
  });
  $('btn-export').addEventListener('click', () => {
    const t = buildText();
    const now = new Date();
    const pad = n => String(n).padStart(2, '0');
    const fname = `研究問句_${now.getFullYear()}${pad(now.getMonth()+1)}${pad(now.getDate())}_${pad(now.getHours())}${pad(now.getMinutes())}.txt`;
    const blob = new Blob([t], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = fname;
    a.click();
    URL.revokeObjectURL(url);
  });
  $('btn-print').addEventListener('click', () => window.print());

  // ===== 啟動 =====
  loadAll();
})();
