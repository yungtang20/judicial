#!/usr/bin/env python3
"""條號未改動稽核：偵測沿襲自大陸版的條號。

方法（已驗證有效）：
1. 上游為簡體，先以 zhconv 轉繁（「条」→「條」）；
2. 上游條號常為中文數字（第五百八十五條），轉為阿拉伯數字；
3. 以「技能 × 條號數字」比對：臺灣版具名引用（《法規》第N條 或 法規名第N條）
   若與**同一技能上游檔**出現過的條號相同，即列為疑似沿襲（兩岸條號體系不同，
   正確轉換通常會改變條號）。

輸出：docs/CITATION-AUDIT.md（--report）。

用法：
    python tools/tw_audit_unchanged.py [--report]
"""

from __future__ import annotations

import collections
import glob
import re
import sys
from pathlib import Path

import zhconv

ROOT = Path(__file__).resolve().parents[1]
UPSTREAM = ROOT.parent / "Legal-Skills-Chinese-main" / "skills"
DIG = {"〇": 0, "零": 0, "一": 1, "二": 2, "兩": 2, "三": 3, "四": 4, "五": 5,
       "六": 6, "七": 7, "八": 8, "九": 9}
UNITS = {"十": 10, "百": 100, "千": 1000}
ANY = re.compile(r"第\s*([0-9〇零一二三四五六七八九十百千萬]{1,12})\s*條")
CITE = re.compile(r"(《([^》]{2,20})》|([\u4e00-\u9fff]{2,12}(?:法|條例|規則)))\s*第\s*(\d+(?:-\d+)?)\s*條")


def cn2int(s: str) -> int | None:
    total = section = num = 0
    for ch in s:
        if ch in DIG:
            num = DIG[ch]
        elif ch in UNITS:
            section += (num or 1) * UNITS[ch]
            num = 0
        elif ch == "萬":
            total = (total + section + num) * 10000
            section = num = 0
        else:
            return None
    return total + section + num


def numbers(text: str) -> set[str]:
    out: set[str] = set()
    for m in ANY.finditer(text):
        s = m.group(1)
        v = int(s) if s.isdigit() else cn2int(s)
        if v:
            out.add(str(v))
    return out


def main(argv: list[str]) -> int:
    tot = hit_total = 0
    rows = []
    for p in sorted(Path(x) for x in glob.glob(str(ROOT / "skills" / "*" / "SKILL.md"))):
        up = UPSTREAM / p.parent.name / "SKILL.md"
        if not up.exists():
            continue
        cites = [(m.group(2) or m.group(3), m.group(4)) for m in CITE.finditer(p.read_text(encoding="utf-8"))]
        upn = numbers(zhconv.convert(up.read_text(encoding="utf-8"), "zh-hant"))
        hits = [c for c in cites if c[1] in upn]
        tot += len(cites)
        hit_total += len(hits)
        if hits:
            rows.append((p.parent.name, len(cites), len(hits), collections.Counter(hits).most_common(8)))
    share = f"{100 * hit_total / max(1, tot):.0f}%"
    print(f"具名引用 {tot} 處；疑似沿襲上游條號 {hit_total} 處（{share}）／{len(rows)} 技能")
    for slug, a, b, ex in sorted(rows, key=lambda r: -r[2])[:12]:
        print(f"  {slug}: {b}/{a} → " + ", ".join(f"《{l}》第{n}條×{c}" for (l, n), c in ex[:5]))
    if "--report" in argv:
        out = ROOT / "docs" / "CITATION-AUDIT.md"
        out.write_text(
            "# 條號未改動稽核（疑似沿襲大陸版條號）\n\n"
            "由 `tools/tw_audit_unchanged.py --report` 產生。\n\n"
            "判準：臺灣版某技能中「《法規》第N條」的條號，若在**同一技能的上游大陸版**中出現過（上游經簡→繁與中文數字轉換後比對），即列為疑似沿襲。\n"
            "理由：兩岸條號體系不同，正確轉換時條號通常會變動；條號完全相同者須逐條複核其內容是否對應。\n\n"
            f"合計：具名引用 {tot} 處，疑似沿襲 {hit_total} 處（{share}）。\n\n"
            "| skill | 具名引用 | 疑似沿襲 | 條號 |\n|:--|--:|--:|:--|\n"
            + "\n".join(
                f"| {s} | {a} | {b} | {'；'.join(f'《{l}》第{n}條×{c}' for (l, n), c in ex)} |"
                for s, a, b, ex in sorted(rows, key=lambda r: -r[2])
            )
            + "\n",
            encoding="utf-8",
        )
        print(f"written {out.relative_to(ROOT)}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
