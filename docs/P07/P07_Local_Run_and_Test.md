# P07 — Local build, run and test instructions (P07 §11)

Disposable local environment only. Credentials are never stored in files: `scripts/dev_test_env.ps1` asks for them.

## Repositories
| Repo | Path (developer machine) | Rule |
|---|---|---|
| Public engine `ZIYABO-COM/easylift-intelligence-engine` | `…\easylift-intelligence-engine` | Source of truth for intelligence files |
| Private ERP clone | `…\easylift-intelligence` | Test harness; **never pushed** |

`scripts\sync_to_clone.ps1` copies `integration/dotnet` → `EasyLift-Server` and `integration/react` → `EasyLift-Client`.

## Start (four PowerShell windows, each first: `. .\scripts\dev_test_env.ps1` in the engine folder)
| Window | Command |
|---|---|
| 1 Evaluator | `powershell -ExecutionPolicy Bypass -File scripts\dev_start_evaluator.ps1` (port 8090; if another program holds 8090, stop it first) |
| 2 API | `.\scripts\dev_start_api.ps1` (port 5160; `-Off` = feature off) |
| 3 Client | in `EasyLift-Client`: `$env:VITE_API_URL="http://localhost:5160/api"`, `$env:VITE_INTELLIGENCE_ENABLED="true"`, `npm run dev` (port 5173) |
| 4 Tests | see below |

## Tests
| Suite | Command | P07 status |
|---|---|---|
| Python | `cd evaluator; .\.venv\Scripts\python.exe -m pytest -q` | Backend unchanged in P07 — 376 carried from P06 |
| .NET | `cd …\EasyLift-Server; dotnet test EasyLift.Intelligence.Tests` (evaluator running) | Unchanged in P07 — 467 carried from P06 |
| P06 API checks | `powershell -ExecutionPolicy Bypass -File scripts\p06_api_checks.ps1` | 42 / 43 (host-reference count, G-P07-04). Afterwards `git restore docs/P06/evidence/` — accepted P06 evidence must not change |
| Client build | `cd EasyLift-Client; npm run build` | Must build |

## P07 manual checks (users from the TST fixtures; one login every ~2 minutes to avoid the login rate limit)
| VA | Steps |
|---|---|
| 01 | Restart the client with `VITE_INTELLIGENCE_ENABLED="false"`: no Insights button, no card, no "Review queue" menu entry |
| 02 – 04 | Admin: quotation detail → Insights → Rental Decision; rental order TP6-RO-01 / TP6-RO-02 → Insights → Check billing coverage |
| 05 | `tst.extnarrow`: rental order TP5-RO-12 → Insights shows Extension Check only |
| 06 | Stop the evaluator → Check → "temporarily unavailable" (not "no insights") |
| 07 | TP6-RO-01 → check → open TP6-RO-02 → earlier result not shown |
| 08 | Keyboard Tab / Enter / Esc; DevTools device toolbar at 390 px and 768 px width |
| 09 | DevTools Network while using the drawers: only intelligence preview / query requests; native quotation and rental-order buttons work |
| 10 | Every capability reachable from detail and list pages |
