# 03 — Employee Product Requirements and Workflows

**Status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED

## Required workflows

1. View a paginated employee list with Arabic name, code, job, employment status, and account-link state.
2. Open a detail view with non-sensitive profile information and an audit/history summary.
3. Add or edit an employee without creating an account implicitly.
4. Link or unlink an account only through the Identity contract and with an auditable reason.
5. Suspend or retire employment after confirmation; preserve the record and historical actor identity.
6. Review source mappings, unresolved references, and migration exceptions during assisted migration.

## Product rules

- Employee code and preserved legacy ID are stable identity evidence, not authorization.
- Job selection is from verified job references; an unknown legacy job is shown as unresolved, not replaced with a guessed title.
- Account status, roles, and permissions are displayed as Identity-owned information and are not edited by an Employees-only operation.
- No workflow silently creates an OWNER, assigns a role, resets a password, or maps an unknown actor to the administrator.

## End-to-end scenarios

| Scenario | Employees result | Identity handoff | Historical result |
|---|---|---|---|
| New employee, no access | Create `Active` employee with no account link | No Identity mutation | No actor mapping exists yet |
| Approved account enrollment | Employee remains `Active`; link is set only after Identity succeeds | Identity creates account/credential under its own permission and audit contract | Source mapping remains immutable |
| Temporary employment suspension | Set employee `Suspended` | Identity suspends linked account and revokes sessions; no role rewrite | Old actor IDs remain resolvable |
| Retirement/departure | Set employee `Retired` | Identity deactivates or suspends account according to approved policy; sessions revoked | Transactions remain attributed to historical account/source employee |
| Rehire | Create a new employment episode or reviewed reactivation; never silently overwrite history | New account or explicit Identity review; no automatic role restoration | Prior account and actor history remain unchanged |
| Failed Identity handoff | Keep a visible pending/error state or roll back the coordinated mutation | No partial account/link state is presented as complete | Audit records the failure and retry boundary |

## Acceptance boundaries

Every mutation requires authorization, validation, audit attribution, concurrency handling, and a reconciliation-safe result. Empty, duplicate, stale, forbidden, and unresolved-source cases are first-class outcomes.
