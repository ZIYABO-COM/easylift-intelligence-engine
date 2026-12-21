# P07 — Change manifest (source-to-component map)

Presentation only. No backend, contract, rule, permission, evaluator or database change.

## Public repository (`integration/react/src/features/intelligence/`)

| File | Change | Work item |
|---|---|---|
| `InsightBulb.tsx` (new) | Neutral "Insights" lightbulb button + non-modal side drawer. Loads nothing by itself; no colour, badge or count; hidden when the feature or permission is off; Esc / Close; focus returns to the button; closes and clears on record / revision change | EL-W07-02 |
| `RentalDecisionPanel.tsx` | Truthful empty state when an option is fully supported (no warning colour) | EL-W07-03 |
| `OrderPerformancePanel.tsx` | Truthful empty state when no period needs a check | EL-W07-04 |
| `PortfolioQueuePage.tsx` | Content split into `PortfolioQueueView` (embeddable, optional fixed record type); `PortfolioQueuePage` route page unchanged in behaviour | EL-W07-05 |

## ERP client host lines (private clone only, `EasyLift-Client/src/`)

| File | Change |
|---|---|
| `pages/quotations/QuotationDetailPage.tsx` | +1 import; `InsightBulb` as first item of the header action area holding `RentalDecisionPanel`; the full-width panel line removed from the page body |
| `pages/orders/RentalOrderDetailPage.tsx` | +1 import; `InsightBulb` first in the action area holding `OrderPerformancePanel` and `OrderExtensionPanel`; the two panel lines removed from the page body |
| `pages/quotations/QuotationsListPage.tsx` | +2 imports; `InsightBulb` next to "+ New Quotation" holding `PortfolioQueueView fixedType="quotation"` |
| `pages/orders/RentalOrdersListPage.tsx` | +2 imports; `InsightBulb` beside the title holding `PortfolioQueueView fixedType="rental_order"` |
| `layouts/AppLayout.tsx` | "Review queue" menu entry shown only when the intelligence feature is on (G-P07-03); entry and route kept (P07-D1 fallback) |

Host lines were edited directly (small, listed above) and must be reapplied / reconciled on Mubashira's latest ERP source (DV-P07-01). Line endings of the ERP files kept (CRLF).
