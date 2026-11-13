#!/usr/bin/env python3
"""票 06 破獲主線 UI 接線盤點：以 CDP 驅動真實 WebView2 逐步實測。

每一步記錄：入口按鈕是否存在、handler 是否接線（有可觀察效果）、文案是否失配。
輸出 JSON 到 stdout（同目錄 probe-result.json）。
"""
import json
import os
import shutil
import socket
import subprocess
import sys
import tempfile
import time
import urllib.request

import websocket

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
EXE = os.path.join(REPO, "src", "Judicial3.Desktop", "bin", "Debug", "net10.0-windows", "Judicial3.Desktop.exe")

CASE_NAME = "20261111AI破獲主線探針"
SOURCE_TEXT = "探針虛構案情：被害人林○華於 115 年 11 月 3 日在網路購物遭詐騙，匯款新臺幣三萬元至指定帳戶。"
SUSPECT_NAME = "陳○明"
QUESTION_TEXT = "請問你 115 年 11 月 3 日當天的行程與該帳戶的使用情形為何？"
QUESTION_PURPOSE = "查證行程與帳戶使用，不預設犯罪成立"
ANSWER_TEXT = "當天我在上班，帳戶借給朋友使用。"
RENAMED = "1151103林○華涉嫌詐欺案（陳大明）"


def free_port():
    s = socket.socket()
    s.bind(("127.0.0.1", 0))
    port = s.getsockname()[1]
    s.close()
    return port


class Cdp:
    def __init__(self, port):
        self.port = port
        self.ws = None
        self.msg_id = 0

    def attach(self, timeout=90):
        deadline = time.time() + timeout
        last = None
        while time.time() < deadline:
            try:
                with urllib.request.urlopen(f"http://127.0.0.1:{self.port}/json/list", timeout=2) as r:
                    targets = json.loads(r.read().decode("utf-8"))
                page = next((t for t in targets if t.get("type") == "page" and "index.html" in t.get("url", "")), None)
                if page and page.get("webSocketDebuggerUrl"):
                    self.ws = websocket.create_connection(page["webSocketDebuggerUrl"], timeout=30)
                    return
            except Exception as ex:  # noqa: BLE001
                last = ex
            time.sleep(0.3)
        raise RuntimeError(f"CDP attach 逾時：{last}")

    def send(self, method, params=None):
        self.msg_id += 1
        mid = self.msg_id
        self.ws.send(json.dumps({"id": mid, "method": method, "params": params or {}}))
        while True:
            msg = json.loads(self.ws.recv())
            if msg.get("id") == mid:
                if "error" in msg:
                    raise RuntimeError(f"{method} 失敗：{msg['error']}")
                return msg.get("result", {})

    def eval(self, expression, await_promise=True):
        res = self.send("Runtime.evaluate", {
            "expression": expression,
            "awaitPromise": await_promise,
            "returnByValue": True,
        })
        if "exceptionDetails" in res:
            raise RuntimeError(f"JS 例外：{res['exceptionDetails'].get('text')}｜{expression[:120]}")
        return res.get("result", {}).get("value")

    def wait(self, expression, desc, timeout=30):
        deadline = time.time() + timeout
        while time.time() < deadline:
            try:
                if self.eval(expression):
                    return True
            except Exception:  # noqa: BLE001 — DOM 尚未就緒時視為未達成
                pass
            time.sleep(0.25)
        raise TimeoutError(f"等待逾時：{desc}")


JS_HELPERS = r"""
window.__probe = {
  setVal: (sel, v) => { const el = document.querySelector(sel); if (!el) return 'NO_ELEMENT';
    el.value = v; el.dispatchEvent(new Event('input', {bubbles:true})); el.dispatchEvent(new Event('change', {bubbles:true})); return 'OK'; },
  setText: (sel, v) => { const el = document.querySelector(sel); if (!el) return 'NO_ELEMENT';
    el.textContent = v; el.dispatchEvent(new Event('input', {bubbles:true})); return 'OK'; },
  click: (sel) => { const el = document.querySelector(sel); if (!el) return 'NO_ELEMENT'; el.click(); return 'OK'; },
  exists: (sel) => !!document.querySelector(sel),
  text: (sel) => { const el = document.querySelector(sel); return el ? el.textContent : null; },
  toast: () => (document.getElementById('toast-message') || {}).textContent || ''
};
'ready'
"""


