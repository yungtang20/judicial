#!/usr/bin/env python3
"""臺灣化「前置機械轉換」：把上游技能檔轉成可人工複核的草稿。

只做**不含法律判斷**的改動：
  1. 插入臺灣版 frontmatter 鍵與法域宣告段落（若缺）
  2. 機關／法規／名詞的字面替換（依 docs/TERM-MAP.md 的固定對照）
  3. 大陸法條引文抄錄行 → 改為「法條引用：…；條號[待核]」佔位
  4. 未查核條號所在行補上「條號[待核]」註記
  5. 刪除整段屬大陸專有之章節（記入報告）

不做的：示例改寫、推理修正、制度重寫 —— 那些留給人工／agent 依
docs/CONVERSION-CONTRACT.md 進行。

用法：
    python tools/tw_prepare.py            # 就地在 skills/ 執行，寫出 docs/PREP-REPORT.md
    python tools/tw_prepare.py --dry-run  # 只報告不寫入
"""

from __future__ import annotations

import glob
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCES = ROOT / "docs" / "TW-LAW-SOURCES.md"
REPORT = ROOT / "docs" / "PREP-REPORT.md"

FM_KEYS = (
    "jurisdiction: TW\n"
    "law_baseline: 2026-11-16\n"
    "sources: [JURISDICTION, TW-LAW-SOURCES, TERM-MAP]\n"
)

HEADER = """
> **法域：臺灣（中華民國）現行法。** 法源位階、先例效力、程序期間與文書體例依
> [`JURISDICTION.md`](../../JURISDICTION.md)；可直接引用的條號見
> [`docs/TW-LAW-SOURCES.md`](../../docs/TW-LAW-SOURCES.md)；用語對照見
> [`docs/TERM-MAP.md`](../../docs/TERM-MAP.md)。未經查核的條號一律標 `條號[待核]`。
>
> **免責**：輸出為供執業人員審閱的**草稿**，**不構成法律意見**，不替代律師；
> AI 推論可能出錯或過時，最終判斷由執業人員負責。涉及偵查不公開或個案保密資訊時不得外傳。
"""

# 長字串優先（先替換較長的）
SWAPS: list[tuple[str, str]] = [
    ("高級人民法院", "高等法院"),
    ("中級人民法院", "地方法院"),
    ("基層人民法院", "地方法院"),
    ("最高人民法院", "最高法院"),
    ("最高人民檢察院", "最高檢察署"),
    ("人民法院", "法院"),
    ("人民檢察院", "檢察署"),
    ("人民陪審員", "國民法官"),
    ("公安機關", "警察機關"),
    ("公安部", "內政部警政署"),
    ("中華人民共和國", "臺灣"),
    ("《民法典》", "《民法》"),
    ("民法典", "民法"),
    ("合同法", "民法債編"),
    ("侵權責任法", "民法侵權行為"),
    ("物權法", "民法物權編"),
    ("婚姻法", "民法親屬編"),
    ("繼承法", "民法繼承編"),
    ("勞動合同法", "勞動基準法"),
    ("勞動法", "勞動基準法"),
    ("個人信息保護法", "個人資料保護法"),
    ("數據安全法", "資通安全管理法"),
    ("網絡安全法", "資通安全管理法"),
    ("反不正當競爭法", "公平交易法"),
    ("反壟斷法", "公平交易法"),
    ("消費者權益保護法", "消費者保護法"),
    ("食品安全法", "食品安全衛生管理法"),
    ("行政處罰法", "行政罰法"),
    ("行政復議", "訴願"),
    ("證券法", "證券交易法"),
    ("社會保險法", "勞工保險條例"),
    ("司法解釋", "法規命令及函釋"),
    ("指導性案例", "最高法院裁判"),
    ("人民法院案例庫", "司法院裁判書系統"),
    ("裁判文書", "裁判書"),
    ("類案檢索", "裁判書檢索"),
    ("認罪認罰", "認罪協商"),
    ("量刑指導意見", "量刑審酌基準"),
    ("訴訟時效", "消滅時效"),
    ("追訴時效", "追訴權時效"),
    ("合同", "契約"),
    ("精神損害賠償", "慰撫金"),
    ("誤工費", "工作損失"),
    ("護理費", "看護費"),
    ("經濟補償", "資遣費"),
    ("競業限制", "競業禁止"),
    ("工傷", "職業災害"),
    ("拆遷", "徵收"),
    ("業主", "區分所有權人"),
    ("物業", "公寓大廈管理"),
    ("承包人", "承攬人"),
    ("發包人", "定作人"),
    ("質量", "品質"),
    ("支付令", "支付命令"),
    ("財產保全", "假扣押"),
    ("行為保全", "定暫時狀態處分"),
    ("先予執行", "假執行"),
    ("信息", "資訊"),
    ("數據", "資料"),
    ("人民幣", "新臺幣"),
    ("庭審", "審判期日"),
    ("取保候審", "具保、責付或限制住居"),
    ("監視居住", "限制住居"),
    ("批捕", "羈押"),
    ("抗訴", "上訴"),
    ("信訪", "陳情"),
    ("北大法寶", "（依 MCP-TWLAW.md 所列臺灣資料源）"),
    ("中國裁判文書網", "司法院裁判書系統"),
    ("中國知網", "月旦法學知識庫"),
    ("信用中國", "主管機關公告"),
    ("九民紀要", "最高法院民商事決議"),
]

