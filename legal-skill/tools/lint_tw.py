#!/usr/bin/env python3
"""臺灣法域技能 lint。

用法：
    python tools/lint_tw.py                     # 檢查 skills/ 下所有 SKILL.md
    python tools/lint_tw.py skills/foo/SKILL.md # 檢查指定檔
    python tools/lint_tw.py --json              # 機器可讀輸出

規則碼：
    FM-001  frontmatter 缺必要鍵
    FM-002  jurisdiction 不是 TW
    ZH-001  簡體字殘留
    JUR-001 命中 TERM-MAP 禁用詞
    JUR-002 大陸法規名／司法解釋殘留
    CIT-001 未查核條號未標「條號[待核]」
    CIT-002 未經查核之條號區間未標「條號範圍[待核]」
    DOC-001 缺臺灣版免責語句
    DOC-002 缺法域基線指標（JURISDICTION.md）

零違規 → 結束碼 0；有任何違規 → 1。
"""

from __future__ import annotations

import glob
import json
import os
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TERM_MAP = ROOT / "docs" / "TERM-MAP.md"
SOURCES = ROOT / "docs" / "TW-LAW-SOURCES.md"

REQUIRED_FM = ["name", "description", "jurisdiction", "law_baseline", "sources"]
DISCLAIMER_RE = re.compile(r"不構成法律意見")
DRAFT_RE = re.compile(r"草稿")
BASELINE_POINTER = "JURISDICTION.md"
ALLOW_MARKER = "<!-- tw-allow -->"
ARTICLE_RE = re.compile(
    r"第\s*(?:\d+|[〇一二三四五六七八九十百千]+)\s*條"
    r"(?:\s*之\s*(?:\d+|[〇一二三四五六七八九十]+))?"
)
UNVERIFIED_MARK = "條號[待核]"
RANGE_MARK = "條號範圍[待核]"
RANGE_RE = re.compile(r"第\s*(\d+)\s*[-–]\s*(\d+)\s*條")
# zhconv 對這些字在簡繁之間是語境相依（如「體系」不應轉為「體係」），不視為簡體殘留
SIMPLIFIED_IGNORE = {"雇", "准", "系", "着", "么", "台", "里", "占", "斗", "汇", "划", "郁", "舍", "游", "咸", "秘", "注", "布", "制", "干", "群", "厘", "泄"}


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8")


def load_blacklist() -> list[re.Pattern[str]]:
    text = read(TERM_MAP)
    m = re.search(r"```tw-lint-blacklist\n(.*?)```", text, re.S)
    if not m:
        raise SystemExit("TERM-MAP.md 找不到 tw-lint-blacklist 區塊")
    pats = []
    for line in m.group(1).splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        if line.startswith("re:"):
            pats.append(re.compile(line[3:]))
        else:
            pats.append(re.compile(re.escape(line)))
    return pats


def load_allowlist() -> dict[str, set[str]]:
    """回傳 {法規名: {第197條, ...}}，來源為 TW-LAW-SOURCES 已查核表（含第二節條號區間展開）。"""
    text = read(SOURCES)
    allow: dict[str, set[str]] = {}

    def add_articles(statute: str, article_cell: str) -> None:
        if not statute or not article_cell:
            return
        cleaned = article_cell.replace(" ", "")
        m = RANGE_RE.search(cleaned)
        if m:
            a, b = int(m.group(1)), int(m.group(2))
            if a <= b:
                allow.setdefault(statute, set()).update(f"第{n}條" for n in range(a, b + 1))
                allow[statute].add(f"第{a}-{b}條")
            return
        arts = ARTICLE_RE.findall(cleaned)
        if arts:
            allow.setdefault(statute, set()).update(a.replace(" ", "") for a in arts)

    section1 = text.split("## 二、")[0]
    for line in section1.splitlines():
        if not line.startswith("|") or line.startswith("|:"):
            continue
        cells = [c.strip() for c in line.strip("|").split("|")]
        if len(cells) < 2:
            continue
        if cells[1] == "條號" or cells[1].startswith("條號（"):  # 表頭
            continue
        add_articles(cells[0], cells[1])

    rest = text.split("## 二、", 1)[1] if "## 二、" in text else ""
    section2 = rest.split("\n## ", 1)[0]
    for line in section2.splitlines():
        if not line.startswith("|") or line.startswith("|:") or "條號" in line:
            continue
        cells = [c.strip() for c in line.strip("|").split("|")]
        if len(cells) < 2:
            continue
        add_articles(cells[0], cells[1])
    return allow


def simplified_chars(text: str) -> list[str]:
    try:
        import zhconv  # type: ignore
    except ImportError:
        return []
    converted = zhconv.convert(text, "zh-hant")
    return sorted({a for a, b in zip(text, converted) if a != b and a not in SIMPLIFIED_IGNORE})


def _is_exempted(art: str, line: str) -> bool:
    """art 已含「條」字（來自 ARTICLE_RE）。條號緊接「[待核]」或「條號[待核]」者，該條號視為已標記待核而豁免。"""
    pattern = re.escape(art) + r"\s*(?:條號)?\[待核\]"
    return re.search(pattern, line) is not None


