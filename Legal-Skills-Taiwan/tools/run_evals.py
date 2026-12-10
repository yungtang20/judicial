#!/usr/bin/env python3
"""離線案例判定（語料層回歸）。

每個案例鎖住「法域事實」不因後續編輯而靜默流失：以 must_include / must_exclude
檢查技能檔內容，並呼叫 lint_tw.py 驗形式契約。不需模型、可重複執行。

用法：
    python tools/run_evals.py            # 跑 evals/cases/*.yaml
    python tools/run_evals.py --list
"""

from __future__ import annotations

import glob
import sys
from pathlib import Path

import yaml

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))

_LINT_ALLOW = None
_LINT_BLACKLIST = None


def run_lint(slug: str) -> tuple[bool, str]:
    """行程內執行 lint：allowlist/blacklist 只載入一次，避免每案例 spawn 子程序重啟。"""
    global _LINT_ALLOW, _LINT_BLACKLIST
    import lint_tw

    if _LINT_ALLOW is None:
        _LINT_ALLOW = lint_tw.load_allowlist()
        _LINT_BLACKLIST = lint_tw.load_blacklist()
    path = ROOT / "skills" / slug / "SKILL.md"
    if not path.exists():
        return False, f"SKILL.md 不存在：skills/{slug}/SKILL.md"
    violations = lint_tw.check_file(path, _LINT_ALLOW, _LINT_BLACKLIST)
    return (not violations), (violations[0] if violations else "OK")


def main(argv: list[str]) -> int:
    cases = sorted(glob.glob(str(ROOT / "evals" / "cases" / "*.yaml")))
    if "--list" in argv:
        for c in cases:
            print(Path(c).name)
        return 0

    failures = 0
    for path in cases:
        spec = yaml.safe_load(Path(path).read_text(encoding="utf-8"))
        slug = spec["slug"]
        problems = []
        try:
            text = (ROOT / "skills" / slug / "SKILL.md").read_text(encoding="utf-8")
        except FileNotFoundError:
            problems.append(f"缺少技能檔：skills/{slug}/SKILL.md")
            print(f"FAIL {Path(path).name} — {spec.get('why', '')}")
            for p in problems:
                print(f"      {p}")
            failures += 1
            continue
        for needle in spec.get("must_include", []):
            if needle not in text:
                problems.append(f"缺少必要內容：{needle}")
        for needle in spec.get("must_exclude", []):
            if needle in text:
                problems.append(f"出現禁用內容：{needle}")
        if spec.get("lint", True):
            ok, summary = run_lint(slug)
            if not ok:
                problems.append(f"lint 未通過（{summary}）")
        status = "PASS" if not problems else "FAIL"
        print(f"{status} {Path(path).name} — {spec.get('why', '')}")
        for p in problems:
            print(f"      {p}")
        failures += 1 if problems else 0

    print(f"\n{len(cases) - failures}/{len(cases)} 案例通過")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
