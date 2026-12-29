# PharmaCore Windows Setup

`PharmaCore.Setup` is a Windows-only packaging utility, not an application runtime project. The installed runtime remains the single ASP.NET Core API plus its static React files. The setup executable embeds the reviewed release payload and runs the local first-install workflow.

## Operator flow

1. Connect to the local PostgreSQL server using the administrator credentials entered in the wizard. Require PostgreSQL 17+ and the installed `pg_trgm` extension files.
2. Refuse an existing target database or any of the fixed PharmaCore service roles. Never drop or reuse an existing target.
3. Create a new database owned by `pharmacore_migrator`, plus distinct `pharmacore_app` and `pharmacore_backup` logins with generated random credentials.
4. Apply EF migrations using the migrator role. Grant runtime DML (with database triggers still enforcing append-only audit), grant read-only backup access, then bootstrap the owner through Identity. The first-install command also asks the module-owned provisioners to create the native primary store (`MAIN`, `الصيدلية`), its default cash drawer (`درج الصيدلية`, zero movements), and the pharmacy profile using the name entered in the wizard. Identity seeds the permission catalog and system roles and assigns `OWNER` to the first account.
5. Protect runtime, migration and backup connection strings with Windows DPAPI for the installing Windows user. Do not persist the PostgreSQL administrator password or the owner’s initial password.
6. Install the versioned application payload in the user profile, add a desktop shortcut and a current-user Startup shortcut, start the API on loopback, and open the browser.

If an operation fails after this run creates the database, remove only that new database and service roles. Never clean up a database or role that existed before the run. Package updates must preserve the installed database and its DPAPI-protected connection settings.

## Build

`scripts/release/Publish-Release.ps1` first builds and verifies the release payload, writes its manifest and file hashes, then calls `Build-PharmaCore-Setup.ps1` to embed it in a self-contained `PharmaCore.Setup.exe`. Both artifacts are written outside the repository. The setup project is built separately from `backend/PharmaCore.slnx` because it is a Windows deployment utility, not another runtime API.

## Security and deployment limits

- The wizard accepts loopback PostgreSQL only. The API binds to `127.0.0.1:5080`.
- The installer uses a PostgreSQL administrator password in process memory for provisioning, then discards it. Generated application credentials are random and DPAPI-protected at rest.
- The owner chooses the initial password in the wizard. Identity validates it, hashes it, and requires a change at first sign-in.
- PostgreSQL itself must already be installed and running. The wizard creates the PharmaCore database and roles; it does not install or replace the PostgreSQL server.
- This setup path creates an empty PharmaCore database and its minimal native operating foundation. It does not import legacy records or create products, prices, stock identities, opening balances, employees, or financial movements.
- The current-user install and Startup shortcut assume the same Windows user runs PharmaCore day to day, because DPAPI secrets are user-scoped.
- A code-signing certificate is not configured; release distribution must provide a trusted SHA-256 through its release channel.
