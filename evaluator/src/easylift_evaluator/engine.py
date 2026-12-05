"""Deterministic coverage engine (rule version EL-QUOTE-1.0).

Pure function: evaluation_input (dict) -> evaluation_result (dict).
No I/O, no clock, no randomness: the same input always gives the same output.

How it works, in short:
1. Cut the service window into time segments at every date where something changes
   (a unit becomes free, a booking starts or ends).
2. In each segment, decide for every claimed unit: verified, conditional, unknown or unavailable.
3. In each segment, find the best assignment of units to requirements AS A WHOLE (min-cost max-flow):
   cover as many required units as possible, preferring verified over conditional units. One physical
   unit (supplyKey) is used at most once per segment, even across different requirements. Inputs are
   sorted by key first, so the order of requirements or claims never changes the result (review R1-A).
4. Join neighbouring segments that look the same, then pick the plan state, reasons,
   economics and the next action. A stale, missing or unavailable critical source (requirements, fleet,
   driver/site; supplier for supplier plans) keeps the plan "insufficient evidence" (review R1-B).
   A partial (truncated) fleet list cannot prove "infeasible": such a plan is "insufficient evidence" (review R4-A).
"""

from __future__ import annotations

from dataclasses import dataclass, field
from datetime import datetime, timezone
from decimal import Decimal
from typing import Any

from .contract import parse_utc

# Gate code -> reason code shown when that gate is not passed.
GATE_REASON = {
    "equipment_fit": "equipment_fit_unconfirmed",
    "maintenance": "maintenance_unconfirmed",
    "driver": "driver_readiness_unconfirmed",
    "site": "site_clearance_unconfirmed",
    "supplier_commitment": "supplier_unconfirmed",
    "return_readiness": "return_unconfirmed",
}

# Reason code -> next-action code.
REASON_ACTION = {
    "supplier_unconfirmed": "confirm_supplier",
    "return_unconfirmed": "confirm_return",
    "equipment_fit_unconfirmed": "verify_operations",
    "maintenance_unconfirmed": "verify_operations",
    "driver_readiness_unconfirmed": "verify_operations",
    "site_clearance_unconfirmed": "verify_operations",
    "requirement_unresolved": "confirm_requirements",
    "dates_unverified": "confirm_requirements",
    "data_stale": "verify_operations",
    "source_unavailable": "verify_operations",
}

VERIFIED, CONDITIONAL, UNKNOWN, UNAVAILABLE = "verified", "conditional", "unknown", "unavailable"
# P02 (EL-W02-03): the segment lies outside the claim's candidate window. The supply is simply not offered there
# (for example a supplier time slice that starts later). It is not counted and not used to explain a shortfall;
# a shortfall without any offered unit still gives "incomplete_coverage".
NOT_OFFERED = "not_offered"


