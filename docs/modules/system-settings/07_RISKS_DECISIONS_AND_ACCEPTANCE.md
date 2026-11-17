# System Settings — Architectural Risks, Decisions, and Acceptance Criteria

**Status:** Final design review — not yet implemented.
**Preceding documents:** All previous `01` through `06` documents.
**Verdict:** `PARTIALLY READY — CRITICAL DECISIONS REQUIRED`

---

## 1. Risk Register

Each risk is classified by **Severity** (HIGH / MEDIUM / LOW), **Probability**, **Impact**, **Status**, and **Mitigation**.

---

### RISK-01 — `bar_type` and `bar_size` Enum Values Unknown

| Field | Value |
|---|---|
| **Severity** | HIGH |
| **Probability** | Certain (values exist in production, mapping unknown) |
| **Impact** | Cannot implement barcode label format selection UI; label format dropdown will be empty or guessed |
| **Status** | BLOCKED — owner must supply values |
| **Legacy source** | `co_inf.bar_type`, `co_inf.bar_size` — single row with values not decodable from schema alone |

**Mitigation:**
- Owner must open the legacy desktop application and inspect the barcode settings screen.
- Each value must be mapped to a physical label dimension (e.g., 38×25mm, 58×30mm) and format name.
- Until confirmed, the `barcode_label_configs` table stores these as unconstrained `varchar` and the UI renders a free-text field instead of a dropdown.

**Acceptance gate:** A documented table of `bar_type` → format name and `bar_size` → dimension (mm) with ≥ 2 confirmed physical entries, signed off by pharmacy owner.

---

### RISK-02 — Bootstrap Authentication Gap

| Field | Value |
|---|---|
| **Severity** | HIGH |
| **Probability** | Certain — will occur on every fresh installation |
| **Impact** | First-run settings write blocked in Production because Identity module is not yet built; pharmacy cannot be initialized without a workaround |
| **Status** | UNRESOLVED — owner + security architect must decide |

**Context:**
- In Development (`ASPNETCORE_ENVIRONMENT=Development`), authorization is bypassed at the middleware level.
- In Production, every write requires a valid authenticated session.
- The Identity module (users, roles, JWT issuance) is not yet built.
- This creates a chicken-and-egg problem: settings cannot be written without auth; auth requires the system to be initialized.

**Proposed options (owner must choose one):**

| Option | Description | Risk |
|---|---|---|
| **A — Unauthenticated first-run write** | Allow anonymous `PUT /api/system-settings/profile` only when `pharmacy_profiles` is empty | Attack surface on fresh installations; must be guarded by empty-table check |
| **B — CLI seed script** | Provide a `dotnet run --seed` command that writes initial settings from a JSON config file at deploy time | No runtime risk; requires documented deploy procedure |
| **C — Deferred until Identity** | Do not expose write endpoints in Production until Identity is delivered | Settings module is read-only in Production for the interim; acceptable only if Identity is imminent |

**Acceptance gate:** Written owner decision selecting Option A, B, or C before implementation begins.

---

### RISK-03 — Logo Binary Storage Strategy Undecided

| Field | Value |
|---|---|
| **Severity** | MEDIUM |
| **Probability** | High — pharmacy logo is a business requirement |
| **Impact** | Cannot implement logo upload; `logo_storage_key` column design depends on storage choice |
| **Status** | UNRESOLVED |

**Legacy source:** `co_inf.logo` — SQL Server `image` type (binary BLOB, size unknown).

**Proposed options:**

| Option | Description | Tradeoff |
|---|---|---|
| **A — Local file system** | Store on server disk under a configured path; return relative URL | Simplest; not suitable for multi-server deployments |
| **B — PostgreSQL `bytea`** | Store binary directly in PostgreSQL | Avoids file system; not recommended for files > 1 MB; impacts DB size |
| **C — Object storage (MinIO / S3)** | Store in object store; save object key in `logo_storage_key` | Scalable; requires additional infrastructure |

**Acceptance gate:** Owner selects storage strategy; architecture approves the approach before implementation.

---

