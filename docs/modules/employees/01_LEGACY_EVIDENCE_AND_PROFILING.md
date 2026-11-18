# 01 — Employees Legacy Evidence and Profiling

**Status:** VERIFIED AGGREGATE EVIDENCE — implementation blocked pending owner decisions
**Profiler:** `scripts/profile-legacy-identity.sql`, executed through ADO.NET against `PharmaCoreLegacyAnalysis_20261117` on `ONLINE`/`READ_ONLY` LocalDB; 18 result sets; no names, usernames, passwords, contacts, workstation names, or individual rows selected.

## Verified population

| Source | Result |
|---|---:|
| `Employee` | 5 rows; 5 distinct/non-null IDs; 5 nonblank/distinct employee codes |
| `Jobs` | 8 rows; 8 distinct IDs and codes |
| `EMP_CONTROL` | 5 rows; 197 columns: 1 key + 196 non-key |
| `user_login` | 2,065 rows; 5 distinct actors; 2,065/2,065 actor references matched |
| `Employee_daily_time` | 10 rows; 5 distinct employees; 10/10 matched |
| `Employee_absence_money`, `cash_advance`, `commission`, `custody_money`, `deduction`, `over_commission`, `perks`, `salary`, `work_time`, `Gedo_employee` | 0 rows each |
| `Sales_header` / `Purchase_header` / `Gedo_Financial` | 24,656 / 811 / 25,866 rows; actor coverage 100% in each; all candidate employee joins matched |

## Field evidence and classification

| Observation | Classification | Decision |
|---|---|---|
| `Employee.job_id` matched `Jobs` for 5/5 employees across 3 jobs | VERIFIED | Preserve source job ID and code; do not infer role permissions |
| Arabic name 5/5; English name 4/5 | VERIFIED | Preserve raw values; English is optional |
| Username present 5/5 and password field present 5/5 | VERIFIED | Do not export or reuse password values; username remains a candidate only |
| Mobile, home telephone, address present 0/5 | VERIFIED | Do not invent contact data or required defaults |
| Compensation, commission, and discount-limit fields present 5/5 | VERIFIED | Treat as sensitive source evidence; no payroll behavior is enabled |
| Raw `active='0'` and `deleted='0'` for all five | VERIFIED | Preserve raw values; target lifecycle meaning is UNKNOWN |
| `EMP_CONTROL`: 194 `char(1)` fields plus `f26`/`f27` `char(10)`; 196 nullable | VERIFIED | Preserve raw field names/values in staging; zero automatic grants |
| Historical actor references resolve to all five employees | VERIFIED | Preserve actor mapping; unresolved future rows remain exceptions |
| Meaning of raw flags and active/deleted encoding | UNKNOWN | Owner/source-code decision required; no silent conversion |

The profiler deliberately reports counts and coverage, not sensitive values. This evidence does not establish that all historical business semantics are understood.
