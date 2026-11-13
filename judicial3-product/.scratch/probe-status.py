import json, time, websocket
TGT = "C434A764DD1CA265398963AE719205E3"
ws = websocket.create_connection(f"ws://127.0.0.1:9333/devtools/page/{TGT}", timeout=60)
def js(expr):
    ws.send(json.dumps({"id": 1, "method": "Runtime.evaluate", "params": {"expression": expr, "returnByValue": True}}))
    while True:
        m = json.loads(ws.recv())
        if m.get("id") == 1:
            return m.get("result", {}).get("result", {}).get("value")
print("status:", js("document.getElementById('ai-settings-status').textContent"))
print("toast:", js("document.getElementById('toast-message') ? document.getElementById('toast-message').textContent : (document.getElementById('toast-status')||{}).textContent"))
