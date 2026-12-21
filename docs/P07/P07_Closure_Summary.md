# P07 — Contextual Insight Experience: Closure Summary (EL-W07-06)

**Status:** submitted for final review. Local engineering on the disposable database. **Not customer acceptance; no deployment.**

## Checkpoints

| Work item | Public | Private clone (local) |
|---|---|---|
| EL-W07-01 entry review | `8045d81` | — |
| EL-W07-02 lightbulb + drawer; detail pages | `9362832` | `50a7b16` |
| EL-W07-03 / 04 truthful empty states | `c689bd5` | `35c9c40` |
| **EL-W07-05 list-page queue drawers, menu switch — final tested source** | `cf34d7c` | `677c5f7` |

Contracts and rules unchanged: `assessment v1` / EL-QUOTE-1.0, `order-performance v1` / EL-ORDER-1.0, `order-extension v1` / EL-EXT-1.0, `portfolio-queue v1` rev 1.1 / EL-QUEUE-1.0. No backend change, so the P06 test base (Python 376, .NET 467) is carried forward unchanged.

## What the user sees

| ERP page | Lightbulb opens | Capability |
|---|---|---|
| Quotation detail | Rental Decision (temporary dates, options, why, next step, evidence) | P01 / P02 |
| Rental-order detail | Order Performance + Extension Check | P04 / P05 |
| Quotations list | Review-queue findings for quotations | P06 |
| Rental Orders list | Review-queue findings for rental orders | P06 |

The full-width intelligence cards are no longer in the page body. Nothing opens or loads by itself. The P06 route and menu entry are kept (P07-D1 fallback) and now follow the feature switch.

## P07 acceptance scenarios

| ID | Check | Result |
|---|---|---|
| P07-VA-01 | Feature off: quote / order / list pages identical to plain EasyLift; no lightbulb, no card, no "Review queue" menu entry | Pass (after G-P07-03 fix) |
| P07-VA-02 | Lightbulb first in the action area; does not open by itself; opens current-record insights; Close / Esc restores the page | Pass |
| P07-VA-03 | Finding, why, next step and evidence shown; conditional facts not presented as confirmed (quote "quantity not resolved" → insufficient evidence; order verified gap → check billing) | Pass |
| P07-VA-04 | No badge or colour on the bulb; explicit open with nothing to act on → plain sentence (TP6-RO-01) | Pass |
| P07-VA-05 | Restricted user (tst.extnarrow): drawer shows only the permitted Extension Check, no billing panel; users without permission see no bulb; API authorization unchanged | Pass |
| P07-VA-06 | Evaluator stopped: "temporarily unavailable" with reference, never "no insights"; page keeps working; no polling | Pass |
| P07-VA-07 | Switching from TP6-RO-01 to TP6-RO-02: drawer closed, earlier result not shown | Pass |
| P07-VA-08 | Keyboard: Tab to Insights, Enter opens, Esc closes, focus returns; narrow window (1488 × 645): drawer fits | Pass |
| P07-VA-09 | P06 API checks: 42 / 43 — all functional checks pass; the one difference is the host-line count 3 → 5, the intended W05 change (G-P07-04). Backend unchanged; native page buttons unchanged | Pass with note |
| P07-VA-10 | Normal journey needs no separate page: all capabilities reachable from detail and list pages; P06 route reconciled explicitly (kept, P07-D1) | Pass |

## Limitations and registers
Gaps G-P07-01 … 06; owner decisions P07-D1, P07-D2; deferred DV-P07-01 … 05; P06 items carried (G-P06-01 / 04 / 05 / 06, DV-P06-01 … 06).

## Handover
After acceptance: integrated application verification with Mubashira on her machine with the latest authorized ERP source (reapply the host lines in the P07 change manifest), then customer validation and release approval.
