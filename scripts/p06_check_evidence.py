"""P06 Step 5: checks every saved queue answer docs/P06/evidence/api_*.json against the portfolio-queue v1 schema and
the public-result rules (check_queue_result_semantics). Run from the repository root with the evaluator installed:
    python scripts/p06_check_evidence.py
Prints one line per file and a summary; exit code 1 if any file fails."""

import json
import sys
from pathlib import Path

from easylift_evaluator.contract import ContractError
from easylift_evaluator.queue_contract import check_queue_result_semantics, check_queue_shape

EVIDENCE = Path(__file__).resolve().parents[1] / "docs" / "P06" / "evidence"
failed = 0
files = sorted(EVIDENCE.glob("api_*.json"))
for f in files:
    try:
        msg = json.loads(f.read_text(encoding="utf-8"))
        check_queue_shape(msg, "portfolio_queue_result")
        check_queue_result_semantics(msg)
        print(f"PASS  {f.name}: {len(msg['groups'])} group(s), state {msg['completeness']['state']}")
    except (ContractError, ValueError, KeyError) as exc:
        failed += 1
        print(f"FAIL  {f.name}: {getattr(exc, 'errors', exc)}")
print(f"SUMMARY: {len(files) - failed} passed, {failed} failed")
sys.exit(1 if failed or not files else 0)
