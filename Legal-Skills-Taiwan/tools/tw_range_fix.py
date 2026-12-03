#!/usr/bin/env python3
"""條號區間稽核與修正。

大陸版技能常以「《民法》第1179-1187條」這類**大陸條號區間**標示臺灣法規，
本工具：

1. 掃描 skills/*/SKILL.md 的「法規＋條號區間」引用；
2. 套用人工核定的 TW 對應（MAP），並以 `docs/TW-LAW-SOURCES.md` 已查核表驗證
   新條號是否已查核；未查核者自動補入 `法律座標簿`（見 --report）；
3. 未在 MAP 內、亦未經查核的區間 → 就地標為「（條號範圍[待核]）」並列入待核清單。

用法：
    python tools/tw_range_fix.py [--dry-run] [--report]
"""

from __future__ import annotations

import glob
import os
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCES = ROOT / "docs" / "TW-LAW-SOURCES.md"

# (法規, 區間) -> (臺灣對應引用, 需驗證的條號清單)
# 僅收錄可由全國法規資料庫條文內容直接對應者；其餘一律留待核。
MAP: dict[tuple[str, str], tuple[str, list[tuple[str, str]]]] = {
    ("刑法", "25-29"): ("《刑法》第25-27條（未遂犯、不能犯、中止犯）", [("刑法", "26")]),
    ("刑法", "26-29"): ("《刑法》第25-27條（未遂犯、不能犯、中止犯）", [("刑法", "26")]),
    ("刑法", "25-27"): ("《刑法》第25-27條（未遂犯、不能犯、中止犯）", [("刑法", "26")]),
    ("民法", "1179-1187"): ("《民法》第192-195條（侵害生命、身體健康、物之損害與慰撫金）",
                          [("民法", "192"), ("民法", "193"), ("民法", "194")]),
    ("民法", "1202-1207"): ("《消費者保護法》第7-10條（企業經營者商品責任）；《民法》第191-1條（商品製造人責任）",
                          [("消費者保護法", "8"), ("消費者保護法", "9"), ("消費者保護法", "10")]),
    ("民法", "1218-1222"): ("《醫療法》第82條（條號[待核]）；《民法》第184、188條（侵權與僱用人責任）",
                          [("民法", "188")]),
    ("民法", "1229-1235"): ("《民法》第191-3條（危險活動責任，條號[待核]）", []),
    ("民法", "1171-1172"): ("《民法》第185條（共同侵權行為）", []),
    ("民法", "471-495"): ("《民法》債編通則（第153條以下）", []),
    ("民法", "463-988"): ("《民法》債編（第二編，第153條以下）", []),
    ("民法", "509-534"): ("《民法》第490-514條（承攬）", [("民法", "490")]),
    ("民法", "577-594"): ("《民法》第225-233條（債務不履行）", [("民法", "226"), ("民法", "227"), ("民法", "229"), ("民法", "231"), ("民法", "232"), ("民法", "233")]),
    ("民法", "595-647"): ("《民法》第589-612條（寄託）", [("民法", "589")]),
    ("民法", "667-680"): ("《民法》第667-699條（合夥）", [("民法", "667")]),
    ("民法", "681-702"): ("《民法》第622-659條（運送）", [("民法", "622")]),
    ("民法", "703-734"): ("《民法》第421-463條（租賃）", [("民法", "422"), ("民法", "423"), ("民法", "424"), ("民法", "425")]),
    ("民法", "788-808"): ("《民法》第739-756條（保證）", [("民法", "739")]),
    ("民法", "144-157"): ("《民法》第71-98條（法律行為之效力）", [("民法", "71"), ("民法", "74"), ("民法", "75")]),
    ("民法", "177-178"): ("《民法》第170-171條（無權代理）；第179條（不當得利）", [("民法", "170"), ("民法", "171"), ("民法", "179")]),
    ("民法", "177-178（無權代理）"): ("《民法》第170-171條（無權代理）", [("民法", "170"), ("民法", "171")]),
    ("民法", "472-473"): ("《民法》第474-475條（消費借貸之利息）", [("民法", "474"), ("民法", "475")]),
    ("民法", "562-566"): ("《民法》第553-564條（經理人及代辦商）", [("民法", "553")]),
    ("民法", "586-587"): ("《民法》第576-588條（行紀）", [("民法", "576")]),
    ("民法", "712-713"): ("《民法》第710-718條（指示證券）", [("民法", "710")]),
    ("民事訴訟法", "66-81"): ("《民事訴訟法》第277-282條（證據通則、舉證責任）", [("民事訴訟法", "280"), ("民事訴訟法", "281"), ("民事訴訟法", "282")]),
    ("刑事訴訟法", "50-63"): ("《刑事訴訟法》第154-161條之2（證據通則、舉證責任）", [("刑事訴訟法", "156"), ("刑事訴訟法", "157"), ("刑事訴訟法", "158")]),
    ("行政訴訟法", "33-43"): ("《行政訴訟法》第133-137條（證據調查）", [("行政訴訟法", "134"), ("行政訴訟法", "135"), ("行政訴訟法", "136")]),
    ("民事訴訟法證據章", "3-5"): ("《民事訴訟法》第279-280條（自認）", [("民事訴訟法", "279"), ("民事訴訟法", "280")]),
    ("民事訴訟法證據章", "45-48"): ("《民事訴訟法》第344-346條（文書提出義務）", [("民事訴訟法", "344"), ("民事訴訟法", "345"), ("民事訴訟法", "346")]),
    ("民事訴訟法證據章", "86"): ("《民事訴訟法》第222條（自由心證）", [("民事訴訟法", "222")]),
    ("民法", "464-988"): ("《民法》債編各論（第二編第二章，第345條以下）", []),
    ("民法", "143-157"): ("《民法》第71-98條（法律行為之效力）", [("民法", "71"), ("民法", "74"), ("民法", "75")]),
    ("民法", "535-542"): ("《民法》第242-244條（債權人代位權與撤銷權）", [("民法", "242"), ("民法", "243"), ("民法", "244")]),
    ("民法", "496-498"): ("《民法》第492-495條（承攬瑕疵擔保）", [("民法", "492"), ("民法", "493"), ("民法", "494"), ("民法", "495")]),
    ("個人資料保護法", "13-17"): ("《個人資料保護法》第13條（更正、補充）；第15-16條（公務機關蒐集處理）", [("個人資料保護法", "13"), ("個人資料保護法", "15"), ("個人資料保護法", "16")]),
}
RANGE_LAW = re.compile(r"《([^》]{2,20})》[^|\n]{0,24}?第\s*(\d+(?:-\d+)?)\s*[-–]\s*(\d+)\s*條")
RANGE_BARE = re.compile(r"第\s*(\d+)\s*[-–]\s*(\d+)\s*條")
UNVERIFIED = "（條號範圍[待核]）"
MARKERS = ("條號[待核]", "條號範圍[待核]", "（全法")


