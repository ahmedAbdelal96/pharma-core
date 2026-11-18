/*
  PharmaCore safe aggregate profile for Identity, Authentication, Permissions,
  and Employees discovery.

  Execution contract:
  - Refuse every target except the exact dated LocalDB restore below.
  - Refuse a writable database.
  - Emit metadata, counts, distributions, and candidate coverage only.
  - Never select employee names, usernames, passwords, contacts, national IDs,
    workstation names, session identifiers, or individual transaction rows.
  - `user_login` is profiled as historical session-shaped evidence. A NULL
    end_time is not classified as a current active session.
*/
USE [PharmaCoreLegacyAnalysis_20261117];
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'PharmaCoreLegacyAnalysis_20261117'
    THROW 51200, 'Refusing to profile the wrong database.', 1;

IF COALESCE(CONVERT(nvarchar(128), SERVERPROPERTY('InstanceName')), N'') NOT LIKE N'LOCALDB#%'
    THROW 51201, 'Refusing a non-LocalDB instance.', 1;

IF COALESCE(CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Status')), N'') <> N'ONLINE'
    THROW 51202, 'Refusing a database that is not ONLINE.', 1;

IF COALESCE(CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability')), N'') <> N'READ_ONLY'
    THROW 51203, 'Refusing a writable analysis database.', 1;

/* 01. Provenance and exact source populations */
SELECT N'provenance' AS diagnostic,
       DB_NAME() AS database_name,
       CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')) AS server_name,
       CONVERT(nvarchar(128), SERVERPROPERTY('InstanceName')) AS instance_name,
       CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Status')) AS database_status,
       CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability')) AS updateability,
       compatibility_level,
       collation_name
FROM sys.databases
WHERE name = DB_NAME();

SELECT N'exact_source_count' AS diagnostic, N'Employee' AS table_name, COUNT_BIG(*) AS exact_rows FROM dbo.Employee
UNION ALL SELECT N'exact_source_count', N'Jobs', COUNT_BIG(*) FROM dbo.Jobs
UNION ALL SELECT N'exact_source_count', N'EMP_CONTROL', COUNT_BIG(*) FROM dbo.EMP_CONTROL
UNION ALL SELECT N'exact_source_count', N'user_login', COUNT_BIG(*) FROM dbo.user_login
UNION ALL SELECT N'exact_source_count', N'Employee_daily_time', COUNT_BIG(*) FROM dbo.Employee_daily_time
UNION ALL SELECT N'exact_source_count', N'Employee_absence_money', COUNT_BIG(*) FROM dbo.Employee_absence_money
UNION ALL SELECT N'exact_source_count', N'Employee_cash_advance', COUNT_BIG(*) FROM dbo.Employee_cash_advance
UNION ALL SELECT N'exact_source_count', N'Employee_commission', COUNT_BIG(*) FROM dbo.Employee_commission
UNION ALL SELECT N'exact_source_count', N'Employee_custody_money', COUNT_BIG(*) FROM dbo.Employee_custody_money
UNION ALL SELECT N'exact_source_count', N'Employee_deduction', COUNT_BIG(*) FROM dbo.Employee_deduction
UNION ALL SELECT N'exact_source_count', N'Employee_over_commission', COUNT_BIG(*) FROM dbo.Employee_over_commission
UNION ALL SELECT N'exact_source_count', N'Employee_perks', COUNT_BIG(*) FROM dbo.Employee_perks
UNION ALL SELECT N'exact_source_count', N'Employee_salary', COUNT_BIG(*) FROM dbo.Employee_salary
UNION ALL SELECT N'exact_source_count', N'Employee_work_time', COUNT_BIG(*) FROM dbo.Employee_work_time
UNION ALL SELECT N'exact_source_count', N'Gedo_employee', COUNT_BIG(*) FROM dbo.Gedo_employee
UNION ALL SELECT N'exact_source_count', N'Sales_header', COUNT_BIG(*) FROM dbo.Sales_header
UNION ALL SELECT N'exact_source_count', N'Purchase_header', COUNT_BIG(*) FROM dbo.Purchase_header
UNION ALL SELECT N'exact_source_count', N'Gedo_Financial', COUNT_BIG(*) FROM dbo.Gedo_Financial;

/* 02. Employee identifiers, credentials, lifecycle flags, and job coverage */
SELECT N'employee_identity_shape' AS diagnostic,
       COUNT_BIG(*) AS employee_rows,
       COUNT_BIG(e.emp_id) AS non_null_emp_ids,
       COUNT_BIG(DISTINCT e.emp_id) AS distinct_emp_ids,
       COUNT_BIG(*) - COUNT_BIG(DISTINCT e.emp_id) AS duplicate_emp_id_excess,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(e.emp_code)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS nonblank_employee_codes,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(e.emp_code)), N'')) AS distinct_nonblank_employee_codes,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(e.username)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS username_present_rows,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(e.pass)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS password_present_rows,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(e.card_id)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS national_id_present_rows,
       SUM(CASE WHEN e.job_id IS NOT NULL THEN 1 ELSE 0 END) AS job_id_present_rows
