"""Sync the provider public-catalog snapshot into the judicial test fixtures.

ADR-0013 separation: the legal-skills provider repo is the sole authority for
public catalog bytes (legal-skills-taiwan/knowledge/public). The two judicial
test projects carry byte-identical copies as fixtures because tests must run
offline without the sibling repo. This script is the only supported way to
refresh them:

- Verifies every provider file against the provider PROVENANCE.json SHA256
  manifest first; on any mismatch it fails closed and writes nothing.
- Copies file bytes exactly (catalog paths are `-text` in .gitattributes in
  both repos, so line endings are part of the hashed bytes) and re-verifies
  each destination hash after writing.
- Extra files in a fixture directory are left untouched by sync (reported as
  warnings) but fail --check.

Usage (from judicial3-product/):
    python tools/sync-public-catalog-fixtures.py           # sync
    python tools/sync-public-catalog-fixtures.py --check   # verify only, exit 1 on drift
    python tools/sync-public-catalog-fixtures.py --provider <path-to-knowledge/public>

Default provider path: <repo-root>/../legal-skills/legal-skills-taiwan/knowledge/public
"""

from __future__ import annotations

import argparse
import hashlib
import json
import subprocess
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]


def default_provider() -> Path:
    # Resolve via the main worktree so linked worktrees outside the hub
    # (e.g. under %TEMP%) still find the sibling legal-skills checkout.
    try:
        result = subprocess.run(
            ["git", "-C", str(REPO_ROOT), "rev-parse", "--git-common-dir"],
            capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=30,
        )
        if result.returncode == 0 and result.stdout.strip():
            common = Path(result.stdout.strip())
            if not common.is_absolute():
                common = REPO_ROOT / common
            main_root = common.resolve().parent
            return main_root.parent / "legal-skills" / "legal-skills-taiwan" / "knowledge" / "public"
    except Exception:  # noqa: BLE001 - fall through to the sibling layout
        pass
    return REPO_ROOT.parent / "legal-skills" / "legal-skills-taiwan" / "knowledge" / "public"


DEFAULT_PROVIDER = default_provider()
TARGETS = [
    REPO_ROOT / "judicial3-product/tests/Judicial3.Legal.Tests/Fixtures/public-catalog",
    REPO_ROOT / "judicial3-product/tests/Judicial3.Architecture.Tests/Fixtures/public-catalog",
]


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--check", action="store_true", help="verify only; exit 1 on any drift, write nothing")
    ap.add_argument("--provider", type=Path, default=DEFAULT_PROVIDER, help="provider knowledge/public directory")
    args = ap.parse_args()
    provider: Path = args.provider

    prov_path = provider / "PROVENANCE.json"
    if not prov_path.is_file():
        print(f"FAIL provider PROVENANCE.json not found: {prov_path}")
        return 2
    try:
        declared: dict[str, str] = {
            name: meta["sha256"]
            for name, meta in json.loads(prov_path.read_text(encoding="utf-8"))["files"].items()
        }
    except Exception as exc:  # noqa: BLE001 - report and fail closed
        print(f"FAIL provider PROVENANCE.json unreadable: {exc}")
        return 2
    if not declared:
        print("FAIL provider PROVENANCE.json declares no files")
        return 2

    # 1) Verify the provider snapshot itself before touching any fixture.
    payloads: dict[str, bytes] = {}
    for name, expected in sorted(declared.items()):
        src = provider / name
        if not src.is_file():
            print(f"FAIL provider file missing: {name}")
            return 1
        data = src.read_bytes()
        if sha256(data) != expected:
            print(f"FAIL provider hash mismatch: {name} (refusing to sync)")
            return 1
        payloads[name] = data
    payloads["PROVENANCE.json"] = prov_path.read_bytes()
    print(f"provider ok: {len(declared)} files verified against PROVENANCE.json ({provider})")

    expected_names = set(payloads)
    drift = False
    for target in TARGETS:
        rel = target.relative_to(REPO_ROOT)
        extras = sorted(
            p.name for p in target.iterdir() if p.is_file() and p.name not in expected_names
        ) if target.is_dir() else []
        updated = unchanged = 0
        for name in sorted(expected_names):
            dest = target / name
            want = payloads[name]
            current = dest.read_bytes() if dest.is_file() else None
            if current == want:
                unchanged += 1
                continue
            if args.check:
                drift = True
                print(f"DRIFT {rel}/{name}: {'missing' if current is None else 'hash differs'}")
                continue
            dest.parent.mkdir(parents=True, exist_ok=True)
            dest.write_bytes(want)
            if not dest.is_file() or sha256(dest.read_bytes()) != sha256(want):
                print(f"FAIL post-write verification: {rel}/{name}")
                return 1
            updated += 1
        for name in extras:
            if args.check:
                drift = True
                print(f"DRIFT {rel}/{name}: unexpected extra fixture file")
            else:
                print(f"WARN {rel}/{name}: extra fixture file left untouched")
        print(f"{rel}: unchanged={unchanged} updated={updated} extras={len(extras)}")

    if args.check and drift:
        print("CHECK FAIL: fixtures drift from provider snapshot (run without --check to sync)")
        return 1
    print("CHECK PASS" if args.check else "SYNC OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
