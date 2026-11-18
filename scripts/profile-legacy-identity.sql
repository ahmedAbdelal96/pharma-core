/*
  PharmaCore safe aggregate profile for Identity, Authentication, Permissions, and Access discovery.

  Execution contract:
  - Run only against the isolated, read-only analysis database restored from the
    approved backup set (PharmaCoreLegacyAnalysis_20261117). Never point this script at a live database.
  - Emits schema metadata, exact counts, aggregate distributions, and candidate join coverage only.
  - STRICT PRIVACY & SECURITY GATE: Never selects individual employee names, usernames,
    passwords, phone numbers, addresses, national IDs, or raw login timestamps.
  - All legacy permission flags and fields remain evidence, not modern privileges.
*/
SET NOCOUNT ON;
USE [PharmaCoreLegacyAnalysis_20261117];

/* 01. Source boundary and database verification */
SELECT N'profile_database' AS metric, DB_NAME() AS value_text, CAST(NULL AS bigint) AS value_number;
SELECT N'database_state' AS metric, state_desc AS value_text, CAST(is_read_only AS bigint) AS value_number
FROM sys.databases WHERE name = DB_NAME();

/* 02. Exact counts of identity, access, and employment tables */
SELECT N'exact_table_count' AS metric, N'Employee' AS table_name, COUNT_BIG(*) AS exact_row_count FROM dbo.Employee
UNION ALL SELECT N'exact_table_count', N'EMP_CONTROL', COUNT_BIG(*) FROM dbo.EMP_CONTROL
UNION ALL SELECT N'exact_table_count', N'user_login', COUNT_BIG(*) FROM dbo.user_login
UNION ALL SELECT N'exact_table_count', N'Jobs', COUNT_BIG(*) FROM dbo.Jobs
UNION ALL SELECT N'exact_table_count', N'Branches_employee_edit', COUNT_BIG(*) FROM dbo.Branches_employee_edit
UNION ALL SELECT N'exact_table_count', N'Employee_absence_money', COUNT_BIG(*) FROM dbo.Employee_absence_money
UNION ALL SELECT N'exact_table_count', N'Employee_cash_advance', COUNT_BIG(*) FROM dbo.Employee_cash_advance
UNION ALL SELECT N'exact_table_count', N'Employee_commission', COUNT_BIG(*) FROM dbo.Employee_commission
UNION ALL SELECT N'exact_table_count', N'Employee_custody_money', COUNT_BIG(*) FROM dbo.Employee_custody_money
UNION ALL SELECT N'exact_table_count', N'Employee_daily_time', COUNT_BIG(*) FROM dbo.Employee_daily_time
UNION ALL SELECT N'exact_table_count', N'Employee_deduction', COUNT_BIG(*) FROM dbo.Employee_deduction
UNION ALL SELECT N'exact_table_count', N'Employee_over_commission', COUNT_BIG(*) FROM dbo.Employee_over_commission
UNION ALL SELECT N'exact_table_count', N'Employee_perks', COUNT_BIG(*) FROM dbo.Employee_perks
UNION ALL SELECT N'exact_table_count', N'Employee_salary', COUNT_BIG(*) FROM dbo.Employee_salary
UNION ALL SELECT N'exact_table_count', N'Employee_work_time', COUNT_BIG(*) FROM dbo.Employee_work_time
UNION ALL SELECT N'exact_table_count', N'Gedo_employee', COUNT_BIG(*) FROM dbo.Gedo_employee;

/* 03. Safe aggregate profiling of Employee credentials & status (NO plaintext data) */
SELECT
    COUNT_BIG(*) AS total_employees,
    COUNT_BIG(emp_id) AS non_null_emp_ids,
    COUNT_BIG(DISTINCT emp_id) AS distinct_emp_ids,
    SUM(CASE WHEN username IS NOT NULL AND LTRIM(RTRIM(username)) <> '' THEN 1 ELSE 0 END) AS employees_with_username,
    SUM(CASE WHEN pass IS NOT NULL AND LTRIM(RTRIM(pass)) <> '' THEN 1 ELSE 0 END) AS employees_with_password,
    SUM(CASE WHEN active = '1' THEN 1 ELSE 0 END) AS active_employees_count,
    SUM(CASE WHEN active = '0' THEN 1 ELSE 0 END) AS inactive_employees_count,
    SUM(CASE WHEN deleted = '1' THEN 1 ELSE 0 END) AS deleted_employees_count,
    SUM(CASE WHEN job_id IS NOT NULL THEN 1 ELSE 0 END) AS employees_with_job_id
FROM dbo.Employee;

/* 04. Safe aggregate profiling of user_login session history (NO session identifiers) */
SELECT
    COUNT_BIG(*) AS total_login_sessions,
    COUNT_BIG(DISTINCT u_id) AS distinct_actors_in_sessions,
    SUM(CASE WHEN u_id IS NULL THEN 1 ELSE 0 END) AS sessions_with_null_uid,
    SUM(CASE WHEN start_time IS NOT NULL THEN 1 ELSE 0 END) AS sessions_with_start_time,
    SUM(CASE WHEN end_time IS NOT NULL THEN 1 ELSE 0 END) AS sessions_with_end_time,
    SUM(CASE WHEN end_time IS NULL THEN 1 ELSE 0 END) AS incomplete_or_abrupt_sessions,
    COUNT_BIG(DISTINCT compu_name) AS distinct_workstations_count,
    MIN(start_time) AS earliest_recorded_session,
    MAX(start_time) AS latest_recorded_session
FROM dbo.user_login;

/* 05. Candidate join match: user_login.u_id -> Employee.emp_id */
SELECT
    COUNT_BIG(l.lu_id) AS total_sessions,
    SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_to_employee_count,
    SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END) AS orphaned_session_count
FROM dbo.user_login l
LEFT JOIN dbo.Employee e ON e.emp_id = l.u_id;

/* 06. Safe aggregate profiling of EMP_CONTROL columns and coverage */
SELECT
    COUNT_BIG(*) AS total_emp_control_rows,
    COUNT_BIG(DISTINCT emp_id) AS distinct_control_emp_ids,
    SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_to_employee_count
FROM dbo.EMP_CONTROL c
LEFT JOIN dbo.Employee e ON e.emp_id = c.emp_id;

/* 07. Historical transaction actor coverage across modules (Aggregates Only) */
SELECT
    N'Sales_header' AS transaction_table,
    COUNT_BIG(*) AS total_headers,
    COUNT_BIG(insert_uid) AS non_null_insert_uid,
    COUNT_BIG(DISTINCT insert_uid) AS distinct_actors
FROM dbo.Sales_header
UNION ALL
SELECT
    N'Purchase_header',
    COUNT_BIG(*),
    COUNT_BIG(insert_uid),
    COUNT_BIG(DISTINCT insert_uid)
FROM dbo.Purchase_header
UNION ALL
SELECT
    N'Gedo_Financial',
    COUNT_BIG(*),
    COUNT_BIG(insert_uid),
    COUNT_BIG(DISTINCT insert_uid)
FROM dbo.Gedo_Financial;