FROM dbo.Employee AS e;

SELECT N'employee_active_distribution' AS diagnostic,
       COALESCE(e.active, N'<NULL>') AS raw_active_value,
       COUNT_BIG(*) AS row_count
FROM dbo.Employee AS e
GROUP BY e.active;

SELECT N'employee_deleted_distribution' AS diagnostic,
       COALESCE(e.deleted, N'<NULL>') AS raw_deleted_value,
       COUNT_BIG(*) AS row_count
FROM dbo.Employee AS e
GROUP BY e.deleted;

SELECT N'employee_job_coverage' AS diagnostic,
       COUNT_BIG(*) AS employee_rows,
       SUM(CASE WHEN e.job_id IS NOT NULL THEN 1 ELSE 0 END) AS job_id_present_rows,
       SUM(CASE WHEN e.job_id IS NOT NULL AND j.job_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_job_rows,
       SUM(CASE WHEN e.job_id IS NOT NULL AND j.job_id IS NULL THEN 1 ELSE 0 END) AS unmatched_job_rows,
       COUNT_BIG(DISTINCT j.job_id) AS distinct_matched_job_ids
FROM dbo.Employee AS e
LEFT JOIN dbo.Jobs AS j ON j.job_id = e.job_id;

SELECT N'jobs_identity_shape' AS diagnostic,
       COUNT_BIG(*) AS job_rows,
       COUNT_BIG(DISTINCT j.job_id) AS distinct_job_ids,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(j.job_code)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS nonblank_job_codes,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(j.job_code)), N'')) AS distinct_nonblank_job_codes
FROM dbo.Jobs AS j;

SELECT N'employee_field_presence' AS diagnostic,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(e.emp_name_ar)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS arabic_name_present,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(e.emp_name_en)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS english_name_present,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(e.emp_gender)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS gender_present,
       SUM(CASE WHEN e.birth_date IS NOT NULL THEN 1 ELSE 0 END) AS birth_date_present,
       SUM(CASE WHEN e.hire_date IS NOT NULL THEN 1 ELSE 0 END) AS hire_date_present,
       SUM(CASE WHEN e.work_date IS NOT NULL THEN 1 ELSE 0 END) AS work_date_present,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(e.mobile)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS mobile_present,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(e.home_tel)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS home_tel_present,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(e.address)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS address_present,
       SUM(CASE WHEN e.basic_salary IS NOT NULL OR e.more_salary IS NOT NULL OR e.absence_money IS NOT NULL OR e.cash_advance IS NOT NULL THEN 1 ELSE 0 END) AS compensation_field_present,
       SUM(CASE WHEN e.emp_commission1 IS NOT NULL OR e.emp_commission2 IS NOT NULL THEN 1 ELSE 0 END) AS commission_field_present,
       SUM(CASE WHEN e.max_disc_per IS NOT NULL OR e.max_disc_money IS NOT NULL THEN 1 ELSE 0 END) AS discount_limit_field_present
FROM dbo.Employee AS e;

SELECT N'employee_daily_time_coverage' AS diagnostic,
       COUNT_BIG(d.emp_code) AS schedule_rows,
       COUNT_BIG(DISTINCT d.emp_code) AS distinct_schedule_employee_codes,
       SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_employee_rows,
       SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END) AS unmatched_employee_rows