# 整節刪除：標題命中者（連同其下內容，直到下一個同級或更高級標題）
DROP_SECTION_RE = re.compile(
    r"人民陪審員|審判委員會|檢察委員會|立法法|認罪認罰|量刑指導意見|失信被執行人"
    r"|限制高消費|北大法寶|指導性案例|人民法院案例庫|類案檢索|九民|備案審查"
    r"|經濟特區|民族自治|信訪|中國共產黨|維穩"
)

QUOTED_LAW_RE = re.compile(
    r"^[>\-\*\|\s]*《[^》]{2,40}》\s*第?\s*(?:\d+|[〇一二三四五六七八九十百千]+)\s*條[：:].*$"
)
ARTICLE_RE = re.compile(
    r"第\s*(?:\d+|[〇一二三四五六七八九十百千]+)\s*條"
    r"(?:\s*之\s*(?:\d+|[〇一二三四五六七八九十]+))?"
)


def load_allowlist() -> list[tuple[str, str]]:
    text = SOURCES.read_text(encoding="utf-8").split("## 二、")[0]
    pairs = []
    for line in text.splitlines():
        if not line.startswith("|") or line.startswith("|:") or "條號" in line:
            continue
        cells = [c.strip() for c in line.strip("|").split("|")]
        if len(cells) < 2:
            continue
        for art in ARTICLE_RE.findall(cells[1].replace(" ", "")):
            pairs.append((cells[0], art.replace(" ", "")))
    return pairs


def heading_level(line: str) -> int:
    m = re.match(r"^(#{1,6})\s", line)
    return len(m.group(1)) if m else 0


def drop_sections(lines: list[str]) -> tuple[list[str], list[str]]:
    out: list[str] = []
    dropped: list[str] = []
    i = 0
    while i < len(lines):
        lvl = heading_level(lines[i])
        if lvl and DROP_SECTION_RE.search(lines[i]):
            dropped.append(lines[i].strip())
            i += 1
            while i < len(lines):
                nxt = heading_level(lines[i])
                if nxt and nxt <= lvl:
                    break
                i += 1
            continue
        out.append(lines[i])
        i += 1
    return out, dropped


def add_fm(text: str) -> tuple[str, bool]:
    if not text.startswith("---"):
        return text, False
    end = text.find("\n---", 3)
    if end < 0:
        return text, False
    fm = text[3:end]
    missing = [k for k in ("jurisdiction", "law_baseline", "sources") if f"\n{k}:" not in fm]
    if not missing:
        return text, False
    return text[:end] + "\n" + FM_KEYS.strip("\n") + text[end:], True


def add_header(text: str) -> str:
    if "JURISDICTION.md" in text:
        return text
    end = text.find("\n---", 3)
    body_start = text.find("\n", end + 4)
    if body_start < 0:
        return text + HEADER
    return text[:body_start] + "\n" + HEADER + text[body_start:]


def mark_citations(lines: list[str], allow: list[tuple[str, str]]) -> tuple[list[str], int]:
    marked = 0
    out = []
    for line in lines:
        if QUOTED_LAW_RE.match(line):
            out.append("> 法條引用：臺灣對應法規；條號[待核]（原文引用自大陸法規，已移除）")
            marked += 1
            continue
        arts = [a.replace(" ", "") for a in ARTICLE_RE.findall(line)]
        if arts and "條號[待核]" not in line:
            verified = all(
                any(statute in line and art == a for statute, a in allow) for art in arts
            )
            if not verified:
                line = line.rstrip() + "　（條號[待核]）"
                marked += 1
        out.append(line)
    return out, marked


def main(argv: list[str]) -> int:
    dry = "--dry-run" in argv
    allow = load_allowlist()
    rows = []
    for path in sorted(Path(p) for p in glob.glob(str(ROOT / "skills" / "*" / "SKILL.md"))):
        text = path.read_text(encoding="utf-8")
        prepared = "jurisdiction: TW" in text and "法域：臺灣" in text
        if prepared and "--force" not in argv:
            continue
        text, fm_added = add_fm(text)
        lines, dropped = drop_sections(text.splitlines())
        swaps = 0
        for i, line in enumerate(lines):
            new = line
            for a, b in SWAPS:
                if a in new:
                    swaps += new.count(a)
                    new = new.replace(a, b)
            lines[i] = new
        lines, marked = mark_citations(lines, allow)
        text = "\n".join(lines) + "\n"
        text = add_header(text)
        if not dry:
            path.write_text(text, encoding="utf-8")
        rows.append(
            (path.parent.name, fm_added, swaps, marked, len(dropped), dropped)
        )

    lines_out = ["# PREP-REPORT — 機械前置轉換報告", "", "| skill | frontmatter | 字面替換 | 標待核 | 刪節 | 刪除的節 |", "|:--|:--|--:|--:|--:|:--|"]
    for name, fm, swaps, marked, nd, dropped in rows:
        lines_out.append(
            f"| {name} | {'補' if fm else '已有'} | {swaps} | {marked} | {nd} | {'；'.join(dropped) if dropped else '—'} |"
        )
    lines_out += [
        "",
        "> 此報告只記機械改動。刪除的章節若承載方法論，須依 CONVERSION-CONTRACT 以臺灣對應制度補回。",
    ]
    if not dry:
        REPORT.write_text("\n".join(lines_out) + "\n", encoding="utf-8")
    print(f"{len(rows)} 檔處理完成；報告：{REPORT.relative_to(ROOT)}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