### RISK-04 — `s_print_type` Values Unknown

| Field | Value |
|---|---|
| **Severity** | MEDIUM |
| **Probability** | Certain |
| **Impact** | Cannot implement receipt format selector; "receipt format" dropdown will be missing or guessed |
| **Status** | BLOCKED — owner must supply values |
| **Legacy source** | `co_inf.s_print_type` — char(1), value unknown from schema alone |

**Mitigation:** Owner must identify what values this field takes in the legacy app (e.g., `'1'` = A4, `'2'` = thermal 80mm, `'3'` = thermal 57mm). Until confirmed, store as unconstrained `char(1)` and show a free-text field in the UI.

**Acceptance gate:** Documented mapping of `s_print_type` values to named receipt formats.

---

### RISK-05 — Label Printer Web Compatibility

| Field | Value |
|---|---|
| **Severity** | MEDIUM |
| **Probability** | Medium — depends on actual printer model in use |
| **Impact** | `window.print()` may not work with raw-command ZPL/EPL thermal printers; requires companion agent |
| **Status** | UNRESOLVED — printer model unknown |

**Context:**
- Standard desktop inkjet/laser printers: `window.print()` works fully.
- Thermal label printers with document drivers (e.g., Zebra GK420d in document mode): `window.print()` works for HTML/CSS labels.
- Thermal label printers requiring raw ZPL/EPL commands: browser cannot send raw commands; a local companion agent is required.

**Mitigation:**
- Phase 1: Implement `window.print()` with HTML/CSS barcode labels using JsBarcode.
- If the actual printer requires raw commands, defer to a Phase 2 companion agent.
- Owner must identify the printer model before acceptance.

**Acceptance gate:** Pharmacy owner provides printer make and model; manual print test on real hardware before delivery.

---

### RISK-06 — Concurrent Settings Edit from Multiple Workstations

| Field | Value |
|---|---|
| **Severity** | MEDIUM |
| **Probability** | Low in practice (settings are rarely edited); MEDIUM risk if it occurs without protection |
| **Impact** | Last-write-wins overwrites another user's changes silently |
| **Status** | MITIGATED by design (optimistic concurrency via PostgreSQL `xmin`) |

**Mitigation:**
- All `PUT` endpoints include a `ConcurrencyToken` (xmin value) in the request body.
- Backend returns `409 Conflict` when the token is stale.
- Frontend displays a conflict dialog prompting the user to reload and re-apply changes.

**Acceptance gate:** Integration test verifying that two simultaneous `PUT` requests result in one `200` and one `409`.

---

### RISK-07 — Receipt Template Versioning for Reprints

| Field | Value |
|---|---|
| **Severity** | MEDIUM |
| **Probability** | High — reprints are common in pharmacy operations |
| **Impact** | Reprinting a historical invoice uses the current template, not the template at the time of sale; legally and practically incorrect |
| **Status** | DEFERRED to Sales module |

**Mitigation:**
- The Sales module must snapshot the active receipt template at the time of each transaction.
- System Settings module exposes a `GET /api/system-settings/receipt` endpoint that the Sales module reads and stores.
- This is a cross-module contract documented in `06_BACKEND_FRONTEND_CONTRACTS.md` Section 7.

**Acceptance gate:** Sales module design documents the snapshot mechanism before implementation.

---

### RISK-08 — `no_decimal` and `no_exp` Legacy Semantics

| Field | Value |
|---|---|
| **Severity** | LOW–MEDIUM |
| **Probability** | Medium |
| **Impact** | Wrong interpretation affects all price displays and stock entry validation across the system |
| **Status** | INFERRED — not VERIFIED |

**Legacy source:** `co_inf.no_decimal` (char(1)), `co_inf.no_exp` (char(1)).

**Inferred meaning:**
- `no_decimal = '1'` → suppress decimal part in displayed prices (show integers only).
- `no_exp = '1'` → suppress expiry date column in sales/stock views (or disable expiry validation).

**Risk:** These are inferences. If the actual semantics differ (e.g., `'0'` means suppress, `'1'` means show), every display component that uses `OperationalDisplayConfig` will render incorrectly.

