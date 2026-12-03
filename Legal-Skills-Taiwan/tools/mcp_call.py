#!/usr/bin/env python3
"""mcp-taiwan-legal-db 呼叫 helper：透過 stdio 與本地 MCP 伺服器通訊。"""
from __future__ import annotations

import json
import subprocess
import sys
from pathlib import Path

MCP_PY = r"D:\twse\.mcp\mcp-taiwan-legal-db\.venv\Scripts\python.exe"
MCP_DIR = r"D:\twse\.mcp\mcp-taiwan-legal-db"


def mcp_call(method: str, params: dict | None = None) -> dict:
    """呼叫 mcp-taiwan-legal-db 的某個工具，回傳解析後的 JSON。"""
    proc = subprocess.Popen(
        [MCP_PY, "-m", "mcp_server.server"],
        stdin=subprocess.PIPE,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        cwd=MCP_DIR,
        text=True,
        bufsize=1,
    )

    init_req = {
        "jsonrpc": "2.0",
        "id": 1,
        "method": "initialize",
        "params": {
            "protocolVersion": "2024-11-05",
            "capabilities": {},
            "clientInfo": {"name": "criminal-element-skill", "version": "1.0"},
        },
    }
    proc.stdin.write(json.dumps(init_req) + "\n")
    proc.stdin.flush()
    proc.stdout.readline()  # initialize response

    notif = {"jsonrpc": "2.0", "method": "notifications/initialized"}
    proc.stdin.write(json.dumps(notif) + "\n")
    proc.stdin.flush()

    call_req = {
        "jsonrpc": "2.0",
        "id": 2,
        "method": "tools/call",
        "params": {"name": method, "arguments": params or {}},
    }
    proc.stdin.write(json.dumps(call_req) + "\n")
    proc.stdin.flush()
    resp = proc.stdout.readline()
    proc.terminate()
    proc.wait()

    data = json.loads(resp)
    if "error" in data:
        raise RuntimeError(f"MCP error: {data['error']}")
    content = data["result"]["content"]
    # content 是 list of {type, text}
    texts = [c["text"] for c in content if c.get("type") == "text"]
    return json.loads(texts[0]) if texts else {}


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print("用法：python tools/mcp_call.py <method> [json_params]")
        sys.exit(1)
    method = sys.argv[1]
    params = json.loads(sys.argv[2]) if len(sys.argv) > 2 else {}
    result = mcp_call(method, params)
    print(json.dumps(result, ensure_ascii=False, indent=2))
