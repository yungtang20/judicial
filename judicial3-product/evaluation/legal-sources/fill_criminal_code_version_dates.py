"""Fill missing Criminal Code version facts from two official law interfaces.

A session driver saves public article histories through taiwan-legal-db. This tool
requires every saved response to agree with the LawHistory record and updates both
catalogs only after the whole batch passes. --offline rechecks the written catalogs.
"""

from __future__ import annotations

import argparse
from datetime import datetime
import json
from pathlib import Path
import re

from apply_manifest_version_dates import (
    EVIDENCE as PREVIOUS_EVIDENCE,
    MANIFEST_PATH,
    PRODUCT,
    PUBLIC,
    ROOT,
    TARGET_NAMES,
    load_json,
    normalized,
    sha256_bytes,
)

EVIDENCE = ROOT / "product" / "evidence" / "gap018-criminal-code-version-facts-20261208"
PCODE = "C0000001"
LAW_NAME = "中華民國刑法"
CN_NUM = r"[一二三四五六七八九十百千零〇兩]+"


def write_json(path: Path, value, *, newline: str = "\n") -> None:
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline=newline)


def chinese_number(value: str) -> int | None:
    digits = {"零": 0, "〇": 0, "一": 1, "二": 2, "兩": 2, "三": 3, "四": 4, "五": 5, "六": 6, "七": 7, "八": 8, "九": 9}
    section = 0
    number = 0
    seen = False
    for char in value:
        if char in digits:
            number = digits[char]
            seen = True
        elif char == "十":
            section += (number or 1) * 10
            number = 0
            seen = True
        elif char == "百":
            section += (number or 1) * 100
            number = 0
            seen = True
        elif char == "千":
            section += (number or 1) * 1000
            number = 0
            seen = True
        else:
            return None
    return section + number if seen else None


def parse_roc_date(text: str) -> tuple[str | None, str | None]:
    match = re.search(rf"({CN_NUM})年({CN_NUM})月({CN_NUM})日", text)
    if not match:
        return None, None
    year, month, day = (chinese_number(part) for part in match.groups())
    if not year or not month or not day:
        return match.group(0), None
    try:
        iso = datetime(year + 1911, month, day).date().isoformat()
    except ValueError:
        return match.group(0), None
    return match.group(0), iso


def derive_effective(record_text: str, announced_iso: str, article_number: str) -> dict:
    text = normalized(record_text)
    result = {
        "value": None,
        "rocRaw": None,
        "status": "NOT_STATED_IN_SOURCE",
        "rule": None,
        "articleScopedExceptions": [],
        "executiveOrderDates": [],
    }
    order_pattern = rf"(?:令)?發布?第([^，；。]{{1,120}}?)定自({CN_NUM}年{CN_NUM}月{CN_NUM}日)(?:起)?施行"
    for match in re.finditer(order_pattern, text):
        roc_raw, iso = parse_roc_date(match.group(2))
        ids = re.findall(r"\d+(?:-\d+)?", match.group(1))
        result["executiveOrderDates"].append({"rawClause": match.group(0), "rocRaw": roc_raw, "iso": iso, "articleIds": ids})

    deferred = re.search(r"除([^，；。]{1,120}?)之施行日期由行政院定之", text)
    scoped = re.search(rf"除([^，；。]{{1,120}}?)自({CN_NUM}年{CN_NUM}月{CN_NUM}日)(?:起)?施行外", text)
    exception_ids = []
    if deferred:
        exception_ids.extend(re.findall(r"\d+(?:-\d+)?", deferred.group(1)))
    if scoped:
        roc_raw, iso = parse_roc_date(scoped.group(2))
        ids = re.findall(r"\d+(?:-\d+)?", scoped.group(1))
        for article_id in ids:
            result["articleScopedExceptions"].append({
                "articleId": article_id,
                "rocRaw": roc_raw,
                "iso": iso,
                "rawClause": scoped.group(0),
            })
        exception_ids.extend(ids)

    if article_number in exception_ids:
        scoped_for_article = next((item for item in result["articleScopedExceptions"] if item["articleId"] == article_number), None)
        if scoped_for_article and scoped_for_article["iso"]:
            result.update(value=scoped_for_article["iso"], rocRaw=scoped_for_article["rocRaw"], status="STATED_IN_SOURCE", rule="條文自指定日施行（來源明文）")
            return result
        for order in result["executiveOrderDates"]:
            if order["iso"] and article_number in order["articleIds"]:
                result.update(value=order["iso"], rocRaw=order["rocRaw"], status="STATED_IN_SOURCE", rule="施行日期由行政院以命令定之，命令日期見來源")
                return result
        result.update(status="DEFERRED_TO_EXECUTIVE_ORDER_NOT_STATED", rule="來源明文載明施行日期由行政院定之，但頁面未載明該命令日期")
        return result

    if "自公布日施行" in text:
        result.update(value=announced_iso, status="STATED_IN_SOURCE", rule="來源明文『自公布日施行』")
        return result
    single = re.search(rf"(?:並)?自{CN_NUM}年{CN_NUM}月{CN_NUM}日(?:起)?施行", text)
    if single:
        roc_raw, iso = parse_roc_date(single.group(0))
        result.update(value=iso, rocRaw=roc_raw, status="STATED_IN_SOURCE" if iso else "PARSE_FAILED", rule="來源明文指定施行日")
    return result


