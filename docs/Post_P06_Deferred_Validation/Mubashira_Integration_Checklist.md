# Post-P06 local ERP integration checklist (with Mubashira)

First validation environment after P06: **Mubashira's machine**, latest authorized ERP source, appropriate local test data. This is **local integration and regression**, not staging, customer acceptance or production release. No cloud, staging or production deployment.

## A. Before integration

- [ ] Record the authorized ERP branch and commit (replaces the snapshot baseline of the private clone) — DV-03
- [ ] Record the Intelligence candidate: public commit, private integration files, evaluator revision, contract and rule versions
- [ ] Confirm the database provider and the local test database / data route (no real customer data) — DV-04
- [ ] List every host touch point from the change manifests (P01: `Program.cs`, `PermissionCatalog.cs`, `EndpointPermissionMap.cs`, `QuotationDetailPage.tsx`; P04: `PermissionCatalog.cs`, `EndpointPermissionMap.cs`, `RentalOrderDetailPage.tsx` — see `docs/P04/P04_Change_Manifest.md`; plus any added in P05 – P06)

## B. Reconcile and integrate

- [ ] Diff each host touch point against the latest ERP source; resolve drift with Mubashira using the existing architecture and documented interfaces only
- [ ] Copy the intelligence-owned files (same paths as `integration/`); no unrelated ERP change
- [ ] Configure by name from `docs/P03/P03_K03_Environment_Compatibility_Review.md` §2 (switches off first; costs / exposure off)
- [ ] Create the reader login and grants for the provider; run the read-only proofs (PostgreSQL scripts, or SQL Server after DV-10)

## C. Run together and regress

- [ ] Build ERP server and client; start the private evaluator on a private address only
- [ ] .NET Intelligence suite and Python evaluator suite pass
- [ ] Runtime regression on / evaluator-down / feature-off incl. EL-T17 snapshot (`scripts/p01_step6_regression.ps1`)
- [ ] Endpoint authorization (`scripts/p02_step6_endpoint_authz.ps1`), EL-T18 / T19 runtime, EL-T24 native workflows, EL-T25 logs
- [ ] Validate P01 – P06 capabilities through their real application screens and workflows
- [ ] Disablement / recovery drill D1–D8 locally (DV-06), including the client switch (DV-11)
- [ ] Record genuine integration defects; fix and rerun the affected checks

## D. Record

- [ ] Evidence, source checkpoints and sanitized Repomix
- [ ] Update the register statuses (VALIDATED LOCALLY where executed; staging, customer and rollout items keep their original status)
- [ ] List what remains for authorized environment, real-customer acceptance and release