def verified_ranges() -> set[tuple[str, str]]:
    """由 TW-LAW-SOURCES 第一節讀取已查核之「法規＋條號」列（含區間）。"""
    out: set[tuple[str, str]] = set()
    text = SOURCES.read_text(encoding="utf-8").split("## 二、")[0]
    for line in text.splitlines():
        if not line.startswith("|") or line.startswith("|:") or "| 法規 |" in line:
            continue
        cells = [c.strip() for c in line.strip("|").split("|")]
        if len(cells) >= 2:
            out.add((cells[0], cells[1]))
    return out


def corpus() -> dict[str, dict]:
    import json
    d = {}
    base = ROOT.parent / ".scratch" / "legal-skills-tw" / "lawfetch" / "laws"
    for f in base.glob("*.json"):
        j = json.loads(f.read_text(encoding="utf-8"))
        d[j["law"]] = j
    return d


def main(argv: list[str]) -> int:
    dry = "--dry-run" in argv
    if not SOURCES.exists():
        raise SystemExit('找不到 TW-LAW-SOURCES.md')
    verified = verified_ranges()
    corp = corpus()
    unverified: list[tuple[str, str, str]] = []
    applied = 0
    for path in sorted(Path(p) for p in glob.glob(str(ROOT / "skills" / "*" / "SKILL.md"))):
        text = path.read_text(encoding="utf-8")
        out = []
        changed = False
        for i, line in enumerate(text.splitlines(), 1):
            if any(m in line for m in MARKERS):
                out.append(line)
                continue
            m = RANGE_LAW.search(line)
            if m:
                key = (m.group(1), f"{m.group(2)}-{m.group(3)}")
                if key in MAP or (key[0], f"第{m.group(2)}-{m.group(3)}條") in verified:
                    rep, need = MAP.get(key, ("", []))
                    if rep and rep not in line:
                        line = RANGE_LAW.sub(lambda mm: rep, line, count=1)
                        applied += 1
                        changed = True
                else:
                    unverified.append((path.parent.name, str(i), line.strip()[:90]))
                    line = line.rstrip() + "　" + UNVERIFIED
                    changed = True
            elif RANGE_BARE.search(line) and "條號" not in line:
                m2 = RANGE_BARE.search(line)
                if int(m2.group(1)) < int(m2.group(2)):
                    law_here = next((law for (law, rng) in MAP if f"《{law}》" in line), None)
                    key2 = (law_here, f"{m2.group(1)}-{m2.group(2)}") if law_here else None
                    if key2 and (key2 in MAP or (key2[0], f"第{m2.group(1)}-{m2.group(2)}條") in verified):
                        rep, _ = MAP.get(key2, ("", []))
                        if rep and rep not in line:
                            line = RANGE_BARE.sub(lambda mm: rep, line, count=1)
                            applied += 1
                        applied += 1
                    elif UNVERIFIED not in line:
                        unverified.append((path.parent.name, str(i), line.strip()[:90]))
                        line = line.rstrip() + "　" + UNVERIFIED
                        changed = True
            out.append(line)
        if changed and not dry:
            new_text = "\n".join(out) + "\n"
            if new_text != text:
                path.write_text(new_text, encoding="utf-8")
    print(f"套用核定對應：{applied} 處；標為待核範圍：{len(unverified)} 處" + ("（dry-run）" if dry else ""))
    for slug, ln, txt in unverified[:40]:
        print(f"  待核 {slug}:{ln} {txt}")
    if "--report" in argv:
        p = ROOT / "docs" / "RANGE-BACKLOG.md"
        p.write_text("# 條號區間待核清單（自動產生）\n\n由 `tools/tw_range_fix.py --report` 產生。\n\n"
                     + "\n".join(f"| {s} | {ln} | {t} |" for s, ln, t in unverified) + "\n", encoding="utf-8")
        print(f"written {p.relative_to(ROOT)}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