def response_path(article_number: str) -> Path:
    return EVIDENCE / f"mcp-{PCODE}-{article_number}.json"


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--write", action="store_true")
    parser.add_argument("--offline", action="store_true")
    args = parser.parse_args()
    if args.write and args.offline:
        raise SystemExit("--write and --offline are mutually exclusive")

    EVIDENCE.mkdir(parents=True, exist_ok=True)
    manifest_bytes = MANIFEST_PATH.read_bytes()
    manifest = json.loads(manifest_bytes)
    known_articles = {f"{item['pcode']}:{item['articleNumber']}" for item in manifest["articles"]}
    law = next(item for item in manifest["laws"] if item["pcode"] == PCODE)
    snapshots = {item["id"]: item for item in manifest["snapshots"]}
    history_snapshot = snapshots[law["lawHistorySnapshotId"]]
    original_history = (PRODUCT / history_snapshot["path"]).read_bytes()
    if len(original_history) != history_snapshot["bytes"] or sha256_bytes(original_history) != history_snapshot["sha256"]:
        raise ValueError("original Criminal Code LawHistory hash/length mismatch")

    previous_report = load_json(PREVIOUS_EVIDENCE / "version-facts-round2.json")
    previous_round2 = next(item for item in previous_report["second_round_law_history"] if item["snapshot_id"] == law["lawHistorySnapshotId"])
    round2_history = (ROOT / previous_round2["round2_path"]).read_bytes()
    if sha256_bytes(round2_history) != previous_round2["round2_sha256"]:
        raise ValueError("second-round Criminal Code LawHistory hash mismatch")
    round2_text = normalized(re.sub(r"<[^>]+>", "", round2_history.decode("utf-8")))

    catalogs = {name: load_json(PUBLIC / name) for name in TARGET_NAMES}
    targets = []
    for catalog_name, catalog in catalogs.items():
        for source in catalog["sources"]:
            if source["id"].startswith(PCODE + ":") and source["id"] not in known_articles:
                targets.append((catalog_name, source))
    if not targets and not args.offline:
        raise ValueError("no missing Criminal Code targets")

    article_numbers = sorted({source["id"].split(":", 1)[1] for _, source in targets}, key=lambda value: [int(part) for part in value.split("-")])
    missing_responses = [number for number in article_numbers if not response_path(number).exists()]
    if missing_responses:
        raise ValueError(f"missing saved MCP responses: {missing_responses}")

    report = {
        "schema": "gap018-criminal-code-version-facts/v1",
        "status": "PASS",
        "mode": "WRITE" if args.write else "OFFLINE_CHECK" if args.offline else "PREFLIGHT",
        "law": {"pcode": PCODE, "name": LAW_NAME},
        "manifest_sha256": sha256_bytes(manifest_bytes),
        "law_history_original_sha256": sha256_bytes(original_history),
        "law_history_round2_sha256": sha256_bytes(round2_history),
        "target_catalog_entries": len(targets),
        "target_unique_articles": len(article_numbers),
        "changed_sources": 0,
        "unchanged_sources": 0,
        "changes": [],
        "unchanged": [],
        "preserved_invariants": [
            "event_date_applicability, verification_status, valid_until, text, text_sha256 and url remain unchanged",
            "effective_date remains NOT_VERIFIED unless LawHistory explicitly states it",
        ],
    }
    pending = []

    for catalog_name, source in targets:
        source_id = source["id"]
        article_number = source_id.split(":", 1)[1]
        response = load_json(response_path(article_number))
        if response.get("law", {}).get("pcode") != PCODE or not response.get("success"):
            raise ValueError(f"MCP law identity mismatch: {source_id}")
        current_articles = response.get("articles") or []
        if len(current_articles) != 1 or current_articles[0].get("number") != article_number:
            raise ValueError(f"MCP current article mismatch: {source_id}")
        if normalized(current_articles[0].get("content", "")) != normalized(source["text"]):
            raise ValueError(f"MCP/catalog current text mismatch: {source_id}")

        history = response.get("article_history") or {}
        revisions = history.get("revisions") or []
        if not history.get("available") or not revisions:
            raise ValueError(f"MCP article history unavailable: {source_id}")
        matched_revision = None
        for revision in reversed(revisions):
            revision_text = re.split(r"編\s*註：", revision.get("content", ""), maxsplit=1)[0]
            if normalized(revision_text) == normalized(source["text"]):
                matched_revision = revision
            else:
                break
        if matched_revision is None:
            raise ValueError(f"MCP has no current-text revision: {source_id}")
        lnndate = matched_revision.get("lnndate") or ""
        if not re.fullmatch(r"\d{8}", lnndate):
            raise ValueError(f"MCP current-text revision date missing: {source_id}")
        published = f"{lnndate[:4]}-{lnndate[4:6]}-{lnndate[6:]}"

        scoped_record = None
        for record in law["amendmentRecords"]:
            if record.get("fullTextAmendment") or article_number in record.get("articleTokens", []):
                scoped_record = record
        if scoped_record and scoped_record.get("announcedDateISO") == published:
            version_record = scoped_record
            match_mode = "LAW_HISTORY_ARTICLE_TOKEN"
            effective = derive_effective(version_record["rawText"], published, article_number)
        else:
            version_record = next((record for record in law["amendmentRecords"] if record.get("announcedDateISO") == published), None)
            if version_record is None:
                raise ValueError(f"LawHistory/MCP revision date mismatch: {source_id}: {published}")
            match_mode = "ARTICLE_HISTORY_CURRENT_TEXT_GLOBAL_DATE_UNSCOPED"
            effective = {
                "value": None,
                "rocRaw": None,
                "status": "NOT_STATED_FOR_UNSCOPED_ARTICLE_HISTORY",
                "rule": "逐條歷史確認公布日；全法同日沿革未列本條，不套用其施行規則",
                "articleScopedExceptions": [],
                "executiveOrderDates": [],
            }
        if normalized(version_record["rawText"]) not in round2_text:
            raise ValueError(f"second-round LawHistory record missing: {source_id}")

        proposed = {"published_date": published}
        if effective["status"] == "STATED_IN_SOURCE" and effective["value"]:
            proposed["effective_date"] = effective["value"]
        changes = {}
        for field, value in proposed.items():
            current = source.get(field)
            if current not in (None, "NOT_VERIFIED") and current != value:
                raise ValueError(f"conflicting existing {field}: {source_id}: {current} != {value}")
            if current != value:
                changes[field] = {"before": current, "after": value}
        detail = {
            "catalog": catalog_name,
            "id": source_id,
            "amendment_record_no": version_record["recordNo"],
            "version_match_mode": match_mode,
            "mcp_response": str(response_path(article_number).relative_to(ROOT)).replace("\\", "/"),
            "mcp_revision_action": matched_revision.get("action"),
            "mcp_latest_revision_date": revisions[-1].get("lnndate"),
            "effective_derivation": effective,
            "changes": changes,
        }
        if changes:
            report["changed_sources"] += 1
            report["changes"].append(detail)
        else:
            report["unchanged_sources"] += 1
            report["unchanged"].append(detail)
        pending.append((catalog_name, source, changes))

    if args.write:
        invariants = {
            name: {
                source["id"]: (source.get("event_date_applicability"), source.get("verification_status"), source.get("valid_until"), source.get("text"), source.get("text_sha256"), source.get("url"))
                for source in catalogs[name]["sources"]
            }
            for name in TARGET_NAMES
        }
        for catalog_name, source, changes in pending:
            source.update({field: change["after"] for field, change in changes.items()})
        for name, catalog in catalogs.items():
            if any(
                (source.get("event_date_applicability"), source.get("verification_status"), source.get("valid_until"), source.get("text"), source.get("text_sha256"), source.get("url")) != invariants[name][source["id"]]
                for source in catalog["sources"]
            ):
                raise ValueError(f"preserved invariant changed: {name}")
            catalog["catalog_updated_on"] = "2026-12-08"
            path = PUBLIC / name
            newline = "\r\n" if b"\r\n" in path.read_bytes() else "\n"
            write_json(path, catalog, newline=newline)
        provenance_path = PUBLIC / "PROVENANCE.json"
        provenance = load_json(provenance_path)
        for name in TARGET_NAMES:
            raw = (PUBLIC / name).read_bytes()
            provenance["files"][name]["sha256"] = sha256_bytes(raw)
            provenance["files"][name]["sources"] = len(catalogs[name]["sources"])
        write_json(provenance_path, provenance, newline="\r\n" if b"\r\n" in provenance_path.read_bytes() else "\n")

    report_path = EVIDENCE / ("criminal-code-version-facts.json" if args.write else "criminal-code-version-check.json")
    write_json(report_path, report)
    print(json.dumps({
        "status": report["status"],
        "mode": report["mode"],
        "target_catalog_entries": len(targets),
        "target_unique_articles": len(article_numbers),
        "changed_sources": report["changed_sources"],
        "unchanged_sources": report["unchanged_sources"],
        "report": str(report_path.relative_to(ROOT)).replace("\\", "/"),
    }, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