**Mitigation:** Owner must confirm the meaning of `'0'` vs `'1'` for each field before implementation.

**Acceptance gate:** Written confirmation from owner: "In the legacy system, `no_decimal = '1'` means [X] and `no_exp = '1'` means [Y]."

---

### RISK-09 — `auto_unsaved` Unknown

| Field | Value |
|---|---|
| **Severity** | LOW |
| **Probability** | Low (field is NULL in the single `co_inf` row) |
| **Impact** | Unknown — possibly auto-save behavior in POS |
| **Status** | NOT MIGRATING (NULL value, semantics unknown) |

**Decision:** Field is not included in the migration. If owner later identifies this as a required feature, it will be introduced in the Sales/POS module with proper definition.

---

### RISK-10 — `syndicate_id` Unknown Reference

| Field | Value |
|---|---|
| **Severity** | LOW |
| **Probability** | Low |
| **Impact** | Unknown — possibly references a pharmacist union/syndicate registration number |
| **Status** | NOT MIGRATING (no reference table found in legacy schema) |

**Decision:** Field is not included in the migration. If a syndicate registration requirement emerges from regulatory compliance review, it will be added to `pharmacy_profiles` with explicit legal justification.

---

## 2. Unresolved Decisions Requiring Owner Approval

The following decisions **block implementation** and cannot be resolved by the engineering team alone:

| # | Decision | Blocking | Documents |
|---|---|---|---|
| D-01 | `bar_type` values → label format names | RISK-01 | 05, 06 |
| D-02 | `bar_size` values → physical dimensions (mm) | RISK-01 | 05, 06 |
| D-03 | `s_print_type` values → receipt format names | RISK-04 | 05, 06 |
| D-04 | Bootstrap authentication strategy (Option A / B / C) | RISK-02 | 06 |
| D-05 | Logo storage strategy (file system / bytea / object store) | RISK-03 | 05 |
| D-06 | `fax` field — include or exclude from pharmacy profile | 05 | 05 |
| D-07 | `idl` / `ide` semantics — local license number vs syndicate number | 01, 05 | 05 |
| D-08 | `no_decimal` semantics — `'0'` = show decimals or `'1'` = show decimals? | RISK-08 | 05 |
| D-09 | `no_exp` semantics — `'0'` = show expiry or `'1'` = show expiry? | RISK-08 | 05 |
| D-10 | Actual label printer model in use at the pharmacy | RISK-05 | 04 |
| D-11 | `mini_money` semantics — small denomination rounding or minimum cash transaction? | 01, 05 | 05 |

---

## 3. Accepted Decisions (No Further Action Required)

| Decision | Resolution |
|---|---|
| `barcode_temp` migration | NOT MIGRATING — temporary print-job buffer, not settings |
| `Branches` table (0 rows) | NOT IN PHASE 1 — multi-branch deferred |
| `Products.product_print_barcode` | Owned by Products module, not Settings |
| `Products.no_print_name` | Owned by Products module, not Settings |
| Barcode scanner infrastructure | Keyboard wedge HID scanners supported natively via browser keyboard events; no backend service required |
| Receipt printing Phase 1 | `window.print()` + server-rendered HTML/CSS templates |
| Printer raw-command companion agent | DEFERRED to Phase 2; only if actual printer requires ZPL/EPL |
| Printer selection persistence | localStorage per workstation; NOT stored in PostgreSQL |
| Concurrency control | PostgreSQL `xmin` via Npgsql `UseXminAsConcurrencyToken()` |
| Sync watermark columns | NOT MIGRATING — legacy sync infrastructure; irrelevant in PharmaCore |

---

## 4. Test Strategy and Acceptance Criteria

### 4.1 Backend Integration Tests