FROM dbo.Employee_daily_time AS d
LEFT JOIN dbo.Employee AS e ON e.emp_id = d.emp_code;

/* 03. user_login aggregate history; NULL end_time is incomplete/abrupt evidence, not active state */
SELECT N'login_history_shape' AS diagnostic,
       COUNT_BIG(*) AS login_history_rows,
       COUNT_BIG(l.u_id) AS non_null_actor_references,
       COUNT_BIG(DISTINCT l.u_id) AS distinct_actor_references,
       SUM(CASE WHEN l.u_id IS NULL THEN 1 ELSE 0 END) AS null_actor_reference_rows,
       SUM(CASE WHEN l.start_time IS NOT NULL THEN 1 ELSE 0 END) AS start_time_present_rows,
       SUM(CASE WHEN l.end_time IS NOT NULL THEN 1 ELSE 0 END) AS end_time_present_rows,
       SUM(CASE WHEN l.end_time IS NULL THEN 1 ELSE 0 END) AS incomplete_or_abrupt_rows,
       COUNT_BIG(DISTINCT l.compu_name) AS distinct_workstation_candidates,
       MIN(l.start_time) AS earliest_start_time,
       MAX(l.start_time) AS latest_start_time
FROM dbo.user_login AS l;

SELECT N'login_actor_coverage' AS diagnostic,
       COUNT_BIG(l.lu_id) AS login_history_rows,
       SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_employee_rows,
       SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END) AS unmatched_employee_rows
FROM dbo.user_login AS l
LEFT JOIN dbo.Employee AS e ON e.emp_id = l.u_id;

/* 04. EMP_CONTROL schema shape and row/key coverage; values are never selected */
SELECT N'emp_control_schema_shape' AS diagnostic,
       COUNT_BIG(*) AS total_columns,
       SUM(CASE WHEN c.column_id = 1 AND c.name = N'emp_id' THEN 1 ELSE 0 END) AS key_columns,
       SUM(CASE WHEN NOT (c.column_id = 1 AND c.name = N'emp_id') THEN 1 ELSE 0 END) AS non_key_columns,
       SUM(CASE WHEN NOT (c.column_id = 1 AND c.name = N'emp_id') AND ty.name IN (N'char', N'nchar') AND c.max_length IN (1, 2) THEN 1 ELSE 0 END) AS non_key_single_character_columns,
       SUM(CASE WHEN NOT (c.column_id = 1 AND c.name = N'emp_id') AND NOT (ty.name IN (N'char', N'nchar') AND c.max_length IN (1, 2)) THEN 1 ELSE 0 END) AS non_key_other_shape_columns,
       SUM(CASE WHEN c.is_nullable = 1 THEN 1 ELSE 0 END) AS nullable_columns
FROM sys.columns AS c
JOIN sys.types AS ty ON ty.user_type_id = c.user_type_id
WHERE c.object_id = OBJECT_ID(N'dbo.EMP_CONTROL');

SELECT N'emp_control_column_metadata' AS diagnostic,
       c.column_id,
       c.name AS column_name,
       ty.name AS sql_type,
       c.max_length,
       c.precision,
       c.scale,
       c.is_nullable
FROM sys.columns AS c
JOIN sys.types AS ty ON ty.user_type_id = c.user_type_id
WHERE c.object_id = OBJECT_ID(N'dbo.EMP_CONTROL')
ORDER BY c.column_id;

SELECT N'emp_control_row_coverage' AS diagnostic,
       COUNT_BIG(c.emp_id) AS control_rows,
       COUNT_BIG(DISTINCT c.emp_id) AS distinct_control_employee_ids,
       SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_employee_rows,
       SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END) AS unmatched_employee_rows
FROM dbo.EMP_CONTROL AS c
LEFT JOIN dbo.Employee AS e ON e.emp_id = c.emp_id;

