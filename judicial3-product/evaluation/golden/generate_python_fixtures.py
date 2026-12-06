#!/usr/bin/env python3
"""Generate offline Python golden fixtures. Never used by the C# runtime."""
import argparse
import json
import sys
from pathlib import Path


PYTHON_ONLY_ELEMENT_IDS = {
    "FRAUD_AGG_PUBLIC_AUTHORITY", "FRAUD_AGG_JOINT_ACTORS", "FRAUD_AGG_PUBLIC_DISSEMINATION",
    "FRAUD_AGG_TECH_FABRICATION", "FRAUD_ACT_CROSS_BORDER", "FRAUD_ACT_PARTICIPANT_CIRCUMSTANCE",
    "FRAUD_ACT_ORGANIZATION_LEADERSHIP",
}
PYTHON_ONLY_VICTIM_QUESTION_ELEMENT_IDS = {"FRAUD_INTENT", "CIVIL_NO_ATTRIUTABLE_CAUSE"}
CANDIDATE_MAP = [
    ("FRAUD_339_CANDIDATE", "FRAUD_TAKING",
     ["FRAUD_INTENT", "FRAUD_DECEPTION", "FRAUD_ERROR", "FRAUD_DISPOSITION", "FRAUD_DAMAGE", "FRAUD_CAUSATION"]),
    ("FRAUD_BENEFIT_339_CANDIDATE", "FRAUD_BENEFIT",
     ["FRAUD_BENEFIT_INTENT", "FRAUD_BENEFIT_DISPOSITION", "FRAUD_BENEFIT_GAIN", "FRAUD_CAUSATION"]),
    ("CIVIL_DEBT_CANDIDATE", "CIVIL_DELAY",
     ["CIVIL_OBLIGATION", "CIVIL_DUE_DATE", "CIVIL_NON_PERFORMANCE", "CIVIL_NO_ATTRIUTABLE_CAUSE"]),
]


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--python-repo", required=True)
    parser.add_argument("--output", required=True)
    args = parser.parse_args()
    python_repo = Path(args.python_repo).resolve()
    sys.path.insert(0, str(python_repo))
    from legal_skills_taiwan.integration.fraud_debt_analysis import analyze_fraud_debt
    from legal_skills_taiwan.integration.fraud_debt_questions import generate_initial_questions
    from legal_skills_taiwan.integration.traceability import build_trace

    data = json.loads((python_repo / "examples" / "synthetic-fraud-delay.json").read_text(encoding="utf-8"))
    data["facts"] = [dict(fact, text=fact["text"] if fact["text"].startswith("合成") else "合成：" + fact["text"])
                     for fact in data["facts"]]
    analysis = analyze_fraud_debt(**data, provider="")
    questions = generate_initial_questions(
        case_id=data["case_id"], analysis=analysis, person_id="P-B", person_role="VICTIM", max_questions=None)

    trace_analysis = dict(analysis)
    trace_analysis["evidence_items"] = [dict(item, disclosed_to=["P-B"] if item["id"] == "E1" else [])
                                        for item in analysis["evidence_items"]]
    question = {
        "question_id": "Q-TRACE", "person_id": "P-B", "person_role": "VICTIM",
        "related_element_id": "FRAUD_DECEPTION", "related_evidence_ids": ["E1"],
        "procedure_source_ids": [],
    }
    trace_analysis["_generated_questions"] = {"P-B": [question]}
    trace = build_trace(trace_analysis)
    question_edges = [edge for edge in trace["edges"] if edge["from"] == "question:Q-TRACE"]
    undisclosed = dict(trace_analysis)
    undisclosed["evidence_items"] = [dict(item, disclosed_to=[]) for item in trace_analysis["evidence_items"]]
    try:
        build_trace(undisclosed)
        raise AssertionError("Python accepted undisclosed evidence")
    except ValueError as error:
        undisclosed_error = str(error)

    common_elements = [item for item in analysis["element_links"] if item["element_id"] not in PYTHON_ONLY_ELEMENT_IDS]
    python_candidates = {item["charge_id"]: item for item in analysis["candidate_charges"]}
    candidates = []
    for python_id, csharp_id, element_ids in CANDIDATE_MAP:
        python_candidate = python_candidates[python_id]
        python_element_ids = {item["element_id"] for item in python_candidate["elements"]}
        if not set(element_ids).issubset(python_element_ids):
            raise AssertionError(f"Python candidate {python_id} lacks shared elements")
        candidates.append({
            "candidateId": csharp_id, "pythonCandidateId": python_id,
            "pythonOffense": python_candidate["name"], "status": python_candidate["legal_conclusion"],
            "elementIds": element_ids,
        })
    fixture = {
        "schema": "judicial3-python-golden/v1",
        "generator": "integration/fraud_debt_analysis.py + fraud_debt_questions.py + traceability.py",
        "scope": "Only fields defined on both Python and C# contracts; extended catalogs and Python-only reviews are excluded.",
        "excludedPythonOnlyElementIds": sorted(PYTHON_ONLY_ELEMENT_IDS),
        "input": {
            "caseId": data["case_id"],
            "facts": [{
                "id": fact["id"], "personId": fact["person_id"], "text": fact["text"],
                "elementIds": fact["element_ids"],
            } for fact in data["facts"]],
            "evidence": [{
                "id": item["id"], "description": item["description"], "factIds": item["fact_ids"],
                "elementDirections": item.get("element_directions", {}),
            } for item in data["evidence"]],
        },
        "analysis": {
            "caseId": analysis["case_id"],
            "legalConclusion": analysis["legal_conclusion"],
            "fieldUsePermitted": analysis["field_use_permitted"],
            "formalApproved": analysis["formal_approved"],
            "modelAvailable": analysis["model_available"],
            "elements": [{
                "elementId": item["element_id"], "name": item["element_name"], "statute": item["statute"],
                "sourceIds": item["source_ids"], "elementStatus": item["element_status"],
                "evidenceSupportIds": item["evidence_support_ids"], "evidenceOpposeIds": item["evidence_oppose_ids"],
                "relatedFactIds": item["related_fact_ids"], "requirement": item["requirement"],
            } for item in common_elements],
            "evidenceRelations": analysis["evidence_relations"],
            "candidates": candidates,
        },
        "questions": {
            "personId": "P-B", "personRole": "VICTIM",
            "excludedRoleSpecificElementIds": sorted(PYTHON_ONLY_VICTIM_QUESTION_ELEMENT_IDS),
            "textPurposeParity": "DIFFERENT_BY_DESIGN_NOT_COMPARED",
            "legalConclusion": questions["legal_conclusion"],
            "fieldUsePermitted": questions["field_use_permitted"],
            "formalApproved": questions["formal_approved"],
            "items": [{
                "elementId": item["related_element_id"], "name": item["related_element_name"],
                "personId": item["person_id"], "personRole": item["person_role"],
                "text": item["text"], "purpose": item["purpose"], "sourceIds": item["related_statutes"],
            } for item in questions["questions"] if item["related_element_id"] not in PYTHON_ONLY_VICTIM_QUESTION_ELEMENT_IDS],
        },
        "trace": {
            "evidenceId": "E1", "disclosedTo": ["P-B"], "question": question,
            "questionEdges": question_edges, "undisclosedError": undisclosed_error,
        },
    }
    output = Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(fixture, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"WROTE {output} ({len(fixture['analysis']['elements'])} elements, {len(fixture['questions']['items'])} questions)")


if __name__ == "__main__":
    main()