def cite_ok(line: str, allow: dict[str, set[str]]) -> bool:
    """行內每個條號皆須：緊接「條號[待核]」，或『法規名+條號』在已查核清單內。
    任何未查核條號皆不得當作確定候選輸出（與 preflight BLOCKED → answer None 對應）。
    """
    laws = re.findall(r"《([^》]{2,20})》", line)
    for m in re.finditer(ARTICLE_RE, line):
        art = m.group(0).replace(" ", "")
        if _is_exempted(art, line):
            continue
        if laws:
            hit = any(statute in laws and art in allowed for statute, allowed in allow.items())
        else:
            hit = any(art in allowed for allowed in allow.values())
        if not hit:
            return False
    return True


PRC_NAME_RES = [
    re.compile(r"《[^》]*(?:網絡|數據|質量|信息|立法法|合同法|物權法|侵權責任|民法典|電子商務法|產品品質法|建設工程|徵收管理|機動車|涉外民事關係|環境保護法|大氣污染|司法解釋|會議紀要)[^》]*》"),
    re.compile(r"若干問題的解釋|法釋〔|司法解釋|指導性案例"),
    re.compile(r"(?:全國法院|最高人民法院|審判工作|民商事審判)[^。\n]{0,12}會議紀要"),
    re.compile(r"《[^》]*臺灣[^》]*(?:民法|刑法|訴訟法|法)》"),
    re.compile(r"證監會|銀保監會|工信部|市場監管|全國人大|最高人民法院|最高人民檢察院|國務院"),
    re.compile(r"《(?:民訴法解釋|民事證據規定)》|消保法"),
]
CONTRAST_MARK = "大陸"


def check_prc(line: str) -> list[str]:
    if CONTRAST_MARK in line:
        return []
    return [f"JUR-002:{m.group(0)}" for r in PRC_NAME_RES for m in r.finditer(line)]


def check_file(path: Path, allow, blacklist) -> list[str]:
    text = read(path)
    violations: list[str] = []
    lines = text.splitlines()

    if not text.startswith("---"):
        violations.append("FM-001:0: 無 frontmatter")
        fm = ""
    else:
        end = text.find("\n---", 3)
        fm = text[3:end] if end > 0 else ""
        for key in REQUIRED_FM:
            if not re.search(rf"^{key}\s*:", fm, re.M):
                violations.append(f"FM-001:1: frontmatter 缺 {key}")
        if not re.search(r"^jurisdiction\s*:\s*TW\s*$", fm, re.M):
            violations.append("FM-002:1: jurisdiction 不是 TW")

    for i, line in enumerate(lines, 1):
        if ALLOW_MARKER in line:
            continue
        for pat in blacklist:
            if pat.search(line):
                violations.append(f"JUR-001:{i}: 禁用詞「{pat.pattern}」")
        if not cite_ok(line, allow):
            violations.append(f"CIT-001:{i}: 未查核條號：{line.strip()[:70]}")
        if RANGE_MARK not in line and UNVERIFIED_MARK not in line:
            for rm in RANGE_RE.finditer(line):
                a, b = rm.group(1), rm.group(2)
                if len(b) == 1 and len(a) >= 3 or int(a) > int(b):
                    continue  # 「第191-1條」屬條之形式
                law_m = re.search(r"《([^》]{2,20})》", line)
                if law_m:
                    allow_set = allow.get(law_m.group(1), set())
                    if f"第{a}-{b}條" in allow_set or (f"第{a}條" in allow_set and f"第{b}條" in allow_set):
                        continue
                violations.append(f"CIT-002:{i}: 未查核條號區間：{rm.group(0)}")
        for v in check_prc(line):
            if ALLOW_MARKER not in line:
                violations.append(f"{v.split(':')[0]}:{i}: 大陸法規名／司法解釋殘留：{v.split(':',1)[1]}")

    bad = simplified_chars(text)
    if bad:
        violations.append(f"ZH-001:0: 簡體殘留 {len(bad)} 字：{''.join(bad[:20])}")

    if not DISCLAIMER_RE.search(text):
        violations.append("DOC-001:0: 缺『不構成法律意見』免責語句")
    if not DRAFT_RE.search(text):
        violations.append("DOC-001:0: 缺『草稿』定位")
    if BASELINE_POINTER not in text:
        violations.append("DOC-002:0: 缺法域基線指標 JURISDICTION.md")
    return violations


def main(argv: list[str]) -> int:
    args = [a for a in argv[1:] if not a.startswith("--")]
    as_json = "--json" in argv
    files = [Path(p).resolve() for a in args for p in glob.glob(str(Path(a)))]
    if not files:
        files = sorted(
            Path(p)
            for p in glob.glob(str(ROOT / "skills" / "*" / "SKILL.md"))
            if not Path(p).parent.name.startswith("_")
        )
    allow, blacklist = load_allowlist(), load_blacklist()

    results = {}
    for f in files:
        violations = check_file(f, allow, blacklist)
        results[str(f.relative_to(ROOT)).replace("\\", "/")] = violations

    failed = [k for k, v in results.items() if v]
    if as_json:
        print(json.dumps(results, ensure_ascii=False, indent=2))
    else:
        for k, v in results.items():
            if v:
                print(f"FAIL {k}  ({len(v)} 違規)")
                for item in v[:12]:
                    print(f"      {item}")
                if len(v) > 12:
                    print(f"      … 其餘 {len(v) - 12} 條")
        print(f"\n{len(files) - len(failed)}/{len(files)} 通過；{len(failed)} 檔有待處置")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
