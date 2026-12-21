# Employees module

Employees owns employment records and the agreed monthly salary setting. `MonthlySalaryObligation` snapshots the configured amount for one employee/month; later salary changes do not rewrite a prepared month. `SalaryPayment` links an actual payment to the salary expense document and its CashFinancial movement. Payment date, paid amount and outstanding amount are reconciliation facts, not an additional operating expense.

`IEmployeeReportingReader` is a read-only contract for the Reports module. It returns month obligation totals, posted payment totals and coverage gaps; it never prepares obligations or posts money. Unknown salary remains unknown, and Reports must not estimate a missing historical month from the current employee setting. Salary report endpoints require `employees.salary.view`; payments and configuration require their separate manage permissions.
