import json, websocket, sys
TGT = sys.argv[1]
ws = websocket.create_connection(f"ws://127.0.0.1:9333/devtools/page/{TGT}", timeout=60)
def js(expr):
    ws.send(json.dumps({"id": 1, "method": "Runtime.evaluate", "params": {"expression": expr, "returnByValue": True, "awaitPromise": True}}))
    while True:
        m = json.loads(ws.recv())
        if m.get("id") == 1: return m
print("tab:", js("document.querySelector('[data-tab=\\\"system-settings\\\"]').click(); 'ok'")['result']['result']['value'])
r = js("loadBriefTemplateEditors().then(()=>'done').catch(e=>'ERR: '+e.message+' @ '+(e.stack||'').slice(0,300))")
res = r.get('result',{}).get('result',{})
print("result:", res.get('value') or json.dumps(r.get('result',{}).get('exceptionDetails',{}))[:400])
