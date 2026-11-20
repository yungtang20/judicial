#!/usr/bin/env python3
"""簡→繁（zh-hant 字元級）機械轉換，供臺灣化前置使用。

用法：
    python tools/convert_zh_tw.py           # 就地轉換 skills/ 與 docs/ 下的 .md
    python tools/convert_zh_tw.py --check   # 只回報不寫入
    python tools/convert_zh_tw.py <paths...>

只做字元轉換（不動詞彙）；詞彙改寫依 docs/TERM-MAP.md 由人工／agent 執行。
可重複執行（idempotent）。
"""

from __future__ import annotations

import glob
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

try:
    import zhconv  # type: ignore
except ImportError:  # pragma: no cover
    raise SystemExit("需要 zhconv：pip install zhconv")


def targets(args: list[str]) -> list[Path]:
    if args:
        return [Path(p) for a in args for p in glob.glob(a)]
    out: list[Path] = []
    for base in ("skills", "docs"):
        out += [Path(p) for p in glob.glob(str(ROOT / base / "**" / "*.md"), recursive=True)]
    return sorted(out)


def main(argv: list[str]) -> int:
    check = "--check" in argv
    files = targets([a for a in argv[1:] if not a.startswith("--")])
    changed = 0
    for f in files:
        text = f.read_text(encoding="utf-8")
        converted = zhconv.convert(text, "zh-hant")
        if converted != text:
            changed += 1
            if check:
                print(f"SIMPLIFIED {f.relative_to(ROOT)}")
            else:
                f.write_text(converted, encoding="utf-8")
                print(f"CONVERTED {f.relative_to(ROOT)}")
    verb = "待轉換" if check else "已轉換"
    print(f"\n{changed}/{len(files)} 檔{verb}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