def _fmt(dt: datetime) -> str:
    return dt.astimezone(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def _unique(ids: list[str]) -> list[str]:
    out: list[str] = []
    for x in ids:
        if x not in out:
            out.append(x)
    return out


class _Reasons:
    """Ordered reason list; the same code appears once with merged evidence."""

    def __init__(self) -> None:
        self._items: dict[str, list[str]] = {}

    def add(self, code: str, evidence: list[str]) -> None:
        self._items.setdefault(code, [])
        self._items[code] = _unique(self._items[code] + list(evidence))

    def codes(self) -> list[str]:
        return list(self._items)

    def to_list(self) -> list[dict[str, Any]]:
        return [{"code": c, "evidenceIds": e} for c, e in self._items.items()]


@dataclass
class _ClaimView:
    """What one claimed unit looks like inside one time segment."""
    status: str
    evidence: list[str]                      # evidence explaining this status
    reasons: list[tuple[str, list[str]]] = field(default_factory=list)


def _claim_in_segment(claim: dict, plan_type: str, s: datetime, e: datetime) -> _ClaimView:
    # Supply type must belong to the plan (a mixed plan may combine types).
    if plan_type != "mixed" and claim["supplyType"] != plan_type:
        return _ClaimView(UNAVAILABLE, list(claim["evidenceIds"]),
                          [("unsupported_supply_class", list(claim["evidenceIds"]))])

    cw = claim["candidateWindow"]
    if cw is None:  # we do not know when this unit is free
        return _ClaimView(UNKNOWN, list(claim["evidenceIds"]), [("return_unconfirmed", list(claim["evidenceIds"]))])
    if s < parse_utc(cw["startUtc"]) or e > parse_utc(cw["endUtcExclusive"]):
        return _ClaimView(NOT_OFFERED, list(claim["evidenceIds"]))

    for b in claim["blockedWindows"]:  # half-open intervals overlap when each starts before the other ends
        if parse_utc(b["interval"]["startUtc"]) < e and s < parse_utc(b["interval"]["endUtcExclusive"]):
            return _ClaimView(UNAVAILABLE, list(b["evidenceIds"]), [("equipment_conflict", list(b["evidenceIds"]))])

    gates = claim["gates"]
    blocked = [g for g in gates if g["state"] == "blocked"]
    if blocked:
        ev = _unique([x for g in blocked for x in g["evidenceIds"]])
        return _ClaimView(UNAVAILABLE, ev, [(GATE_REASON[g["code"]], g["evidenceIds"]) for g in blocked])
    unknown = [g for g in gates if g["state"] == "unknown"]
    pending = [g for g in gates if g["state"] == "pending"]
    if unknown:
        ev = _unique([x for g in unknown + pending for x in g["evidenceIds"]])
        return _ClaimView(UNKNOWN, ev, [(GATE_REASON[g["code"]], g["evidenceIds"]) for g in unknown + pending])
    if pending:
        return _ClaimView(CONDITIONAL, list(claim["evidenceIds"]),
                          [(GATE_REASON[g["code"]], g["evidenceIds"]) for g in pending])
    return _ClaimView(VERIFIED, list(claim["evidenceIds"]))


class _MinCostFlow:
    """Small min-cost max-flow (successive shortest paths, Bellman-Ford). Deterministic for a fixed edge order."""

    def __init__(self, nodes: int) -> None:
        self.graph: list[list[list[int]]] = [[] for _ in range(nodes)]

    def add(self, u: int, v: int, capacity: int, cost: int) -> tuple[int, int, int]:
        self.graph[u].append([v, capacity, cost, len(self.graph[v])])
        self.graph[v].append([u, 0, -cost, len(self.graph[u]) - 1])
        return u, len(self.graph[u]) - 1, capacity

    def flow_on(self, edge: tuple[int, int, int]) -> int:
        u, i, capacity = edge
        return capacity - self.graph[u][i][1]

    def run(self, source: int, sink: int) -> int:
        total = 0
        n = len(self.graph)
        while True:
            dist: list[float] = [float("inf")] * n
            prev: list[tuple[int, int] | None] = [None] * n
            dist[source] = 0
            changed = True
            while changed:
                changed = False
                for u in range(n):
                    if dist[u] == float("inf"):
                        continue
                    for i, (v, cap, cost, _) in enumerate(self.graph[u]):
                        if cap > 0 and dist[u] + cost < dist[v]:
                            dist[v] = dist[u] + cost
                            prev[v] = (u, i)
                            changed = True
            if dist[sink] == float("inf"):
                return total
            push, v = float("inf"), sink
            while v != source:
                u, i = prev[v]  # type: ignore[misc]
                push = min(push, self.graph[u][i][1])
                v = u
            v = sink
            while v != source:
                u, i = prev[v]  # type: ignore[misc]
                edge = self.graph[u][i]
                edge[1] -= push
                self.graph[v][edge[3]][1] += push
                v = u
            total += int(push)


def _flow(requirements: list[dict], claims: list[tuple[dict, "_ClaimView"]], cost_by_status: dict[str, int]):
    """Best assignment for one segment. Returns (units used per (requirementKey, supplyKey), total covered)."""
    reqs = sorted(requirements, key=lambda r: r["requirementKey"])
    edges = sorted(((c, v) for c, v in claims if v.status in cost_by_status),
                   key=lambda cv: (cv[0]["requirementKey"], cv[0]["supplyKey"]))
    supplies = sorted({c["supplyKey"]: c["capacityUnits"] for c, _ in edges}.items())
    req_node = {r["requirementKey"]: 2 + i for i, r in enumerate(reqs)}
    sup_node = {k: 2 + len(reqs) + i for i, (k, _) in enumerate(supplies)}
    net = _MinCostFlow(2 + len(reqs) + len(supplies))
    for r in reqs:
        net.add(0, req_node[r["requirementKey"]], r["requiredUnits"], 0)
    claim_edges = []
    for c, v in edges:
        if c["requirementKey"] in req_node:
            edge = net.add(req_node[c["requirementKey"]], sup_node[c["supplyKey"]], c["capacityUnits"], cost_by_status[v.status])
            claim_edges.append(((c["requirementKey"], c["supplyKey"]), edge))
    for k, capacity in supplies:
        net.add(sup_node[k], 1, capacity, 0)
    total = net.run(0, 1)
    used = {key: net.flow_on(edge) for key, edge in claim_edges if net.flow_on(edge) > 0}
    return used, total


def _allocate(requirements: list[dict], claims: list[tuple[dict, "_ClaimView"]]):
    """Cover as many required units as possible with verified and conditional units, preferring verified ones.
    Also tells whether every requirement could be covered if all unknown units turned out to be usable."""
    used, _ = _flow(requirements, claims, {VERIFIED: 0, CONDITIONAL: 1})
    _, potential = _flow(requirements, claims, {VERIFIED: 0, CONDITIONAL: 0, UNKNOWN: 0})
    return used, potential >= sum(r["requiredUnits"] for r in requirements)


def _boundaries(window_s: datetime, window_e: datetime, claims: list[dict]) -> list[datetime]:
    points = {window_s, window_e}
    for c in claims:
        windows = [b["interval"] for b in c["blockedWindows"]]
        if c["candidateWindow"] is not None:
            windows.append(c["candidateWindow"])
        for w in windows:
            for key in ("startUtc", "endUtcExclusive"):
                t = parse_utc(w[key])
                if window_s < t < window_e:
                    points.add(t)
    return sorted(points)


def _evaluate_plan(plan: dict, requirements: list[dict], window: dict | None,
                   projections: list[dict] | None = None) -> dict[str, Any]:
    reasons = _Reasons()
    base = {"planKey": plan["planKey"], "planType": plan["planType"]}

    if window is None:
        for r in requirements:
            reasons.add("dates_unverified", r["evidenceIds"])
        return {**base, "state": "insufficient_evidence", "coverage": [], "reasons": reasons.to_list(),
                "_usedSupplies": []}

    known_reqs = [r for r in requirements if r["requiredUnits"] is not None]
    for r in requirements:
        if r["requiredUnits"] is None:
            reasons.add("requirement_unresolved", r["evidenceIds"])

    ws, we = parse_utc(window["interval"]["startUtc"]), parse_utc(window["interval"]["endUtcExclusive"])
    claims = plan["coverageClaims"]
    points = _boundaries(ws, we, claims)

    # rows[requirementKey] = list of [start, end, verified, conditional, evidence]
    rows: dict[str, list[list[Any]]] = {r["requirementKey"]: [] for r in known_reqs}
    seg_states: list[str] = []
    used_supplies: set[str] = set()      # P02 EL-W02-04: supplies this plan actually uses (for cost attribution)

    for s, e in zip(points, points[1:]):
        views = [(c, v) for c in claims
                 for v in [_claim_in_segment(c, plan["planType"], s, e)] if v.status != NOT_OFFERED]

        # Order-independent allocation (review item R1-A): the best assignment of units to requirements
        # is found as a whole, not requirement by requirement, and inputs are sorted by their keys first.
        used, coverable_all = _allocate(known_reqs, views)
        used_supplies.update(key for (_, key), n in used.items() if n > 0)

        for r in known_reqs:
            need = r["requiredUnits"]
            mine = sorted(((c, v) for c, v in views if c["requirementKey"] == r["requirementKey"]),
                          key=lambda cv: cv[0]["supplyKey"])
            verified = conditional = 0
            evidence: list[str] = []
            seg_reasons: list[tuple[str, list[str]]] = []

            for wanted in (VERIFIED, CONDITIONAL):
                for c, v in mine:
                    taken = used.get((c["requirementKey"], c["supplyKey"]), 0)
                    if v.status != wanted or taken <= 0:
                        continue
                    evidence += v.evidence
                    if wanted == VERIFIED:
                        verified += taken
                    else:
                        conditional += taken
                        seg_reasons += v.reasons

            if verified < need:  # only explain units that matter for this requirement
                for c, v in mine:
                    if v.status in (UNAVAILABLE, UNKNOWN):
                        evidence += v.evidence
                        seg_reasons += v.reasons
                if not mine:
                    seg_reasons.append(("incomplete_coverage", r["evidenceIds"]))

            shortfall = need - verified - conditional
            if shortfall > 0 and not any(code == "incomplete_coverage" for code, _ in seg_reasons) \
                    and not any(v.status in (UNAVAILABLE, UNKNOWN) for _, v in mine):
                seg_reasons.append(("incomplete_coverage", r["evidenceIds"]))
            for code, ev in seg_reasons:
                reasons.add(code, ev)

            if shortfall > 0:
                # Infeasible only when the gap remains even if every unknown unit turned out to be usable.
                seg_states.append("insufficient_evidence" if coverable_all else "infeasible")
            elif conditional > 0:
                seg_states.append("conditional")
            else:
                seg_states.append("feasible")

            row = [s, e, verified, conditional, _unique(evidence)]
            prev = rows[r["requirementKey"]][-1] if rows[r["requirementKey"]] else None
            if prev and prev[1] == s and prev[2:] == row[2:]:
                prev[1] = e  # merge with the identical previous segment
            else:
                rows[r["requirementKey"]].append(row)

    coverage = [
        {
            "requirementKey": r["requirementKey"],
            "interval": {"startUtc": _fmt(s), "endUtcExclusive": _fmt(e)},
            "requiredUnits": r["requiredUnits"],
            "verifiedUnits": v,
            "conditionalUnits": cnd,
            "evidenceIds": ev,
        }
        for r in known_reqs
        for s, e, v, cnd, ev in rows[r["requirementKey"]]
    ]

    if len(known_reqs) < len(requirements):
        seg_states.append("insufficient_evidence")
    if not known_reqs and not requirements:
        seg_states.append("insufficient_evidence")

    for state in ("infeasible", "insufficient_evidence", "conditional"):
        if state in seg_states:
            break
    else:
        state = "feasible"

    # Review item R4-A: a partial (truncated) fleet list can only UNDER-report capacity. A shortfall may be
    # covered by a unit that was not listed, so "infeasible" cannot be proved: the plan stays "insufficient
    # evidence" and says the candidate list is incomplete. Feasible and conditional results stay as they are,
    # because extra units can only add coverage.
    partial_fleet = [p for p in (projections or []) if p["code"] == "fleet" and p["state"] == "partial"]
    if partial_fleet and state in ("infeasible", "insufficient_evidence"):
        reasons.add("incomplete_coverage", _unique([x for p in partial_fleet for x in p["evidenceIds"]]))
        state = "insufficient_evidence"

    # Review item R1-B: a stale, missing or unavailable critical source can never support a verified
    # (or a verified-infeasible) conclusion. The plan stays "insufficient evidence" and says why.
    gaps = _critical_source_gaps(projections or [], plan["planType"])
    if gaps:
        for code, ev in gaps:
            reasons.add(code, ev)
        state = "insufficient_evidence"
    return {**base, "state": state, "coverage": coverage, "reasons": reasons.to_list(),
            "_usedSupplies": sorted(used_supplies)}


CRITICAL_SOURCES = ("requirements", "fleet", "driver_site")


def _critical_source_gaps(projections: list[dict], plan_type: str) -> list[tuple[str, list[str]]]:
    critical = set(CRITICAL_SOURCES)
    if plan_type in ("supplier_sub_rental", "mixed"):
        critical.add("supplier")
    gaps = []
    for p in projections:
        if p["code"] in critical and p["state"] == "stale":
            gaps.append(("data_stale", list(p["evidenceIds"])))
        elif p["code"] in critical and p["state"] in ("missing", "unavailable"):
            gaps.append(("source_unavailable", list(p["evidenceIds"])))
    return gaps


def _counted_components(plan: dict, used_supplies: list[str]) -> list[dict]:
    """P02 EL-W02-04: the cost components that belong to this plan's result. A component whose obligationKey is a
    supply key of the plan counts only if the plan really USES that supply (an offered but unused supplier costs
    nothing). Any other obligation (transport, owned cost, ...) always counts."""
    supply_keys = {c["supplyKey"] for c in plan["coverageClaims"]}
    return [c for c in plan["costComponents"]
            if c["obligationKey"] not in supply_keys or c["obligationKey"] in used_supplies]


def _economics(msg: dict, used_by_plan: dict[str, list[str]] | None = None) -> dict[str, Any]:
    """Economics (P02 EL-W02-04, EL-T10 / EL-S05):
    - no cost components at all -> "unavailable" (P01: owned preview without costs);
    - knownCosts = per plan, the sum of its VERIFIED counted components, only when they share one currency and tax
      basis; a plan without any verified amount is left out (never a verified zero);
    - missing -> material_cost_missing; assumed -> commercial_basis_unconfirmed; bases differ -> commercial_basis_unconfirmed;
    - "comparable" only with an approved economic policy AND nothing missing or assumed AND one basis for all plans.
      Without a policy the state is "insufficient_evidence": known subtotals are shown, no ranking is implied."""
    used_by_plan = used_by_plan or {}
    plans = msg["candidatePlans"]
    if not any(p["costComponents"] for p in plans):
        return {"state": "unavailable", "knownCosts": [], "limitations": []}

    limitations = _Reasons()
    known = []
    all_bases: set[tuple[str, str]] = set()
    for p in plans:
        counted = _counted_components(p, used_by_plan.get(p["planKey"], []))
        for c in counted:
            if c["state"] == "missing":
                limitations.add("material_cost_missing", c["evidenceIds"])
            elif c["state"] == "assumed":
                limitations.add("commercial_basis_unconfirmed", c["evidenceIds"])
        for c in counted:
            if c["state"] == "verified" and c["amount"] is None:   # contradictory: treated as missing, never as zero
                limitations.add("material_cost_missing", c["evidenceIds"])
        verified = [c for c in counted if c["state"] == "verified" and c["amount"] is not None]
        if not verified:
            continue
        bases = {(c["amount"]["currency"], c["amount"]["taxBasis"]) for c in verified}
        if len(bases) != 1:
            limitations.add("commercial_basis_unconfirmed", _unique([x for c in verified for x in c["evidenceIds"]]))
            continue
        all_bases |= bases
        currency, tax = next(iter(bases))
        total = sum((Decimal(c["amount"]["amount"]) for c in verified), Decimal("0"))
        known.append({"planKey": p["planKey"],
                      "knownCost": {"amount": format(total, "f"), "currency": currency, "taxBasis": tax},
                      "evidenceIds": _unique([x for c in verified for x in c["evidenceIds"]])})

    if len(all_bases) > 1:
        limitations.add("commercial_basis_unconfirmed", _unique([x for k in known for x in k["evidenceIds"]]))
    if msg["policy"]["economicPolicyVersion"] is None and not limitations.codes():
        limitations.add("commercial_basis_unconfirmed", [])
    state = "comparable" if msg["policy"]["economicPolicyVersion"] is not None and not limitations.codes() \
        else "insufficient_evidence"
    return {"state": state, "knownCosts": known, "limitations": limitations.to_list()}


def _limitations(msg: dict) -> list[dict[str, Any]]:
    lim = _Reasons()
    if msg["serviceWindow"] is None:
        lim.add("dates_unverified", [x for r in msg["requirements"] for x in r["evidenceIds"]])
    for p in msg["projections"]:
        if p["state"] == "stale":
            lim.add("data_stale", p["evidenceIds"])
        elif p["state"] in ("missing", "unavailable"):
            lim.add("source_unavailable", p["evidenceIds"])
    return lim.to_list()


def _next_action(plans: list[dict]) -> dict[str, Any] | None:
    for p in plans:
        if p["state"] == "feasible":
            return {"code": "review_supported_plan", "planKey": p["planKey"],
                    "evidenceIds": _unique([x for c in p["coverage"] for x in c["evidenceIds"]])}
    for wanted in ("conditional", "insufficient_evidence"):
        for p in plans:
            if p["state"] != wanted:
                continue
            for r in p["reasons"]:
                if r["code"] in REASON_ACTION:
                    return {"code": REASON_ACTION[r["code"]], "planKey": p["planKey"], "evidenceIds": r["evidenceIds"]}
            return {"code": "confirm_requirements", "planKey": p["planKey"],
                    "evidenceIds": _unique([x for r in p["reasons"] for x in r["evidenceIds"]])}
    if plans:
        return {"code": "review_alternatives", "planKey": None,
                "evidenceIds": _unique([x for p in plans for r in p["reasons"] for x in r["evidenceIds"]])}
    return None


def evaluate(msg: dict[str, Any]) -> dict[str, Any]:
    """Evaluate a validated evaluation_input and return an evaluation_result."""
    window = msg["serviceWindow"]
    plans = [_evaluate_plan(p, msg["requirements"], window, msg["projections"]) for p in msg["candidatePlans"]]
    used_by_plan = {p["planKey"]: p.pop("_usedSupplies") for p in plans}   # internal only, never in the result
    known_requirements = [r for r in msg["requirements"] if r["requiredUnits"] is not None]
    state = "assessed" if window is not None and known_requirements else "insufficient_evidence"
    return {
        "kind": "evaluation_result",
        "schemaVersion": msg["schemaVersion"],
        "correlationId": msg["correlationId"],
        "assessmentKey": msg["assessmentKey"],
        "ruleVersion": msg["policy"]["ruleVersion"],
        "assessmentState": state,
        "plans": plans,
        "economics": _economics(msg, used_by_plan),
        "limitations": _limitations(msg),
        "nextAction": _next_action(plans),
    }
