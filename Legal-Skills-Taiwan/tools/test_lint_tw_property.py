# 本地屬性檢查（不在 CI）：python -m pytest tools/test_lint_tw_property.py
# 對應已修 Bug：6db9a66b（CIT-001/002 引用檢查修正）——以生成器覆蓋任意未查核條號組合，
# 取代僅對現有技能檔的 golden 檢查。
from __future__ import annotations

import os
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import lint_tw  # noqa: E402
from hypothesis import assume, given  # noqa: E402
from hypothesis import strategies as st  # noqa: E402

ALLOW = lint_tw.load_allowlist()
BLACKLIST = lint_tw.load_blacklist()
FAKE_LAWS = ["虛構法規甲", "測試法", "不存在條例"]
TMP_PATH = Path(tempfile.gettempdir()) / "lint_tw_property_test.md"

VALID_HEADER = """---
name: test-skill
description: 臺灣法域測試技能
jurisdiction: TW
law_baseline: 2026-11-16
sources: [JURISDICTION]
---
本檔不構成法律意見，僅供草稿。詳見 JURISDICTION.md。
"""


def check_text(text: str) -> list[str]:
    TMP_PATH.write_text(text, encoding="utf-8")
    return lint_tw.check_file(TMP_PATH, ALLOW, BLACKLIST)


@given(
    law=st.sampled_from(FAKE_LAWS),
    num=st.integers(min_value=900, max_value=99999),
)
def test_unverified_article_is_always_flagged(law: str, num: int) -> None:
    assume(law not in ALLOW)
    assert not lint_tw.cite_ok(f"依《{law}》第{num}條辦理。", ALLOW)


@given(
    law=st.sampled_from(FAKE_LAWS),
    num=st.integers(min_value=900, max_value=99999),
)
def test_marked_unverified_article_is_always_exempt(law: str, num: int) -> None:
    assume(law not in ALLOW)
    assert lint_tw.cite_ok(f"依《{law}》第{num}條條號[待核]辦理。", ALLOW)


@given(num=st.integers(min_value=900, max_value=99999))
def test_check_file_flags_injected_unverified_article(num: int) -> None:
    violations = check_text(VALID_HEADER + f"依《虛構法規甲》第{num}條辦理。\n")
    assert any(v.startswith("CIT-001") for v in violations), violations


@given(num=st.integers(min_value=900, max_value=99999))
def test_check_file_accepts_marked_unverified_article(num: int) -> None:
    violations = check_text(VALID_HEADER + f"依《虛構法規甲》第{num}條條號[待核]辦理。\n")
    assert not any(v.startswith("CIT-001") for v in violations), violations
