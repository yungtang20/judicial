#!/usr/bin/env python3
"""移除已查核條號的「條號[待核]」標記。

僅在該行**所有**可辨識的法規＋條號引用（含區間）都已在 `docs/TW-LAW-SOURCES.md`
第一節「已查核」表中時，才移除標記；`裁判字號[待檢索]` 等標記不動。

用法：
    python tools/tw_strip_pending.py [--dry-run]
"""

from __future__ import annotations

import glob
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCES = ROOT / "docs" / "TW-LAW-SOURCES.md"
CITE = re.compile(r"《([^》]{2,20})》[^。\n]{0,20}?第\s*(\d+(?:-\d+)?)(?:\s*[-–]\s*(\d+))?\s*條")
MARK = re.compile(r"[　 ]?[（(]?條號\[待核\][）)]?")


def verified() -> set[tuple[str, str]]:
    text = SOURCES.read_text(encoding="utf-8").split("## 二、")[0]
    out = set()
    for line in text.splitlines():
        if not line.startswith("|") or line.startswith("|:") or "| 法規 |" in line:
            continue
        c = [x.strip() for x in line.strip("|").split("|")]
        if len(c) >= 2:
            out.add((c[0], c[1]))
    return out


def main(argv: list[str]) -> int:
    dry = "--dry-run" in argv
    ok = verified()
    files = 0
    removed = 0
    for p in sorted(Path(x) for x in glob.glob(str(ROOT / "skills" / "*" / "SKILL.md"))):
        text = p.read_text(encoding="utf-8")
        out = []
        changed = False
        for line in text.splitlines():
            if "條號[待核]" in line:
                cites = CITE.findall(line)
                all_ok = len(cites) == 1 and line.count("第") <= 2 and all(
                    (law, f"第{a}條") in ok or (b and (law, f"第{a}-{b}條") in ok) for law, a, b in cites
                )
                if all_ok:
                    new = MARK.sub("", line)
                    if new != line:
                        removed += new.count("") and (line.count("條號[待核]") - new.count("條號[待核]"))
                        line = new
                        changed = True
            out.append(line)
        if changed and not dry:
            p.write_text("\n".join(out) + "\n", encoding="utf-8")
        if changed:
            files += 1
    print(f"移除標記：{removed} 處／{files} 檔" + ("（dry-run）" if dry else ""))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
