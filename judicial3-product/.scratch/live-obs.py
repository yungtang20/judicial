import json, time, websocket
TGT = "9EF957B8739A78C4E1C056E23F6EB3B2"
ws = websocket.create_connection(f"ws://127.0.0.1:9333/devtools/page/{TGT}", timeout=300)
_id = [0]
def cmd(method, params=None):
    _id[0] += 1
    ws.send(json.dumps({"id": _id[0], "method": method, "params": params or {}}))
    while True:
        m = json.loads(ws.recv())
        if m.get("id") == _id[0]: return m

def js(expr):
    r = cmd("Runtime.evaluate", {"expression": expr, "returnByValue": True, "awaitPromise": True})
    return r.get("result", {}).get("result", {}).get("value")

# provider/model/key from env defaults: read current settings panel
# Click system-settings tab, fill key, save, then test; watch status every 5s
print("tab click:", js("document.querySelector('[data-tab=\\\"system-settings\\\"]').click(); 'ok'"))
time.sleep(0.5)
print("provider:", js("var s=document.getElementById('ai-provider-select'); s.value='NVIDIA'; s.dispatchEvent(new Event('change')); s.value"))
print("model set:", js("var m=document.getElementById('ai-model-input'); m.value='deepseek-ai/deepseek-v4.1-flash'; m.dispatchEvent(new Event('input')); m.value"))
print("key set:", js("var k=document.getElementById('ai-key-input'); k.value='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'; k.dispatchEvent(new Event('input')); 'set'"))
print("clear:", js("document.getElementById('btn-ai-clear-key').click(); 'clicked'"))
time.sleep(1)
print("key set2:", js("var k=document.getElementById('ai-key-input'); k.value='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'; k.dispatchEvent(new Event('input')); 'set'"))
print("save:", js("document.getElementById('btn-ai-save').click(); 'clicked'"))
for i in range(8):
    time.sleep(2)
    st = js("document.getElementById('ai-settings-status').textContent")
    print(f"t={2*i}s save-status: {st}")
    if st and ('已儲存' in st or '失敗' in st): break
print("test click:", js("document.getElementById('btn-ai-test').click(); 'clicked'"))
t0 = time.time()
last = None
for i in range(90):
    time.sleep(5)
    st = js("document.getElementById('ai-settings-status').textContent")
    if st != last:
        print(f"t={time.time()-t0:.0f}s status: {st}")
        last = st
    if st and ('連線成功' in st or '連線失敗' in st):
        print(f"t={time.time()-t0:.0f}s FINAL: {st}")
        break
