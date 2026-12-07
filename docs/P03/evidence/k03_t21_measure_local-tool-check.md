# P03 EL-K03 - EL-T21 workload measurement - local-tool-check

> **Tool check only.** Local timings are NOT staging evidence and are not compared with release budgets.

- **Run:** 2026-12-07 16:02:07 UTC, API http://localhost:5160/api, quotation 40000000-0000-4000-8000-000000000001, window 2027-01-10 - 2027-01-20 (end exclusive)
- **Workload:** 30 sequential; 10 concurrent x 3 rounds; cancellation after 50 ms

| Measure | Value |
|---|---|
| Sequential statuses | 200 x30 |
| Sequential latency p50 / p95 / max (ms) | 15 / 20.6 / 32.1 |
| Concurrent statuses (429 = rate limit) | 200 x30 |
| Concurrent round time p50 / p95 / max (ms) | 66.2 / 84.3 / 84.3 |
| Caller cancellation | not exercised: the request finished in 15.8 ms, before 50 ms (choose -CancelAfterMs below the measured p50) |
| Next request after the cancellation test | 200 |
| p95 against budget | no approved budget yet (D-03) - not assessed |
