"""Apply only manifest-backed version facts to selected public source catalogs.

The article text, original LawSingle snapshot, original LawHistory snapshot, and a
second live LawHistory response must all agree before --write changes a date.
Event-date applicability and verification_status are deliberately preserved.
"""

from __future__ import annotations

import argparse
from datetime import datetime, timezone
import hashlib
import html
import json
from pathlib import Path
import re
import urllib.request

ROOT = Path(__file__).resolve().parents[3]
PRODUCT = ROOT / "judicial3-product"
PUBLIC = ROOT / "legal-skill" / "knowledge" / "public"
EVIDENCE = ROOT / "product" / "evidence" / "gap018-manifest-version-facts-20261208"
MANIFEST_PATH = Path(__file__).with_name("manifest.json")
TARGET_NAMES = ("criminal_public_sources.json", "fraud_debt_public_sources.json")


def sha256_bytes(value: bytes) -> str:
    return hashlib.sha256(value).hexdigest()


def normalized(value: str) -> str:
    return re.sub(r"\s+", "", value)


def load_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8"))


def visible_text(raw: bytes) -> str:
    text = raw.decode("utf-8")
    text = re.sub(r"<script\b[\s\S]*?</script>|<style\b[\s\S]*?</style>", "", text, flags=re.I)
    return normalized(html.unescape(re.sub(r"<[^>]+>", "", text)))


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--write", action="store_true", help="apply verified additive date changes")
    parser.add_argument("--offline", action="store_true", help="reuse the saved second-round LawHistory snapshots")
    args = parser.parse_args()
    if args.offline and args.write:
        raise SystemExit("--offline and --write are mutually exclusive")

    manifest_bytes = MANIFEST_PATH.read_bytes()
    manifest = json.loads(manifest_bytes)
    snapshots = {item["id"]: item for item in manifest["snapshots"]}
    articles = {f"{item['pcode']}:{item['articleNumber']}": item for item in manifest["articles"]}
    laws = {item["pcode"]: item for item in manifest["laws"]}
    EVIDENCE.mkdir(parents=True, exist_ok=True)

    def verified_snapshot(snapshot_id: str) -> bytes:
        snapshot = snapshots[snapshot_id]
        raw = (PRODUCT / snapshot["path"]).read_bytes()
        if len(raw) != snapshot["bytes"] or sha256_bytes(raw) != snapshot["sha256"]:
            raise ValueError(f"snapshot hash/length mismatch: {snapshot_id}")
        return raw

    needed_ids = set()
    catalogs = {}
    for name in TARGET_NAMES:
        catalog = load_json(PUBLIC / name)
        catalogs[name] = catalog
        needed_ids.update(source["id"] for source in catalog["sources"] if source["id"] in articles)

    needed_laws = {source_id.split(":", 1)[0] for source_id in needed_ids}
    second_round = {}
    for pcode in sorted(needed_laws):
        law = laws[pcode]
        history_id = law["lawHistorySnapshotId"]
        original = verified_snapshot(history_id)
        history_path = EVIDENCE / f"{history_id}-round2.html"
        if args.offline:
            fresh = history_path.read_bytes()
            fetched_at = None
        else:
            request = urllib.request.Request(
                snapshots[history_id]["url"],
                headers={"User-Agent": "judicial3-public-legal-source-check/1.0"},
            )
            with urllib.request.urlopen(request, timeout=30) as response:
                fresh = response.read()
                if response.status != 200:
                    raise ValueError(f"LawHistory HTTP {response.status}: {pcode}")
            history_path.write_bytes(fresh)
            fetched_at = datetime.now(timezone.utc).isoformat()
        second_round[pcode] = {
            "snapshot_id": history_id,
            "url": snapshots[history_id]["url"],
            "original_sha256": sha256_bytes(original),
            "round2_sha256": sha256_bytes(fresh),
            "round2_bytes": len(fresh),
            "round2_path": str(history_path.relative_to(ROOT)).replace("\\", "/"),
            "fetched_at_utc": fetched_at,
            "text": visible_text(fresh),
        }

    report = {
        "schema": "gap018-manifest-version-facts/v1",
        "status": "PASS",
        "manifest_path": str(MANIFEST_PATH.relative_to(ROOT)).replace("\\", "/"),
        "manifest_sha256": sha256_bytes(manifest_bytes),
        "mode": "WRITE" if args.write else "OFFLINE_CHECK" if args.offline else "PREFLIGHT",
        "matched_sources": len(needed_ids),
        "changed_sources": 0,
        "changes": [],
        "unchanged_sources": [],
        "unmatched_sources": [],
        "second_round_law_history": [],
        "preserved_invariants": [
            "event_date_applicability remains unchanged",
            "verification_status remains unchanged",
            "effective_date remains NOT_VERIFIED when the amendment record does not state it",
            "valid_until remains unchanged",
        ],
    }

    for name in TARGET_NAMES:
        path = PUBLIC / name
        catalog = catalogs[name]
        original_invariants = {
            source["id"]: (
                source.get("event_date_applicability"),
                source.get("verification_status"),
                source.get("valid_until"),
            )
            for source in catalog["sources"]
        }
        for source in catalog["sources"]:
            source_id = source["id"]
            article = articles.get(source_id)
            if article is None:
                report["unmatched_sources"].append({"catalog": name, "id": source_id})
                continue
            if article.get("status") != "VERIFIED":
                raise ValueError(f"manifest article is not VERIFIED: {source_id}")
            verified_snapshot(article["snapshotId"])
            if normalized(source["text"]) != normalized(article["text"]):
                raise ValueError(f"catalog/manifest text mismatch: {source_id}")

            version = article.get("version") or {}
            published = version.get("amendmentAnnouncedDateISO")
            record_no = version.get("amendmentRecordNo")
            if not published or not record_no:
                raise ValueError(f"missing amendment identity: {source_id}")
            law = laws[article["pcode"]]
            record = next((r for r in law["amendmentRecords"] if r["recordNo"] == record_no), None)
            if record is None or record.get("announcedDateISO") != published:
                raise ValueError(f"amendment record/date mismatch: {source_id}")
            if normalized(record["rawText"]) not in second_round[article["pcode"]]["text"]:
                raise ValueError(f"second-round LawHistory record mismatch: {source_id} record {record_no}")

            proposed = {"published_date": published}
            effective = version.get("effectiveDate") or {}
            if effective.get("status") == "STATED_IN_SOURCE" and effective.get("value"):
                proposed["effective_date"] = effective["value"]
            changes = {}
            for field, value in proposed.items():
                current = source.get(field)
                if current not in (None, "NOT_VERIFIED") and current != value:
                    raise ValueError(f"conflicting existing {field}: {source_id}: {current} != {value}")
                if current != value:
                    changes[field] = {"before": current, "after": value}
                    if args.write:
                        source[field] = value
            detail = {
                "catalog": name,
                "id": source_id,
                "amendment_record_no": record_no,
                "law_history_snapshot_id": law["lawHistorySnapshotId"],
                "law_single_snapshot_id": article["snapshotId"],
                "changes": changes,
            }
            if changes:
                report["changed_sources"] += 1
                report["changes"].append(detail)
            else:
                report["unchanged_sources"].append(detail)

        if args.write and report["changes"]:
            if any(
                (source.get("event_date_applicability"), source.get("verification_status"), source.get("valid_until"))
                != original_invariants[source["id"]]
                for source in catalog["sources"]
            ):
                raise ValueError(f"preserved invariant changed: {name}")
            catalog["catalog_updated_on"] = "2026-12-08"
            path.write_text(json.dumps(catalog, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\r\n" if b"\r\n" in path.read_bytes() else "\n")

    report["second_round_law_history"] = [
        {key: value for key, value in item.items() if key != "text"}
        for _, item in sorted(second_round.items())
    ]
    report_path = EVIDENCE / ("version-facts-round2.json" if args.write else "version-facts-check.json")
    report_path.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")

    if args.write:
        provenance_path = PUBLIC / "PROVENANCE.json"
        provenance = load_json(provenance_path)
        for name in TARGET_NAMES:
            raw = (PUBLIC / name).read_bytes()
            provenance["files"][name]["sha256"] = sha256_bytes(raw)
            provenance["files"][name]["sources"] = len(catalogs[name]["sources"])
        provenance_path.write_text(json.dumps(provenance, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")

    print(json.dumps({
        "status": report["status"],
        "mode": report["mode"],
        "matched_sources": report["matched_sources"],
        "changed_sources": report["changed_sources"],
        "unchanged_sources": len(report["unchanged_sources"]),
        "unmatched_sources": len(report["unmatched_sources"]),
        "law_history_second_round": len(second_round),
        "report": str(report_path.relative_to(ROOT)).replace("\\", "/"),
    }, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
