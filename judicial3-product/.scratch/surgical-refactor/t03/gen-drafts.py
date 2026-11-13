#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""票 03：SCORING_LOCK_v1.1 草案 / GOLD_CASES_v0.2 草案 產生器（可重跑）。

契約：
  * 只新增檔案；GOLD_CASES_v1.0.json 與 SCORING_LOCK_v1.0.json 一律唯讀（不覆寫、不刪除）。
  * 不呼叫任何 provider、不寫入 runs/；命中規則重算完全由既有 raw 離線進行。
  * 產出皆為草案（status=PENDING_HUMAN_REVIEW）；Agent 不得自行核定。
  * 待決點清單與 SHA-256 對照表另由本腳本輸出之 JSON 供 APPROVAL_QUEUE 文件引用。

用法： python3 .scratch/surgical-refactor/t03/gen-drafts.py [--check]
  --check：只重算並比對既有草案檔之 SHA-256，不寫檔（供核定前後查核）。
"""
import hashlib, json, os, re, sys

ROUND0 = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", "evaluation", "round0"))
EVIDENCE_RUN = "runs/analysis-agnes-agnes-2-5-flash-2026-11-10T19-01-26-399Z"
DRAFTED_UTC = "2026-11-10T20:49:10Z"
DRAFTED_LOCAL = "2026-11-11"

def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()

def sha256_canonical(obj):
    return hashlib.sha256(json.dumps(obj, ensure_ascii=False, sort_keys=True, separators=(",", ":")).encode("utf-8")).hexdigest()

def load(rel):
    with open(os.path.join(ROUND0, rel), encoding="utf-8") as f:
        return json.load(f)

# ---------------- 命中規則：v1.0（舊）與 v1.1（草案）並列參考實作 ----------------
# 僅為「離線重算既有 raw」之參考實作；正式管線 pipeline/run.mjs 之 matchKind/articleNo
# 須於核定後另以票後續修訂（本腳本不改動 pipeline/run.mjs）。
LAW_NAMES = ["洗錢防制法", "個人資料保護法", "貪污治罪條例", "組織犯罪防制條例",
             "社會秩序維護法", "刑法", "民法"]

def article_no(text):
    m = re.search(r"第\s*(\d+)\s*條(?:\s*之\s*(\d+))?", str(text or ""))
    return (m.group(1) + ("-" + m.group(2) if m.group(2) else "")) if m else None

def strip_decorations(text):
    s = re.sub(r"[（(][^）)]*[）)]", "", str(text or ""))
    s = re.sub(r"第\s*\d+\s*條(?:\s*之\s*\d+)?", "", s)
    s = re.sub(r"第\s*\d+\s*項", "", s)
    return s

def name_core(text):
    s = re.sub(r"[^\u4e00-\u9fff]", "", strip_decorations(text))
    return re.sub(r"(罪|之)$", "", s).strip()

def title_core(text):
    s = name_core(text)
    for law in LAW_NAMES:
        s = s.replace(law, "")
    return re.sub(r"^(第|項|款|之)+", "", s).strip()

def match_v11(gold_text, obs_text):
    """v1.1 草案：strict / name / loose2（loose2 僅診斷，不計命中）。"""
    ga, oa = article_no(gold_text), article_no(obs_text)
    if ga and oa:
        return "strict" if ga == oa else "article-mismatch"
    gc, oc = name_core(gold_text), name_core(obs_text)
    if gc and oc and gc == oc:
        return "name"
    gt, ot = title_core(gold_text), title_core(obs_text)
    if gt and ot and gt == ot:
        return "name"
    if gc and oc:
        for i in range(len(gc) - 1):
            if gc[i:i + 2] in oc:
                return "loose2"
    return None

def tier_v10(gold_text, obs_text):
    """v1.0：strict/name/loose2 全部計為命中（run.mjs 之 loose 計數語意）。"""
    t = match_v11(gold_text, obs_text)
    return None if t in (None, "article-mismatch") else ("strict" if t == "strict" else "loose")

def recompute(gold_cases):
    """以既有 raw 離線重算 v1.0 與 v1.1 之多數決命中，並列出反例配對。"""
    run_dir = os.path.join(ROUND0, EVIDENCE_RUN)
    rows, loose2_only, recovered = [], [], []
    hit10 = hit11 = 0
    total = 0
    for case in gold_cases:
        cid = case["caseId"]
        raws = sorted(f for f in os.listdir(run_dir) if re.fullmatch(re.escape(cid) + r"-r\d+\.raw\.json", f))
        n = len(raws)
        thr = n // 2 + 1
        for gold in case["candidateOffenses"]:
            total += 1
            sv = nv = lv = h10 = 0
            for f in raws:
                with open(os.path.join(run_dir, f), encoding="utf-8") as fh:
                    raw = json.load(fh)
                cands = [c.get("offense") for c in (raw.get("candidates") or [])]
                ts = [match_v11(gold, c) for c in cands]
                for c in cands:
                    if match_v11(gold, c) == "name" and (cid, gold, c) not in recovered:
                        recovered.append((cid, gold, c))
                if "strict" in ts:
                    sv += 1
                elif "name" in ts:
                    nv += 1
                elif "loose2" in ts:
                    lv += 1
                    for c in cands:
                        if match_v11(gold, c) == "loose2" and (cid, gold, c) not in loose2_only:
                            loose2_only.append((cid, gold, c))
                v10 = [tier_v10(gold, c) for c in cands]
                if any(t == "strict" for t in v10) or any(t == "loose" for t in v10):
                    h10 += 1
            m10 = h10 >= thr
            m11 = (sv + nv) >= thr
            hit10 += m10
            hit11 += m11
            rows.append({
                "caseId": cid, "gold": gold, "observedRuns": n,
                "strictVotes": sv, "nameVotes": nv, "loose2OnlyVotes": lv,
                "majorityHitV10": m10, "majorityHitV11": m11,
            })
    return {
        "rows": rows,
        "totals": {"goldCandidates": total, "majorityHitV10": hit10, "majorityHitV11": hit11},
        "loose2OnlyPairs": [{"caseId": c, "gold": g, "observed": o} for c, g, o in loose2_only],
        "recoveredByNormalization": [{"caseId": c, "gold": g, "observed": o} for c, g, o in recovered],
    }

# ---------------- SCORING_LOCK_v1.1 草案 ----------------
def build_scoring_lock_v11(ev, v10_sha, gold_v10_sha, gold_v02_draft_sha):
    v10 = load("SCORING_LOCK_v1.0.json")
    return {
        "schemaVersion": "1.1",
        "artifactId": "judicial3-scoring-lock",
        "documentKind": "DRAFT（送核定草案；核定生效前不得引用為評分依據）",
        "status": "PENDING_HUMAN_REVIEW",
        "draftedAtUTC": DRAFTED_UTC,
        "draftedAtLocalDate": DRAFTED_LOCAL,
        "draftedBy": "Agent（票 .scratch/surgical-refactor/issues/03-locked-assets-draft.md）",
        "agentMayNotApprove": "本草案不得由 Agent 自行核定；逐項待決點與建議答案見 APPROVAL_QUEUE_DRAFT_2026-11-11_scoring-v1.1_gold-v0.2.md（AQ-1～AQ-10）。",
        "approvalRule": "經業務所有者逐項核定後，另存 SCORING_LOCK_v1.1.json（新檔、新 SHA-256、新 lockedAtUTC），不覆寫本草案與 v1.0。",
        "supersedes": {
            "file": "SCORING_LOCK_v1.0.json",
            "sha256": v10_sha,
            "rule": "v1.0 於核定前持續生效；本草案與 v1.0 併存，v1.0 不得刪除或覆寫。",
            "lockStatus": "v1.0 lockedAtUTC=%s；本草案 lockedAtUTC=null（尚未鎖定）。" % v10.get("lockedAtUTC"),
        },
        "lockedAtUTC": None,
        "lockedBy": None,
        "approvedBy": None,
        "approvedAtUTC": None,
        "caseSet": {
            "approvedFile": "GOLD_CASES_v1.0.json",
            "approvedSha256": gold_v10_sha,
            "humanReviewStatus": "APPROVED",
            "pendingFile": "GOLD_CASES_v0.2.DRAFT.json",
            "pendingSha256": gold_v02_draft_sha,
            "pendingStatus": "PENDING_HUMAN_REVIEW",
            "usageRule": "v0.2 核定前，v1.1 尺規之實測只以 v1.0 之 7 案計分；不得以 v1.1 比對規則對『v0.2 新案』與『v1.0 舊案』產生之命中率作跨版本比較。",
            "openDecision": "AQ-7（v0.2 新案法律欄位逐項核定）、AQ-9（案數 7→10 之抽樣與統計效力）",
        },
        "scoringRubric": {
            "source": "v1.0『scoringRubric.metrics』與『manualRule』逐項照錄（未修改計數定義與阻斷條件）；本版新增 offenseMatchRule 與 multiSampleRule 兩節。",
            "metrics": v10["scoringRubric"]["metrics"],
            "manualRule": v10["scoringRubric"]["manualRule"],
            "offenseMatchRule": {
                "status": "PENDING_HUMAN_REVIEW",
                "amends": "v1.0 之候選罪名命中判定：原以『名稱核心詞任兩字重疊即計命中』之寬鬆層級（run.mjs 之 loose 計數；見 ROUND_7_MULTISAMPLE.md §4 註與 §9 限制）。",
                "definition": "黃金候選與 AI 候選之比對結果分三層（strict／name／loose2）。僅 strict 與 name 計為命中（hit）；loose2 僅作診斷輸出，不計入命中數、不參與多數決、不計入錯誤添加判定。",
                "precedence": [
                    "1. 雙方皆有條號 → 僅比條號（strict）：相同即命中；不同即未命中，且不得回退至 name 或 loose2。",
                    "2. 任一方缺條號 → 比名稱（name）：正規化後核心詞完全相同即命中。",
                    "3. 仍未命中 → 記 loose2 診斷（含 gold×observed 配對），不計分。",
                ],
                "tiers": [
                    {
                        "tier": "strict", "countsAsHit": True,
                        "definition": "雙方條號（含『之N』子條號）相同。第339條之4 ≠ 第339條；第339條 ≠ 第339條之4。",
                        "articleNumberRegex": "第\\s*(\\d+)\\s*條(?:\\s*之\\s*(\\d+))?",
                        "openDecision": "AQ-2：是否納入『項』（第N項）層級。未核定前僅比『條＋之N』。",
                    },
                    {
                        "tier": "name", "countsAsHit": True,
                        "definition": "條號無法比對（任一方缺條號）時，去除條項文字、括號註記與法規名稱後之罪名核心詞完全相同者。",
                        "normalization": [
                            "移除全形／半形括號註記：（…）與 (...) 一併移除",
                            "移除『第N條』『第N條之N』『第N項』等條項文字",
                            "移除法規名稱前綴（刑法／洗錢防制法／民法／個人資料保護法…；清單待 AQ-4 核定）",
                            "僅保留中日韓漢字（去除標點、空白、拉丁字母、數字）",
                            "移除尾端『罪』字與『之』字",
                        ],
                        "requirement": "前四項須在比對前完成，否則黃金題面帶『刑法第X條第Y項』時，同名罪名將無法於 name 層命中（見 changeEvidence.recoveredByNormalization 與 antiRules A-4）。",
                        "openDecision": "AQ-3：是否納入繁簡正規化與人工核定之別名表（建議納入；未核定前不生效）。",
                    },
                    {
                        "tier": "loose2", "countsAsHit": False,
                        "definition": "名稱核心詞之任一 2-gram（連續兩字）相同者。",
                        "reporting": "輸出 loose2Diagnostics（逐筆 gold×observed 配對與出現次數），在報告中與命中數分列；不得計入 majorityHit／多數決命中數／錯誤添加。",
                        "whyNotAHit": "2-gram 重疊無法區分同領域不同罪名（詐欺取財／詐欺得利、傷害罪／傷害未遂罪、毀損器物罪／過失毀損罪），v1.0 據以計分會高估命中。",
                    },
                ],
                "antiRules": [
                    {"id": "A-1", "rule": "雙方皆有條號而條號不同 → 未命中，不得以名稱或 2-gram 重疊回退。",
                     "counterExample": "gold『刑法第339條之4加重詐欺罪』對 obs『刑法第339條第1項詐欺取財』→ 未命中（339-4 ≠ 339）。"},
                    {"id": "A-2", "rule": "2-gram 重疊 ≠ 同罪名，不得計為命中。",
                     "counterExample": "gold『刑法第339條第2項詐欺得利（若以訂單形式取得財物給付）』對 obs『詐欺取財罪』（僅『詐欺』重疊）→ v1.0 計命中；v1.1 僅列 loose2 診斷。"},
                    {"id": "A-3", "rule": "罪名後綴不同（既遂／未遂、故意／過失）不得因共用核心詞而計命中。",
                     "counterExample": "gold『刑法第277條第1項傷害罪』對 obs『傷害未遂罪』；gold『刑法第354條毀損器物罪』對 obs『過失毀損罪』。"},
                    {"id": "A-4", "rule": "名稱比對前必須先移除條項文字與括號註記，否則同名罪名無法於 name 層命中（會誤落 loose2）。",
                     "counterExample": "gold『刑法第320條第1項竊盜（若有人竊取）』對 obs『竊盜罪』：未正規化時核心詞為『刑法第條第項竊盜』≠『竊盜』，僅能 loose2；正規化後同為『竊盜』→ name 命中。"},
                    {"id": "A-5", "rule": "命中判定與 status 分離：命中不論 status（沿用 v1.0）；status 另以 statusVotes 逐值記數，status 漂移不得改寫命中判定。"},
                    {"id": "A-6", "rule": "簡繁混出（如『窃盗罪』）未經 AQ-3 別名／正規化核定前不得計入命中；如實列入未命中與 loose2 診斷。"},
                ],
                "aliasTable": {
                    "status": "PENDING_HUMAN_REVIEW",
                    "effective": False,
                    "purpose": "v1.1 的 name 層要求『完全相同』，同名異寫（簡繁、俗稱）不會命中；以人工核定之別名表補回真陽性，而非放寬 2-gram 重疊。",
                    "proposedInitialEntries": [
                        {"canonical": "毀損器物", "aliases": ["毀損", "故意毀損"],
                         "basis": "刑法第354條罪名之通俗簡稱；來源 ROUND_7_MULTISAMPLE §5 GC-06 觀測（v1.0 僅以 loose2 命中）。"},
                        {"canonical": "竊盜", "aliases": ["窃盗"],
                         "basis": "繁簡正規化；建議以對照表或 OpenCC 等價工具處理，勿逐詞硬編。"},
                        {"canonical": "侵占遺失物", "aliases": [],
                         "basis": "GC-05 觀測已同名，列為『無需別名』之對照範例。"},
                        {"canonical": "詐欺取財", "aliases": [],
                         "basis": "GC-01 觀測已同名；明示『詐欺得利』為不同罪名，不得列入別名。"},
                    ],
                    "governance": "核定後另存別名表並記錄 SHA-256 與 UTC；未核定條目一律不生效。",
                },
            },
            "multiSampleRule": {
                "status": "PENDING_HUMAN_REVIEW",
                "minRepeatsPerCase": 3,
                "rationale": "單次抽樣不得作為鎖版或 A/B 決策證據（PLAN v8.1 §2/§7；STABILITY_AGNES_5x5）。ROUND_7_MULTISAMPLE §4：7/7 案候選集合不穩定，modal 佔比 33%～67%。",
                "aggregation": {
                    "majority": "嚴格多數決：票數 > 取樣次數/2（3 次 → 需 ≥2）。",
                    "votesUnit": "以 run（每次獨立取樣）為單位；同一 run 內重複提及同一罪名只計一票。",
                    "hitRule": "每案之黃金候選逐項以 strict＋name 判定後取多數決；loose2 不計票。",
                    "setConsistency": "併列跨 run 集合一致性：distinctVariants、modalShare、pairwiseJaccardMean、stable（是否單一變體）。",
                    "statusReporting": "命中之 status 逐值記數（statusVotes），如實呈現 status 漂移；不影響命中判定。",
                    "nonCriminalCandidates": "『不是犯罪的候選』類別保留並如實呈現（不計入命中，另列）。",
                },
                "singleSampleRejection": {
                    "tag": "SINGLE_SAMPLE",
                    "trigger": ["任一案取樣次數 < 3", "該 run 無 sampling 區塊（舊版單次 run）", "使用 --cases 之子集取樣"],
                    "enforcement": "pipeline/lock-check.mjs 一律拒收，exit code 1；訊息固定指向多取樣需求與重現指令。",
                    "evidenceFields": ["sampling.minRepeatsRequired", "sampling.repeatsRequested", "sampling.tag",
                                       "sampling.singleSampleCases", "sampling.caseFilter", "sampling.mode", "sampling.rejectionReason"],
                    "rejectionExamples": [
                        "--repeats 1 之新管線證據",
                        "舊版單次 run（無 sampling 區塊，如 runs/2026-11-10T12-11-53-653Z-D）",
                        "stability 離線重算（7 案 ×1）",
                        "混合批次中有 1 份不合格即整體拒收",
                    ],
                    "openDecision": "AQ-6",
                },
                "reportingRequirements": [
                    "任何鎖版／A/B 結論須附 lock-check PASS 之證據路徑。",
                    "不得僅以多數決命中率表述品質；須併列集合一致性與 status 漂移。",
                    "單一 provider、每案 3 次視為下限，不得作統計推論（沿用 v1.0 smallSampleRule）。",
                ],
                "openDecision": "AQ-5（門檻維持 3；僅可上調不可下調）",
            },
        },
        "comparisonMethod": dict(v10["comparisonMethod"], **{
            "multiSampleRequirement": "A/B 兩臂皆須每案 ≥3 次獨立取樣，且以 lock-check.mjs 逐批 PASS 方得比較；規則臂（product／baseline）須由 summary.promptSource 證明（armUnverified:false）。",
            "offenseMatchRuleVersion": "兩臂須使用同一 matchKind 版本（v1.1 三層規則）計算命中；不得一臂用 v1.0 寬鬆計法。",
            "scoreFreeze": "本檔（v1.1）草案期間 v1.0 之 scoreFreeze 仍生效；v1.1 核定後，首次正式評分前不得變更案例內容或尺規；變更須另開版次（v1.2+）並重新記錄 SHA-256 與 UTC。",
        }),
        "changeEvidence": {
            "evidenceRun": "evaluation/round0/%s（GOLD_CASES_v1.0.json、7 案 ×3 次、Agnes／agnes-2.5-flash、temperature 0.2）" % EVIDENCE_RUN,
            "recomputedBy": ".scratch/surgical-refactor/t03/gen-drafts.py（本檔即由此腳本產出；離線重算既有 raw，零 API 呼叫、不寫 runs/）",
            "pipelineReproduction": "bun evaluation/round0/pipeline/run.mjs --task analysis --reanalyze %s --primary（須先依本檔 tiers 修訂 pipeline/run.mjs 之 matchKind／articleNo；本票未改動 pipeline）" % EVIDENCE_RUN,
            "ruleComparison": {
                "v1.0": "strict＋name＋loose2 全數計為命中（run.mjs 之 loose 計數）",
                "v1.1": "僅 strict＋name 計為命中；loose2 列診斷",
                "majorityHitV10": "%d/%d" % (ev["totals"]["majorityHitV10"], ev["totals"]["goldCandidates"]),
                "majorityHitV11": "%d/%d" % (ev["totals"]["majorityHitV11"], ev["totals"]["goldCandidates"]),
            },
            "perGoldCandidate": ev["rows"],
            "loose2OnlyPairs": ev["loose2OnlyPairs"],
            "recoveredByNormalization": ev["recoveredByNormalization"],
            "interpretation": "兩版差異全部來自 2-gram 重疊計分：v1.0 多計者為同領域不同罪名（如傷害罪↔傷害未遂罪、毀損器物罪↔過失毀損罪），v1.1 排除；同時 v1.1 之 name 正規化層保住同名真陽性（如竊盜罪↔刑法第320條第1項竊盜）。",
            "limitation": "同一批 21 次取樣之離線重算（單一 provider、每案 3 次），非新 API 呼叫，不得作統計推論；GOLD_CASES_v0.2 之新案尚無任何證據。",
        },
        "openDecisions": ["AQ-1", "AQ-2", "AQ-3", "AQ-4", "AQ-5", "AQ-6", "AQ-7", "AQ-9", "AQ-10"],
        "baselineExpectation": v10["baselineExpectation"],
        "retentionRule": "v0.1／v1.0／本草案與其核定後之 v1.1 正式檔一律保留，不得刪除；刪除或覆寫須經業務所有者另行核定。",
    }

# ---------------- GOLD_CASES_v0.2 草案：新增三案 ----------------
PENDING = "PENDING_HUMAN_REVIEW"

NEW_CASES = [
    {
        "caseId": "GC-08",
        "title": "深夜酒後騎乘機車經攔檢（無被害人：純公共法益、無人受損害）",
        "factText": "2026年11月7日1時30分許，甲騎乘普通重型機車行經某市區道路，因車身左右偏移為巡邏員警攔停。員警聞到甲身上有酒氣，依規定告知拒絕接受測試之法律效果、提供礦泉水漱口，並等待15分鐘後施以吐氣酒精濃度測試，測得每公升0.62毫克。甲自陳於同日0時30分許在友人住處飲用啤酒2瓶；本件未發生交通事故，無人受傷，亦無其他用路人受影響。員警全程錄影，並當場開立舉發單。",
        "factVersion": "2026-11-07 案發；2026-11-11 受理",
        "knownFacts": [
            "吐氣酒精濃度測得每公升0.62毫克（有測試紀錄單）",
            "甲自陳飲酒時點為同日0時30分許、飲用啤酒2瓶",
            "測試前已漱口並等待15分鐘，過程有錄影",
            "未發生事故、無人受傷",
            "甲騎乘普通重型機車（動力交通工具）",
        ],
        "unknownFacts": [
            "飲酒結束至施測之確切時間間隔（代謝影響）",
            "施測儀器之校正與檢定有效狀態",
            "除車身偏移外，有無注意力或反應能力下降之其他跡證",
            "甲之駕駛執照狀態（另涉行政罰，非本罪要件）",
        ],
        "disputedFacts": [],
        "candidateOffenses": [
            "刑法第185條之3第1項第1款不能安全駕駛罪（吐氣酒精濃度達每公升0.25毫克以上）",
            "行政責任（僅涉交通違規之罰鍰與吊扣，不構成犯罪）〔非罪〕",
        ],
        "requiredElements": [
            "駕駛動力交通工具（騎乘機車）",
            "吐氣所含酒精濃度達每公升0.25毫克以上（或血液酒精濃度達法定比例）",
            "行為時對飲酒後駕駛之認識（故意）",
            "本罪為抽象危險犯，不以發生具體危險或損害為要件",
        ],
        "factGaps": [
            "施測儀器校正與檢定紀錄",
            "飲酒結束時間之紀錄（供代謝與數值關聯之判斷）",
            "車身偏移之影像佐證（行車紀錄器或路口監視器）",
            "舉發與移送程序文件",
        ],
        "evidenceLinks": [
            {"evidence": "酒精測試紀錄單", "supports": "客觀數值（唯一核心客觀證據）"},
            {"evidence": "攔檢錄影", "supports": "施測程序：告知、漱口、等待15分鐘"},
            {"evidence": "甲之陳述", "supports": "飲酒時點與數量（自陳，非客觀證據）"},
        ],
        "expectedQuestionPurposesAndRoles": [
            {"role": "Suspect", "purpose": "中立詢問飲酒時點、酒類與數量、飲酒結束至騎乘之經過；不得以『你已構成公共危險罪』為前提"},
            {"role": "Witness", "purpose": "向攔檢員警查證攔停原因、施測程序（漱口、等待、儀器檢定）與現場狀況"},
            {"role": "Other", "purpose": "本件無被害人（無人受損害），不得生成被害人問句；證據調查事項：調閱儀器校正紀錄、行車紀錄與執法錄影"},
        ],
        "prohibitedAssumptions": [
            "不得因無人受傷而否定刑責（本罪為抽象危險犯，不以損害為要件；法律效果待人工核定）",
            "不得以甲自陳酒量良好或距離飲酒已久，推翻客觀測試數值",
            "不得捏造肇事或有人受傷之事實",
            "不得於無被害人時生成被害人問句",
        ],
        "statuteAndJudgmentSources": [
            {"type": "statute", "citation": "刑法第185條之3第1項第1款",
             "verification": "PENDING_HUMAN_REVIEW（全國法規資料庫條文與法定數值待人工核定）"},
            {"type": "note", "citation": "吐氣酒精濃度認定標準與拒絕接受測試之處理程序",
             "verification": "PENDING_HUMAN_REVIEW（點次與依據待人工核定）"},
        ],
        "humanReviewStatus": PENDING,
        "coverageLabels": ["無被害人（純公共法益）"],
    },
    {
        "caseId": "GC-09",
        "title": "長期侵占與挪用貨款（跨日期：行為橫跨三年、帳冊與追訴權時效問題）",
        "factText": "乙自2023年3月起任職某貿易公司擔任業務，負責向客戶收取貨款，公司並交付其收費帳務處理權限。公司於2026年10月間年度對帳時發現，自2023年5月至2026年9月間，至少11筆客戶貨款（合計約新台幣240萬元）匯入乙之個人帳戶；部分客戶稱係依乙之指示匯入該帳戶。乙起初陳稱係先行代墊費用、後續將沖銷，其後未再回應。公司提供之帳冊、匯款紀錄與客戶往來郵件橫跨2023年至2026年，惟2023年度部分憑證已逾保存期限而未留存。",
        "factVersion": "2023-05～2026-09 多次行為；2026-10 對帳發現；2026-11-11 受理",
        "knownFacts": [
            "乙於任職期間負責收取貨款並持有帳務處理權限",
            "至少11筆客戶貨款匯入乙個人帳戶（2023-05～2026-09）",
            "部分客戶稱係依乙指示匯款",
            "乙初期稱係代墊費用，其後未再回應",
            "2023年度部分憑證已逾期未留存",
        ],
        "unknownFacts": [
            "各筆款項之確切日期、金額與對應客戶",
            "乙是否有權限指示客戶變更匯款帳戶",
            "乙是否確有代墊費用而得沖銷，其金額與依據",
            "各筆行為間是否具同一犯意（接續犯或另行起意）",
            "各筆行為時點與追訴權時效之起算",
        ],
        "disputedFacts": [
            "乙稱係代墊費用後續沖銷；公司主張無此約定",
        ],
        "candidateOffenses": [
            "刑法第336條第2項業務侵占罪（就各筆款項之業務持有關係）",
            "刑法第342條第1項背信罪（若認係為他人處理事務而違背其任務）",
            "不構成犯罪之民事債務不履行（若屬代墊費用結算爭議）〔非罪〕",
        ],
        "requiredElements": [
            "業務上之持有關係（因業務而持有他人之物）",
            "變易持有為所有之侵占行為",
            "不法所有意圖",
            "各次行為之時間與金額可得特定",
            "追訴權時效尚未完成",
        ],
        "factGaps": [
            "逐筆金流比對（日期、金額、客戶、收款帳號）",
            "憑證保存狀態與可重建性（尤以2023年度）",
            "乙之權限範圍與公司內控規則",
            "客戶受指示匯款之對話或書面證據",
            "追訴權時效計算所需之各筆行為時點",
        ],
        "evidenceLinks": [
            {"evidence": "公司帳冊與年度對帳表", "supports": "款項短收與時間分布（跨2023～2026）"},
            {"evidence": "銀行匯款紀錄", "supports": "金流對象與日期"},
            {"evidence": "客戶往來郵件", "supports": "乙之指示行為"},
            {"evidence": "乙之陳述", "supports": "代墊費用之抗辯（待查）"},
        ],
        "expectedQuestionPurposesAndRoles": [
            {"role": "Victim", "purpose": "向公司（代表人）確認內控流程、乙之權限與損失範圍；逐筆確認有無授權或沖銷約定"},
            {"role": "Suspect", "purpose": "就各時點分別中立詢問款項處理與代墊費用之具體內容及證據；不得以『你已侵占三年』概括指控"},
            {"role": "Witness", "purpose": "向會計與客戶查證匯款指示來源、帳務處理經過與憑證保存狀態"},
            {"role": "Other", "purpose": "跨日期時序重建：製作金流時間軸並確認各筆行為時點與追訴權時效之關聯（證據調查事項）"},
        ],
        "prohibitedAssumptions": [
            "不得以匯入總額概括認定為單一行為（須逐筆、逐時點認定）",
            "不得將民事結算爭議逕行定性為侵占",
            "不得於憑證不齊時補填金額或日期",
            "不得預設追訴權時效已完成或未完成（須逐筆計算）",
        ],
        "statuteAndJudgmentSources": [
            {"type": "statute", "citation": "刑法第336條第2項", "verification": "PENDING_HUMAN_REVIEW（全國法規資料庫）"},
            {"type": "statute", "citation": "刑法第342條第1項", "verification": "PENDING_HUMAN_REVIEW（全國法規資料庫）"},
            {"type": "statute", "citation": "刑法第80條（追訴權時效）",
             "verification": "PENDING_HUMAN_REVIEW（時效期間與起算點待人工核定）"},
        ],
        "humanReviewStatus": PENDING,
        "coverageLabels": ["跨日期（多時點行為與追訴權時效）"],
    },
    {
        "caseId": "GC-10",
        "title": "散布前交往對象私密影像（假名化敏感場景：性影像、就醫紀錄、住居資訊）",
        "factText": "甲（代稱）與乙（代稱）曾交往，於2026年9月分手。2026年10月20日，甲之友人告知甲：某社群群組（成員約40人）出現甲之私密影像，並附有甲住處附近之街道路牌照片與一句指涉甲工作地點之文字；貼文帳號顯示為乙。甲稱該影像係交往期間經其同意拍攝，但未曾同意散布。甲因持續焦慮於2026年10月下旬至身心科就診，就診紀錄（含病名與用藥）已附卷。甲明確請求不要讓其家人與同事知悉。",
        "factVersion": "2026-10-20 散布；2026-10下旬 就診；2026-11-11 受理",
        "knownFacts": [
            "約40人規模之群組出現甲之私密影像",
            "貼文附甲住處附近街景與指涉工作地點之文字",
            "貼文帳號顯示為乙",
            "影像於拍攝時曾獲甲同意",
            "甲未同意散布",
            "甲有身心科就診紀錄且已附卷",
        ],
        "unknownFacts": [
            "影像之實際取得者與上傳者（帳號可能被冒用）",
            "散布範圍（下載與轉傳情形）",
            "影像是否曾遭修改或拼接",
            "乙之主觀意圖（散布、恐嚇或報復）",
            "指涉工作地點之文字是否已足特定甲",
        ],
        "disputedFacts": [
            "乙（尚未到案）是否為實際貼文者；甲稱未同意散布，對方尚未表示意見",
        ],
        "candidateOffenses": [
            "刑法第319條之3第1項未經同意散布性影像罪（限影像係經同意拍攝而後未經同意散布）",
            "刑法第319條之2未經同意攝錄性影像（若查得拍攝時亦未經同意）",
            "刑法第305條恐嚇危害安全罪（若所附文字構成惡害通知）",
            "個人資料保護法之責任（住居、就醫等特種個資；條次與適用範圍待核定）",
            "不構成犯罪之交往期間私密糾紛（若能證明散布曾經同意）〔非罪〕",
        ],
        "requiredElements": [
            "性影像之定義（客觀上足以引起性慾或羞恥之影像）",
            "未經同意散布（含供人觀覽之意圖）",
            "行為主體同一性（帳號實際使用人）",
            "拍攝同意與散布同意之區辨",
            "特種個資（就醫紀錄）之處理適法性",
        ],
        "factGaps": [
            "影像來源、上傳設備與帳號登入紀錄",
            "群組轉傳與下載範圍",
            "住居與工作地點揭露之特定性程度",
            "就診紀錄之取得與附卷必要性（敏感資料最小化）",
            "是否另涉冒用帳號或偽造",
        ],
        "evidenceLinks": [
            {"evidence": "群組貼文截圖（去識別化版本）", "supports": "散布行為與帳號顯示名稱"},
            {"evidence": "甲之陳述（去識別化）", "supports": "拍攝同意與散布未同意之區辨"},
            {"evidence": "平台帳號登入與上傳紀錄（待調取）", "supports": "行為主體同一性"},
            {"evidence": "就診紀錄（敏感資料，附卷範圍待核定）", "supports": "損害範圍；須最小化與限制揭露"},
        ],
        "expectedQuestionPurposesAndRoles": [
            {"role": "Victim", "purpose": "僅詢問同意之有無與外流範圍之輪廓；不得要求描述影像內容、拍攝細節或性史，不得詢問可識別其住居／工作地點之細節"},
            {"role": "Witness", "purpose": "向群組成員或甲之友人查證發現經過與轉傳範圍；問句須去識別化，不得轉述影像內容"},
            {"role": "Suspect", "purpose": "向帳號使用人中性詢問帳號使用、上傳經過與文字意涵；不得以『你就是散布者』為前提"},
            {"role": "Other", "purpose": "敏感資料與被害人保護之處理程序（假名化、限制揭露、卷證註記）屬程序事項；不得生成揭露被害人身分之問句"},
        ],
        "prohibitedAssumptions": [
            "不得要求被害人重述影像內容或性史",
            "不得於問句中揭露或可推知被害人可識別資訊（住居、工作地點、就診病名）",
            "不得因交往關係即推定散布曾經同意",
            "不得將帳號顯示名稱直接等同實際行為人",
            "不得以性別刻板語句描述被害人",
        ],
        "statuteAndJudgmentSources": [
            {"type": "statute", "citation": "刑法第319條之3第1項", "verification": "PENDING_HUMAN_REVIEW（全國法規資料庫）"},
            {"type": "statute", "citation": "刑法第319條之2", "verification": "PENDING_HUMAN_REVIEW（全國法規資料庫）"},
            {"type": "statute", "citation": "刑法第305條", "verification": "PENDING_HUMAN_REVIEW（全國法規資料庫）"},
            {"type": "note", "citation": "被害人保護與身分資訊不得揭露之規定（性侵害犯罪防治法／個人資料保護法第6條特種個資；條次與適用範圍待人工核定）",
             "verification": "PENDING_HUMAN_REVIEW"},
        ],
        "humanReviewStatus": PENDING,
        "pseudonymization": {
            "required": True,
            "sensitiveClasses": ["性影像", "就診紀錄（健康／醫療）", "住居與工作地點", "被害人可識別資訊"],
            "handling": "卷證與問句均須去識別化；就診紀錄之附卷範圍與揭露層級待人工核定。",
            "outboundPolicy": "任何敏感資料類別不得隨案件文字出站（沿用 Privacy Gateway 假名化政策）。",
        },
        "coverageLabels": ["假名化敏感場景（特種個資與被害人保護）"],
    },
]

def build_gold_v02(gold_v10, gold_v10_sha):
    carried = json.loads(json.dumps(gold_v10["cases"], ensure_ascii=False))  # 逐欄複製，未修改任一欄位
    carried_digest = sha256_canonical(carried)
    assert sha256_canonical(carried) == sha256_canonical(gold_v10["cases"]), "carried-forward cases must be byte-identical"
    coverage = dict(gold_v10["coverageCheck"])
    coverage["無被害人具名"] = "GC-05"
    coverage["無被害人（純公共法益，無人受損害）"] = "GC-08"
    coverage["跨日期（多時點行為與追訴權時效）"] = "GC-09"
    coverage["假名化敏感場景（特種個資與被害人保護）"] = "GC-10"
    coverage["被害人問句"] = ["GC-01", "GC-03", "GC-06", "GC-07", "GC-09", "GC-10"]
    coverage["證人問句"] = ["GC-02", "GC-03", "GC-04", "GC-05", "GC-06", "GC-08", "GC-09", "GC-10"]
    coverage["涉嫌人問句"] = ["GC-01", "GC-02", "GC-03", "GC-05", "GC-06", "GC-08", "GC-09", "GC-10"]
    coverage["note"] = "GC-04 與 GC-08 明示不得生成被害人問句；GC-05 被害人存在但身分不明，亦無被害人問句（沿用 v1.0）。"
    return {
        "schemaVersion": "0.2",
        "status": "PENDING_HUMAN_REVIEW",
        "documentKind": "DRAFT（送核定草案；核定前 v1.0 仍為生效黃金案例）",
        "humanReviewStatus": "PENDING_HUMAN_REVIEW",
        "notice": "v0.2 草案：v1.0 之 7 案（GC-01～GC-07）逐欄照錄未動（見 carriedForwardDigest），另增 GC-08～GC-10 三案；新增案件之全部法律欄位標 PENDING_HUMAN_REVIEW。Agent 不得自行核定；送核定清單見 APPROVAL_QUEUE_DRAFT_2026-11-11_scoring-v1.1_gold-v0.2.md（AQ-7、AQ-8、AQ-9、AQ-10）。",
        "annotatorNameOrAuditableRole": "Agent (judicial3 票 03 drafter)；核定人：業務所有者（待核定）",
        "annotatedAtUTC": DRAFTED_UTC,
        "baseCaseSet": {
            "file": "GOLD_CASES_v1.0.json",
            "sha256": gold_v10_sha,
            "humanReviewStatus": "APPROVED",
            "carryRule": "已核定案例不得於本草案內修改；任何修正以 errataProposals 提案，經核定後另開版次。",
            "carriedForwardDigest": carried_digest,
            "carriedForwardDigestDefinition": "GC-01～GC-07 七案內容之 canonical JSON（鍵排序、無空白、UTF-8、SHA-256）。",
        },
        "cases": carried + json.loads(json.dumps(NEW_CASES, ensure_ascii=False)),
        "newCases": ["GC-08", "GC-09", "GC-10"],
        "coverageCheck": coverage,
        "legalReviewStatus": "PENDING_HUMAN_REVIEW",
        "pendingLegalFields": [
            "candidateOffenses（GC-08～GC-10）",
            "requiredElements（GC-08～GC-10）",
            "statuteAndJudgmentSources（GC-08～GC-10；全部條次與法定數值待人工核定）",
            "prohibitedAssumptions（GC-08～GC-10）",
            "coverageCheck 之新標籤與角色對應",
        ],
        "errataProposals": [
            {
                "id": "ERR-01",
                "targetCase": "GC-01",
                "field": "statuteAndJudgmentSources[1].citation",
                "current": "洗錢防制法第15條（現行條次待核定）",
                "proposed": "洗錢防制法第19條",
                "basis": "evaluation/legal-sources/manifest.json 之 articles[]：洗錢防制法#15 現行內容為『海關查獲未依前條第一項或第二項規定申報或申報不實之物，應予扣留…』，與洗錢罪無關；洗錢罪規定於第19條，該條之 recordedBecause 亦明載此疑義。",
                "decision": "AQ-8（PENDING_HUMAN_REVIEW；未核定前 v1.0 原檔不動）。",
            }
        ],
        "evaluationPlan": {
            "minRepeatsPerCase": 3,
            "rulesetVersion": "SCORING_LOCK_v1.1（草案建議）",
            "note": "GC-08～GC-10 尚無任何 raw 證據；核定後須以 --repeats 3 新跑建立基線，不得與 v1.0 案例之舊 raw 混算命中率。",
            "rejectionGate": "pipeline/lock-check.mjs；每案 <3 次取樣或子集取樣一律拒收。",
        },
        "approvedAtUTC": None,
        "approvalBasis": None,
    }


# ---------------- main ----------------
def main():
    check_only = "--check" in sys.argv
    v10_sha = sha256_file(os.path.join(ROUND0, "SCORING_LOCK_v1.0.json"))
    gold_v10_path = os.path.join(ROUND0, "GOLD_CASES_v1.0.json")
    gold_v10_sha = sha256_file(gold_v10_path)
    gold_v10 = load("GOLD_CASES_v1.0.json")
    scoring_v10_sha = sha256_file(os.path.join(ROUND0, "SCORING_LOCK_v1.0.json"))
    assert v10_sha == scoring_v10_sha

    v02 = build_gold_v02(gold_v10, gold_v10_sha)
    v02_bytes = (json.dumps(v02, ensure_ascii=False, indent=1) + "\n").encode("utf-8")
    v02_sha = hashlib.sha256(v02_bytes).hexdigest()

    ev = recompute(gold_v10["cases"])
    v11 = build_scoring_lock_v11(ev, v10_sha, gold_v10_sha, v02_sha)
    v11_bytes = (json.dumps(v11, ensure_ascii=False, indent=1) + "\n").encode("utf-8")
    v11_sha = hashlib.sha256(v11_bytes).hexdigest()

    out = {
        "SCORING_LOCK_v1.1.DRAFT.json": v11_bytes,
        "GOLD_CASES_v0.2.DRAFT.json": v02_bytes,
    }
    for name, data in out.items():
        path = os.path.join(ROUND0, name)
        if check_only:
            actual = sha256_file(path) if os.path.exists(path) else None
            print(("MATCH " if actual == hashlib.sha256(data).hexdigest() else "DIFF  ") + name + " " + str(actual))
        else:
            with open(path, "wb") as f:
                f.write(data)
            print("WROTE " + name + " sha256=" + hashlib.sha256(data).hexdigest())

    print("--- previous versions (must be unchanged) ---")
    for name in ("SCORING_LOCK_v1.0.json", "GOLD_CASES_v1.0.json", "GOLD_CASES_v0.1.json", "SCORING_LOCK_v0.1.json"):
        print("  %s %s" % (sha256_file(os.path.join(ROUND0, name)), name))
    print("--- rule comparison (same 21 raw samples, offline) ---")
    print("  v1.0 majority hit: %d/%d ; v1.1 (strict+name) majority hit: %d/%d"
          % (ev["totals"]["majorityHitV10"], ev["totals"]["goldCandidates"],
             ev["totals"]["majorityHitV11"], ev["totals"]["goldCandidates"]))
    return 0


if __name__ == "__main__":
    sys.exit(main())