def parse_case_id(text):
    if not text:
        return None
    import re
    m = re.search(r"（([0-9a-fA-F-]{36})）", text)
    return m.group(1) if m else None


def main():
    steps = []
    findings = []

    def step(name, entry, handler, verdict, detail):
        steps.append({"step": name, "entry": entry, "handler": handler, "verdict": verdict, "detail": detail})
        print(f"[{verdict}] {name}：{detail}", flush=True)

    # 殺掉殘留實例（單一實例鎖）
    subprocess.run(["taskkill", "/F", "/IM", "Judicial3.Desktop.exe"], capture_output=True)

    data_dir = os.path.join(tempfile.gettempdir(), "j3-probe-" + str(int(time.time())))
    os.makedirs(data_dir, exist_ok=True)
    port = free_port()

    env = dict(os.environ)
    env["JUDICIAL3_DEV_DATA_DIRECTORY"] = data_dir
    env["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] = f"--force-renderer-accessibility --remote-debugging-port={port}"

    proc = subprocess.Popen([EXE], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    cdp = Cdp(port)
    try:
        cdp.attach()
        cdp.wait("document.readyState === 'complete' && !!window.chrome && !!window.chrome.webview && !!document.querySelector('#btn-workspace-create')", "app ready", 90)
        cdp.eval(JS_HELPERS)
        time.sleep(1.0)
        cdp.eval(JS_HELPERS)

        # 1) 建案
        step("1-建案：入口按鈕", "exists('#btn-workspace-create')", "-", "PRESENT",
             str(cdp.eval("__probe.exists('#btn-workspace-create')")))
        cdp.eval("__probe.click('#btn-workspace-create')")
        cdp.wait("!document.getElementById('modal-create-case').hidden", "建立案件彈窗", 20)
        cdp.eval(f"__probe.setVal('#modal-input-case-name', {json.dumps(CASE_NAME)})")
        cdp.eval("__probe.click('#btn-submit-create-case')")
        cdp.wait("!!document.getElementById('case-display-name').textContent.match(/[0-9a-f-]{36}/)", "案件開啟", 40)
        case_id = parse_case_id(cdp.eval("__probe.text('#case-display-name')"))
        step("1-建案：handler 接線", "#btn-submit-create-case → case.create", "case.create", "WIRED",
             f"caseId={case_id}；標題={cdp.eval('__probe.text(\"#case-display-name\")')}")

        # 2) 追加來源
        cdp.eval("document.querySelector('[data-tab=\"case-data\"]').click()")
        cdp.wait("!document.getElementById('tab-panel-case-data').hidden", "案件資料頁籤", 15)
        cdp.eval(f"__probe.setVal('#source-text', {json.dumps(SOURCE_TEXT)})")
        cdp.eval("__probe.click('#btn-append-source')")
        cdp.wait("document.getElementById('sources-list').textContent.includes('探針虛構案情')", "來源顯示", 30)
        step("2-來源：入口按鈕", "exists('#btn-append-source')", "#btn-append-source → source.append", "WIRED",
             "來源已顯示於 #sources-list")

        # 3) 新增涉嫌人
        cdp.eval("document.querySelector('[data-tab=\"interview\"]').click()")
        cdp.wait("!document.getElementById('tab-panel-interview').hidden", "詢問頁籤", 15)
        role_opts = cdp.eval("[...document.querySelectorAll('#participant-role-select option')].map(o=>o.value)")
        cdp.eval("__probe.setVal('#participant-role-select', 'Suspect')")
        cdp.eval(f"__probe.setVal('#participant-name-input', {json.dumps(SUSPECT_NAME)})")
        cdp.eval("__probe.click('#btn-add-participant')")
        cdp.wait(f"document.getElementById('participant-list').textContent.includes({json.dumps(SUSPECT_NAME)})", "涉嫌人顯示", 30)
        part_list = cdp.eval("__probe.text('#participant-list')")
        step("3-新增涉嫌人：入口/按鈕", "exists('#participant-role-select') value=Suspect；exists('#btn-add-participant')",
             "#btn-add-participant → participant.add", "WIRED", f"角色選項={role_opts}；清單={part_list}")
        if "Suspect" not in (role_opts or []):
            findings.append("涉嫌人角色選項缺失")

        # 4) 涉嫌人問句：qa-target-select 是否含涉嫌人
        target_opts = cdp.eval("[...document.querySelectorAll('#qa-target-select option')].map(o=>({v:o.value,t:o.textContent}))")
        susp_opt = next((o for o in (target_opts or []) if SUSPECT_NAME in o["t"]), None)
        if susp_opt:
            cdp.eval(f"__probe.setVal('#qa-target-select', {json.dumps(susp_opt['v'])})")
        cdp.eval(f"__probe.setVal('#qa-text-input', {json.dumps(QUESTION_TEXT)})")
        cdp.eval(f"__probe.setVal('#qa-purpose-input', {json.dumps(QUESTION_PURPOSE)})")
        cdp.eval("__probe.click('#btn-add-question')")
        cdp.wait("document.getElementById('qa-container').textContent.includes('行程與該帳戶')", "問句顯示", 30)
        qa_text = cdp.eval("__probe.text('#qa-container')")
        step("4-涉嫌人問句：入口/按鈕", "exists('#qa-target-select') 含涉嫌人；exists('#btn-add-question')",
             "#btn-add-question → question.add", "WIRED" if susp_opt else "BROKEN",
             f"target選項={target_opts}；問答清單片段={qa_text[:160]}")

        # 5) 確認問句 + 記錄回答
        has_confirm = cdp.eval("__probe.exists('.btn-qa-confirm')")
        cdp.eval("__probe.click('.btn-qa-confirm')")
        cdp.wait("document.querySelector('#qa-container .badge').textContent.includes('已確認')", "問句已確認", 30)
        has_answer_btn = cdp.eval("__probe.exists('.btn-qa-answer')")
        cdp.eval(f"__probe.setVal('.qa-answer-input', {json.dumps(ANSWER_TEXT)})")
        cdp.eval("__probe.click('.btn-qa-answer')")
        cdp.wait("document.getElementById('qa-container').textContent.includes('借給朋友使用')", "回答顯示", 30)
        step("5-回答：入口/按鈕", f".btn-qa-confirm={has_confirm}；.btn-qa-answer={has_answer_btn}",
             "question.review / answer.add", "WIRED", f"回答已顯示={ANSWER_TEXT}")

        # 6) 破獲條陳（Solved 槽位）
        cdp.eval("document.querySelector('[data-tab=\"case-data\"]').click()")
        cdp.wait("!document.getElementById('tab-panel-case-data').hidden", "案件資料頁籤", 15)
        slot_opts = cdp.eval("[...document.querySelectorAll('#brief-slot-select option')].map(o=>({v:o.value,t:o.textContent}))")
        cdp.eval("__probe.setVal('#brief-slot-select', 'Solved')")
        cdp.wait("document.querySelector('#tab-panel-case-data h3.card-title').textContent.includes('破獲')", "破獲預覽標題", 20)
        preview = cdp.eval("__probe.text('#brief-preview')")
        title = cdp.eval("__probe.text('#tab-panel-case-data h3.card-title')")
        step("6-破獲條陳：入口/按鈕", "exists('#brief-slot-select') 含 Solved",
             "#brief-slot-select change → renderBriefPreview(Solved)", "WIRED",
             f"槽位選項={slot_opts}；標題={title}；預覽前60字={ (preview or '')[:60]}")
        if "破獲" not in (preview or "") and "查獲" not in (preview or ""):
            findings.append("破獲條陳預覽未使用破獲模板")

        # 6b) 保存破獲條陳
        cdp.eval(f"__probe.setText('#brief-preview', {(preview or '').strip()!r} + '\\n（探針破獲編輯標記）')")
        cdp.wait("!document.getElementById('btn-save-brief').hidden", "保存條陳按鈕出現", 20)
        toast_before = cdp.eval("__probe.toast()")
        cdp.eval("__probe.click('#btn-save-brief')")
        cdp.wait(f"__probe.toast() !== {json.dumps(toast_before)}", "保存條陳 toast", 40)
        toast = cdp.eval("__probe.toast()")
        step("6b-保存破獲條陳", "#btn-save-brief", "brief.add + brief.review", "WIRED" if "已建立新版本" in (toast or "") else "MISMATCH", f"toast={toast}")

        # 7) 更名
        cdp.eval("__probe.click('#btn-edit-basic-info')")
        cdp.wait("!document.getElementById('modal-edit-case').hidden", "編輯彈窗", 20)
        name_before = cdp.eval("document.getElementById('edit-input-name').value")
        cdp.eval(f"__probe.setVal('#edit-input-name', {json.dumps(RENAMED)})")
        # 涉嫌人姓名留原值避免重複新增
        cdp.eval(f"__probe.setVal('#edit-input-suspect', {json.dumps(SUSPECT_NAME)})")
        toast_before = cdp.eval("__probe.toast()")
        cdp.eval("__probe.click('#btn-save-edit-case')")
        cdp.wait(f"__probe.toast() !== {json.dumps(toast_before)}", "更名 toast", 40)
        toast = cdp.eval("__probe.toast()")
        title_after = cdp.eval("__probe.text('#case-display-name')")
        step("7-更名：入口/按鈕", "exists('#btn-edit-basic-info')；exists('#btn-save-edit-case')",
             "#btn-save-edit-case → case.rename", "WIRED" if "案件名稱" in (toast or "") else "MISMATCH", f"toast={toast}")
        if RENAMED not in (title_after or ""):
            findings.append(f"更名後標題未更新（#case-display-name='{title_after}'）——DB 已改名但 UI 標題列顯示舊名。")
            step("7-更名：標題刷新", "#case-display-name", "（無 handler）", "MISSING(MISMATCH)", f"預期含 {RENAMED}，實際={title_after}")
        else:
            step("7-更名：標題刷新", "#case-display-name", "（無 handler）", "WIRED", f"標題={title_after}")

        # 8) 匯出 Word
        cdp.eval("__probe.click('#btn-export-brief-docx')")
        time.sleep(0.5)
        toast_before = cdp.eval("__probe.toast()")
        cdp.wait("__probe.toast().includes('已匯出 Word') || __probe.toast().includes('沒有已人工確認')", "匯出結果", 90)
        toast = cdp.eval("__probe.toast()")
        step("8-匯出：入口/按鈕", "exists('#btn-export-brief-docx')", "#btn-export-brief-docx → document.export",
             "WIRED" if "已匯出 Word" in (toast or "") else "MISMATCH", f"toast={toast}")

        # 9) 重開後讀回
        console = cdp.eval("document.title")
        result = {
            "caseId": case_id,
            "dataDirectory": data_dir,
            "steps": steps,
            "findings": findings,
            "title": console,
        }
    finally:
        try:
            if cdp.ws:
                cdp.ws.close()
        except Exception:  # noqa: BLE001
            pass
        proc.terminate()
        try:
            proc.wait(timeout=10)
        except Exception:  # noqa: BLE001
            proc.kill()

    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "probe-result.json")
    with open(out, "w", encoding="utf-8") as f:
        json.dump(result, f, ensure_ascii=False, indent=2)
    print("\n=== FINDINGS ===")
    for x in findings:
        print(" -", x)
    print(f"\nDB: {os.path.join(data_dir, 'development.sqlite3')}")


if __name__ == "__main__":
    main()