/* 05. Employee auxiliary populations; table existence and row counts are the evidence */
SELECT N'employee_auxiliary_population' AS diagnostic, N'Employee_daily_time' AS table_name, COUNT_BIG(*) AS row_count FROM dbo.Employee_daily_time
UNION ALL SELECT N'employee_auxiliary_population', N'Employee_absence_money', COUNT_BIG(*) FROM dbo.Employee_absence_money
UNION ALL SELECT N'employee_auxiliary_population', N'Employee_cash_advance', COUNT_BIG(*) FROM dbo.Employee_cash_advance
UNION ALL SELECT N'employee_auxiliary_population', N'Employee_commission', COUNT_BIG(*) FROM dbo.Employee_commission
UNION ALL SELECT N'employee_auxiliary_population', N'Employee_custody_money', COUNT_BIG(*) FROM dbo.Employee_custody_money
UNION ALL SELECT N'employee_auxiliary_population', N'Employee_deduction', COUNT_BIG(*) FROM dbo.Employee_deduction
UNION ALL SELECT N'employee_auxiliary_population', N'Employee_over_commission', COUNT_BIG(*) FROM dbo.Employee_over_commission
UNION ALL SELECT N'employee_auxiliary_population', N'Employee_perks', COUNT_BIG(*) FROM dbo.Employee_perks
UNION ALL SELECT N'employee_auxiliary_population', N'Employee_salary', COUNT_BIG(*) FROM dbo.Employee_salary
UNION ALL SELECT N'employee_auxiliary_population', N'Employee_work_time', COUNT_BIG(*) FROM dbo.Employee_work_time
UNION ALL SELECT N'employee_auxiliary_population', N'Gedo_employee', COUNT_BIG(*) FROM dbo.Gedo_employee;

/* 06. Historical actor coverage; no actor values are selected */
SELECT N'historical_actor_coverage' AS diagnostic,
       N'Sales_header.insert_uid' AS actor_source,
       COUNT_BIG(*) AS source_rows,
       COUNT_BIG(h.insert_uid) AS non_null_actor_values,
       COUNT_BIG(DISTINCT h.insert_uid) AS distinct_actor_values
FROM dbo.Sales_header AS h
UNION ALL
SELECT N'historical_actor_coverage', N'Purchase_header.insert_uid', COUNT_BIG(*), COUNT_BIG(h.insert_uid), COUNT_BIG(DISTINCT h.insert_uid)
FROM dbo.Purchase_header AS h
UNION ALL
SELECT N'historical_actor_coverage', N'Gedo_Financial.insert_uid', COUNT_BIG(*), COUNT_BIG(g.insert_uid), COUNT_BIG(DISTINCT g.insert_uid)
FROM dbo.Gedo_Financial AS g;

SELECT N'historical_actor_employee_join' AS diagnostic,
       N'Sales_header.insert_uid' AS actor_source,
       COUNT_BIG(h.insert_uid) AS non_null_actor_values,
       SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_employee_rows,
       SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END) AS unmatched_employee_rows
FROM dbo.Sales_header AS h
LEFT JOIN dbo.Employee AS e ON CONVERT(varchar(50), e.emp_id) = LTRIM(RTRIM(h.insert_uid))
UNION ALL
SELECT N'historical_actor_employee_join', N'Purchase_header.insert_uid', COUNT_BIG(h.insert_uid), SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END), SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END)
FROM dbo.Purchase_header AS h
LEFT JOIN dbo.Employee AS e ON CONVERT(varchar(50), e.emp_id) = LTRIM(RTRIM(h.insert_uid))
UNION ALL
SELECT N'historical_actor_employee_join', N'Gedo_Financial.insert_uid', COUNT_BIG(g.insert_uid), SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END), SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END)
FROM dbo.Gedo_Financial AS g
LEFT JOIN dbo.Employee AS e ON CONVERT(varchar(50), e.emp_id) = LTRIM(RTRIM(g.insert_uid));

/* 07. Completion marker */
SELECT N'profile_completed' AS diagnostic,
       N'aggregate_only' AS output_mode,
       N'no_source_records_selected' AS privacy_boundary,
       N'legacy_permissions_not_promoted' AS authorization_boundary,
       N'NULL_login_end_time_is_not_active_session' AS session_boundary;
