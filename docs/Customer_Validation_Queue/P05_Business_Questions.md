# P05 — Extension and Renewal: Business questions (Customer Validation Queue)

Engineering continues with the stated fallback until an owner answers. A fallback is **not** an approved customer policy.

| ID | Owner | Question | Engineering fallback until answered | Decision |
|---|---|---|---|---|
| P05-A1 | Operations | When a unit's extension ends on day D − 1 and another booking starts on day D, is that acceptable (same-day / next-day handover), or is a buffer needed (transport, inspection, site move)? | No buffer; the boundary case is shown as **conditional** ("handover to be confirmed") | EL-D02 |
| P05-A2 | Operations / Commercial | Should a **draft** rental order of the same unit block an extension, or only be shown as a provisional hold? | Provisional hold → **conditional**, never confirmed conflict, never free | EL-D02 |
| P05-A3 | Commercial / Operations | How is an approved extension recorded in EasyLift today (new order, re-issued order, agreement), and who confirms it? Which order statuses may be extended? | Preview only (never written); assessable for Confirmed, EquipmentReserved, Dispatched, Active, ReturnDue; not for Draft or ended orders | EL-D08 |
| P05-A4 | Procurement / Finance | For a **supplier (sub-rented) unit**, what proves the supplier can keep the unit for the additional window? | Conditional unless a confirmed sub-rental of that unit covers the window | EL-D04 |
| P05-A5 | Operations | Which units count as an **eligible replacement** (same category only? class / capacity / certification)? | Same category, owned, free for the conflicting interval; fit pending → conditional | EL-D03 |
| P05-B1 | Product owner / access owner | Who may see the extension preview, and should it use its own permission or the P04 order-performance permission? May the preview name the **other** order / customer that holds the unit? | New permission `Intelligence.OrderExtension.View` (default deny); other order identified only with `Sales.RentalOrders.View`, otherwise "another commitment" | EL-D09 |
| P05-B2 | Finance | Should the extension view show customer exposure (P02) next to the order's history? | Not shown in P05 unless approved; P04 history only, within its field scope | EL-D05, EL-D06 |