| Test | Expected Result |
|---|---|
| `GET /api/system-settings/profile` when no profile exists | `404 Not Found` with ProblemDetails |
| `GET /api/system-settings/profile` when profile exists | `200` with correct `PharmacyProfileResponse` |
| `PUT /api/system-settings/profile` with valid body | `200` with updated response |
| `PUT /api/system-settings/profile` with stale concurrency token | `409 Conflict` with ProblemDetails |
| `PUT /api/system-settings/profile` with invalid body | `400 Bad Request` with validation ProblemDetails |
| `GET/PUT` without authentication in Production | `401 Unauthorized` |
| `GET /api/system-settings/receipt` | `200` or `404` depending on initialization state |
| `PUT /api/system-settings/receipt` with valid body | `200` |
| `GET /api/system-settings/barcode` | `200` or `404` |
| `PUT /api/system-settings/barcode` with valid body | `200` |
| `GET /api/system-settings/operational` | `200` or `404` |
| `PUT /api/system-settings/operational` with valid body | `200` |
| Concurrent `PUT` from two requests | First `200`, second `409` |
| PostgreSQL unavailable during request | `503 Service Unavailable` with ProblemDetails |

### 4.2 Frontend Tests

| Test | Tool | Expected Result |
|---|---|---|
| TypeScript compilation of all module files | `tsc --noEmit` | Zero errors |
| ESLint on all module files | `eslint` | Zero warnings or errors |
| `PharmacyProfileForm` renders all fields | Vitest + Testing Library | All Arabic labels visible |
| `ReceiptConfigForm` renders all fields | Vitest + Testing Library | All fields rendered |
| `BarcodeConfigForm` renders preview | Vitest + Testing Library | Barcode renders without error |
| Tab navigation in `SystemSettingsPage` | Playwright | Clicking each tab shows correct form |
| Form submit fires correct API call | Vitest + MSW | Service hook called with correct DTO |
| Conflict error shows user-facing message | Vitest | 409 response triggers conflict dialog |

### 4.3 Migration Tests

| Test | Expected Result |
|---|---|
| Dry-run reconciliation from `co_inf` | All VERIFIED fields map to correct PostgreSQL columns |
| Fresh migration on empty PostgreSQL | All 4 tables created without errors |
| Upgrade migration on existing schema | Additive columns added to `pharmacy_profiles`; no existing data lost |
| Concurrency token in EF Core | `xmin` column mapped and updated on each row write |

### 4.4 Manual Verification

| Test | Evidence Required |
|---|---|
| Receipt prints on actual pharmacy printer | Screenshot or photo of printed receipt |
| Barcode label prints on actual label printer | Photo of printed label with readable barcode |
| Scanner test panel detects USB HID scanner input | Video or recorded session showing barcode auto-detected |
| Settings page renders correctly in RTL layout | Browser screenshot in Arabic locale |
| Settings page works on 1024×768 (pharmacy workstation resolution) | Browser screenshot at 1024×768 |

---

## 5. Implementation Readiness Verdict

> **PARTIALLY READY — CRITICAL DECISIONS REQUIRED**

**Ready to implement (unblocked):**
- Extending `pharmacy_profiles` with `owner_name`, `manager_name`, `xmin` concurrency.
- Creating `receipt_print_configs` table (pending `s_print_type` decision for the enum, but table structure is unblocked).
- Creating `installation_operational_configs` table (pending `no_decimal`/`no_exp` semantics, but columns can be added as `boolean` with INFERRED defaults).
- Backend module scaffold: controller, service, interface, DTOs, errors, DependencyInjection.
- Frontend module scaffold: pages, hooks, services, types.
- Scanner test panel (fully frontend, no blockers).
- Receipt preview using `window.print()`.

**Blocked until owner decisions received:**
- `barcode_label_configs` format/size enum fields (D-01, D-02).
- Receipt format selector dropdown (D-03).
- Logo upload endpoint and storage (D-05).
- Bootstrap write permission in Production (D-04).
- `fax`, `license_number_local`, `license_number_en` columns (D-06, D-07).

**Recommended approach:**
1. Deliver the unblocked foundation: profile, receipt config (without format selector), operational config, scanner, and all scaffolding.
2. Present owner with the D-01 through D-11 decision list.
3. Resume blocked features after owner decisions are recorded in writing.
