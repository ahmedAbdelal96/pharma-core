# R3 — Employee and Monthly Salary Management

Updated: 2026-12-21

**Status: R3 COMPLETE — READY FOR R4.** This is a small monthly salary workflow, not a payroll/HR subsystem.

## Delivered

- Employees now has a nullable current monthly salary. Salary visibility is separately authorized, salary changes require `employees.salary.manage`, an `xmin` token and a reason, and every change is audited. Existing employee IDs, status and account links are unchanged by the additive migration.
- Preparing a month snapshots each active employee's configured amount once under a PostgreSQL advisory lock. A unique employee/year/month key prevents duplicates; current salary changes after preparation do not change that month's obligation. Unknown amounts remain unknown and do not create zero obligations.
- Salary payments support partial/full amounts. A locked obligation prevents concurrent overpayment. One idempotent payment records its exact amount/date and is posted atomically with the existing `SALARIES` financial document and account movement. `employees.salary.pay` and `cash.expense.post` are both required; account restrictions and cashier-shift policy are inherited from CashFinancial.
- Existing CashFinancial reversal remains the correction path. A reversed salary expense is retained in history and excluded from paid totals, reopening that amount as due; no salary row or original movement is deleted.
- The `/employees/salaries` RTL screen includes month/year, current period totals, salary status, payment history, active account selection, full/partial payment dialog, mobile cards and print. Salary fields stay hidden from ordinary employee viewers. Payment retry details use session storage only to reuse an in-flight idempotency key; no credentials are stored.
- The existing legacy employee projection reads source identity/name/job evidence only. It has no salary mapping and does not write employee salary configuration or R3 tables; legacy unknown salary remains null.

## Verification

| Check | Result |
|---|---|
| ASP.NET Core build | PASS, 0 warnings / 0 errors |
| Employees PostgreSQL acceptance | PASS, 4/4: employee compatibility, stale-token denial, last-owner safety, salary snapshot/payment/reversal/idempotency/overpayment and salary permission denial |
| Legacy SQL Server isolated source-reader acceptance | PASS, 1/1 against its generated sanitized LocalDB backup fixture |
| Backend unit tests | PASS, 10/10 |
| Frontend typecheck and lint | PASS |
| Frontend Vitest | PASS, 20 files / 111 tests |
| Production frontend build | PASS |
| Authenticated real Chromium | PASS, 1/1: employee salary update, isolated store/drawer, monthly obligation preparation, salary expense posting and paid status |
| EF model/migration check | PASS, no pending model changes |

## Database safety and migration evidence

- `pharmacore_dev` was backed up to `D:\PharmaCoreProtectedBackups\R3EmployeeSalaries\pharmacore_dev_20261221_180637.dump` using the ACL-restricted custom-format backup script. Archive size: 128,335,180 bytes. SHA-256: `0BE14B9DBB0AB685741656309021CDF92DDBDE8F8E4BF35A2C9A4ABCCD1A0AC2`. `pg_restore --list` passed.
- The backup restored to a newly created `pharmacore_restore_r3_salary` database in 38 seconds. Migration `20261221154824_R3EmployeeSalaries` applied successfully there, then to `pharmacore_dev` after the rehearsal. No database was reset or restored over.
- Read-only post-migration counts matched between `pharmacore_dev` and the restored pre-migration snapshot: catalog products 33,551; stock identities 9,691; stock balances 9,691; legacy purchase headers/evidence 814; purchase lines 13,616; historical sales headers 25,839; historical sales lines 41,135; legacy financial evidence 26,904; financial documents 0; employees 0. The three R3 tables have 0 rows in both development and restore. Migration history is 59 rows in both.
- All salary write tests and browser fixtures ran only against `pharmacore_test_r3_salary` (PostgreSQL 17). No synthetic salary, movement, employee or account records were written into `pharmacore_dev`.

## Data boundary

`pharmacore_dev` currently has no Employees rows and therefore no actual salary amount or salary payment to reconcile. This is intentionally reported rather than populated with fictional staff/payroll. The operator can add actual employee records and agreed salaries through the UI; the legacy source projection does not provide salary values.
