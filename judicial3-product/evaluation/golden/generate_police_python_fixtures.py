#!/usr/bin/env python3
"""Generate offline police procedure and police powers golden fixtures."""
import argparse
import json
import sys
from pathlib import Path


def error_code(call, *args):
    try:
        call(*args)
        raise AssertionError("Expected ValueError")
    except ValueError as error:
        return str(error)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--python-repo", required=True)
    parser.add_argument("--output-dir", required=True)
    args = parser.parse_args()
    python_repo = Path(args.python_repo).resolve()
    sys.path.insert(0, str(python_repo))
    from legal_skills_taiwan.integration.police_review import review_procedure
    from legal_skills_taiwan.integration.police_powers_screen import VERSION, review_police_powers

    procedure_cases = [
        {"caseId": "REPORT", "input": {"intake": "REPORT", "intake_form": "ORAL", "role": "VICTIM",
            "role_change_pending": "NO", "rights_expression": "NO", "voluntary_material_received": "YES"}},
        {"caseId": "COMPLAINT", "input": {"intake": "COMPLAINT", "intake_form": "ORAL", "criminal_suspicion": "YES",
            "role": "WITNESS", "role_change_pending": "YES", "rights_expression": "NO"}},
        {"caseId": "DENUNCIATION", "input": {"intake": "DENUNCIATION", "intake_form": "WRITTEN", "complaint_required": "YES"}},
    ]
    for case in procedure_cases:
        case["expected"] = review_procedure(case["input"])
    procedure_invalid = [
        {"caseId": "UNKNOWN_KEY", "input": {"private_note": "合成"}},
        {"caseId": "UNKNOWN_INTAKE", "input": {"intake": "PHONE"}},
        {"caseId": "NULL_ROLE", "input": {"role": None}},
        {"caseId": "UNKNOWN_FORM", "input": {"intake_form": "VIDEO"}},
        {"caseId": "UNKNOWN_ROLE_CHANGE", "input": {"role_change_pending": "MAYBE"}},
    ]
    for case in procedure_invalid:
        case["expectedError"] = error_code(review_procedure, case["input"])

    base = {
        "location_is_public_or_lawfully_entered": True,
        "article_6_grounds": ["reasonable_suspicion_of_crime"],
        "article_7_measures": ["ask_identity_data"],
        "brought_to_duty_post": False,
        "objection_raised": False,
    }
    detention = dict(base, brought_to_duty_post=True, identity_unverifiable_by_questioning_or_document=True,
                     resisted=True, used_coercion=True, command_center_notified=True, designated_person_notified=True)
    powers_cases = [
        {"caseId": "BASELINE", "input": {"published_version": VERSION, "checks": base}},
        {"caseId": "VERSION_REQUIRED", "input": {"published_version": None, "checks": {}}},
        {"caseId": "EMPTY_GROUNDS", "input": {"published_version": VERSION, "checks": dict(base, article_6_grounds=[])}},
        {"caseId": "OBJECTION", "input": {"published_version": VERSION, "checks": dict(base, objection_raised=True)}},
    ]
    for minutes in (0, 180, 181, 9223372036854775807):
        powers_cases.append({"caseId": f"ELAPSED_{minutes}",
            "input": {"published_version": VERSION, "checks": dict(detention, elapsed_minutes_from_stop=minutes)}})
    for case in powers_cases:
        case["expected"] = review_police_powers(case["input"])

    def powers_input(checks=None, version=VERSION):
        return {"published_version": version, "checks": base if checks is None else checks}

    powers_invalid = [
        {"caseId": "EXTRA_KEY", "input": dict(powers_input(), private_note="合成")},
        {"caseId": "NULL_VERSION", "input": powers_input(version=None)},
        {"caseId": "UNKNOWN_GROUND", "input": powers_input(dict(base, article_6_grounds=["unlisted_reason"]))},
        {"caseId": "DUPLICATE_GROUND", "input": powers_input(dict(base, article_6_grounds=[
            "reasonable_suspicion_of_crime", "reasonable_suspicion_of_crime"]))},
        {"caseId": "BOOLEAN_TYPE", "input": powers_input(dict(base, brought_to_duty_post=1))},
        {"caseId": "NEGATIVE_ELAPSED", "input": powers_input(dict(detention, elapsed_minutes_from_stop=-1))},
        {"caseId": "OLD_VERSION", "input": powers_input(version="2016-12-28")},
    ]
    for case in powers_invalid:
        case["expectedError"] = error_code(review_police_powers, case["input"])

    overflow_input = powers_input(dict(detention, elapsed_minutes_from_stop=9223372036854775808))
    overflow = {"caseId": "ELAPSED_INT64_OVERFLOW", "input": overflow_input,
                "pythonAccepted": review_police_powers(overflow_input) is not None,
                "csharpExpectedError": "INVALID_ELAPSED_MINUTES"}

    output = Path(args.output_dir)
    (output / "police_review").mkdir(parents=True, exist_ok=True)
    (output / "police_powers_screen").mkdir(parents=True, exist_ok=True)
    procedure = {"schema": "judicial3-python-police-review-golden/v1", "valid": procedure_cases, "invalid": procedure_invalid}
    powers = {"schema": "judicial3-python-police-powers-golden/v1", "valid": powers_cases,
              "invalid": powers_invalid, "int64Overflow": overflow}
    (output / "police_review" / "procedure.json").write_text(
        json.dumps(procedure, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    (output / "police_powers_screen" / "powers.json").write_text(
        json.dumps(powers, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"WROTE procedure={len(procedure_cases)}+{len(procedure_invalid)} powers={len(powers_cases)}+{len(powers_invalid)} overflow=1")


if __name__ == "__main__":
    main()
