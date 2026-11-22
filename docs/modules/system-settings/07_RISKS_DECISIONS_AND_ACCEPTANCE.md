# System Settings — Architectural Risks, Decisions, and Acceptance Criteria

**Status:** Final design review — not yet implemented.
**Preceding documents:** All previous `01` through `06` documents.
**Verdict:** `DESIGN READY FOR BOUNDED IMPLEMENTATION`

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
| **Status** | DEFERRED — raw values are preserved; no UI enum is authorized |
| **Legacy source** | `co_inf.bar_type`, `co_inf.bar_size` — single row with values not decodable from schema alone |

**Mitigation:**
- The isolated restore proves `bar_type='1'` and `bar_size='0'` for the one row, but not their meanings.
- Preserve both raw values in migration evidence. Do not make the user enter a misleading free-text replacement or map them to a guessed symbology/dimension.
- A named target enum is added only after a real source-to-target mapping decision and hardware acceptance evidence.

**Acceptance gate for the optional named-format feature:** a documented source-to-target mapping and an actual printer/scanner test. It is not a blocker for the bounded browser-safe settings design.

---

### RISK-02 — Production Bootstrap Must Not Be Anonymous

| Field | Value |
|---|---|
| **Severity** | HIGH |
| **Probability** | Certain — will occur on every fresh installation |
| **Impact** | First-run settings write remains blocked until the explicit Identity bootstrap creates an authorized operator |
| **Status** | RESOLVED — no anonymous Production HTTP write |

**Context:**
- In Development (`ASPNETCORE_ENVIRONMENT=Development`), authorization is bypassed at the middleware level.
- In Production, every write requires a valid authenticated session.
- The Identity module is implemented with PostgreSQL-backed opaque sessions, HttpOnly cookies, canonical permissions, and explicit first-install bootstrap.
- This creates a chicken-and-egg problem: settings cannot be written without auth; auth requires the system to be initialized.

**Decision:** Empty-table state is never an authorization signal. Production writes remain protected by the existing session and permission contracts; initial setup uses the explicit bootstrap command. Development-only access remains limited to local verification.

**Acceptance gate:** The deployment/bootstrap command and its secret-handling procedure must exist before Production rollout. This is a deployment prerequisite, not a reason to add an anonymous Settings endpoint.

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
| **Status** | DEFERRED — raw value preserved; named format requires evidence |
| **Legacy source** | `co_inf.s_print_type` — char(1), value unknown from schema alone |

**Mitigation:** The isolated row observes `'0'`, but semantics are UNKNOWN. Preserve the raw value and keep the target receipt format unset until a mapping is verified. Never guess A4/thermal meanings from the field name.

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
- Bounded Phase 1 provides HTML/CSS preview and browser print-dialog request only when the actual driver is compatible.
- If the actual printer requires raw commands or reliable silent selection, defer to a separately approved Phase 2 companion agent.
- The printer model and physical output test are required before claiming hardware support.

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
- Sales consumes the approved in-process receipt-template reader; the HTTP endpoint is for frontend/external reads, not internal module calls.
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

**Observed evidence:** The isolated row contains `no_decimal='1'` and `no_exp='1'`.

**Risk:** Semantics are UNKNOWN. Treating either value as a boolean could change price display, expiry handling, or stock behavior incorrectly.

**Mitigation:** Preserve raw values and defer target operational settings until behavior is verified by source evidence or a documented product decision. Do not ask the owner to reconstruct behavior that cannot be recovered from the unavailable executable.

**Acceptance gate for the optional target settings:** a written mapping decision plus module-specific tests; until then the fields remain migration evidence only.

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

## 2. Deferred Decisions Requiring Evidence Before Optional Capabilities

The following decisions gate only the corresponding optional fields, named enums, hardware claims, or deployment capability. They do not justify guessed mappings in the bounded browser-safe scope:

| # | Decision | Blocking | Documents |
|---|---|---|---|
| D-01 | `bar_type` values → label format names | RISK-01 | 05, 06 |
| D-02 | `bar_size` values → physical dimensions (mm) | RISK-01 | 05, 06 |
| D-03 | `s_print_type` values → receipt format names | RISK-04 | 05, 06 |
| D-04 | Production bootstrap command and secret-handling procedure | RISK-02 | 06 |
| D-05 | Logo storage strategy (file system / bytea / object store) | RISK-03 | 05 |
| D-06 | `fax` field — include or exclude from pharmacy profile | 05 | 05 |
| D-07 | `idl` / `ide` semantics — local license number vs syndicate number | 01, 05 | 05 |
| D-08 | `no_decimal` semantics — `'0'` = show decimals or `'1'` = show decimals? | RISK-08 | 05 |
| D-09 | `no_exp` semantics — `'0'` = show expiry or `'1'` = show expiry? | RISK-08 | 05 |
| D-10 | Actual label printer/scanner hardware model for physical acceptance | RISK-05 | 04 |
| D-11 | `mini_money` semantics — small denomination rounding or minimum cash transaction? | 01, 05 | 05 |

---

## 3. Accepted Decisions (No Further Action Required)

| Decision | Resolution |
|---|---|
| `barcode_temp` migration | NOT MIGRATING — temporary print-job buffer, not settings |
| `Branches` table (0 rows) | NOT IN PHASE 1 — multi-branch deferred |
| `Products.product_print_barcode` | Owned by Products module, not Settings |
| `Products.no_print_name` | Owned by Products module, not Settings |
| Barcode scanner infrastructure | Current shared input supports focused text entry plus Enter submission; no scanner identification or universal timing heuristic is promised |
| Receipt printing Phase 1 | Shared isolated print iframe + escaped HTML/CSS templates; the iframe requests `window.print()` and contains only the approved printable document |
| Printer raw-command companion agent | DEFERRED to Phase 2; only if actual printer requires ZPL/EPL |
| Printer selection persistence | Browser-only mode has no actionable printer assignment; a companion capability may define local persistence later |
| Concurrency control | A generated `uint` concurrency property mapped by Npgsql 10.0.2 to PostgreSQL system `xmin`; use supported EF metadata such as `.IsRowVersion()`, never `UseXminAsConcurrencyToken()` |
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
| `GET/PUT` without authentication in Production | `401 Unauthorized`; no empty-table bypass |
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
| Fresh migration on empty PostgreSQL | Only the approved bounded target tables/columns are created without errors |
| Upgrade migration on existing schema | Additive columns added to `pharmacy_profiles`; no existing data lost |
| Concurrency token in EF Core | Provider-backed `uint` maps to system `xmin`; generated migration contains no user-created `xmin` column |

### 4.4 Manual Verification

| Test | Evidence Required |
|---|---|
| Browser receipt flow | Evidence that preview/dialog was requested; actual output is a separate hardware gate |
| Barcode label output | Browser test proves a valid CODE128 demo SVG and isolated print document; photo of a readable physical label remains required for hardware/driver acceptance |
| Scanner test panel | Recorded manual and supported keyboard-wedge Enter-submission tests; no claim of automatic scanner identification |
| Settings page renders correctly in RTL layout | Browser screenshot in Arabic locale |
| Settings page works on 1024×768 (pharmacy workstation resolution) | Browser screenshot at 1024×768 |

---

## 5. Design Review Summary and Implementation Readiness

> **DESIGN READY FOR BOUNDED IMPLEMENTATION**

The following contradictions were corrected in this review:

- Printer discovery, selection, status, silent printing, and browser `localStorage` persistence were removed from the browser-only promise. The design now distinguishes preview/dialog requested, agent-accepted job, and observed physical output.
- Scanner claims now match the actual `BarcodeScanInput`: focused text input, F2 focus, and Enter submission. Timing thresholds, Tab handling, numeric-only validation, and automatic scanner identification are not claimed.
- Legacy evidence now distinguishes SQL NULL from non-null blank values and records the observed `co_inf` categories without decoding their meaning. No owner is asked to invent semantics that cannot be reconstructed from the unavailable executable.
- The anonymous empty-database bootstrap was rejected. Production writes require protected access; initial setup is an out-of-band deployment/bootstrap prerequisite or waits for Identity.
- The obsolete `UseXminAsConcurrencyToken()` recommendation was removed. The verified Npgsql 10.0.2 contract is a generated `uint` concurrency property mapped to PostgreSQL system `xmin`, with no migration-created `xmin` column.
- Cross-module integration now uses narrow in-process reader contracts for backend consumers. The summary HTTP endpoint remains for frontend/external reads and is not used as internal module-to-module HTTP.
- Silent flag conversions, unexplained defaults, and copy-count clamping were removed. Unknown values are preserved or deferred with reconciliation outcomes.

Resolved for the bounded scope: browser-safe receipt preview/print-dialog flow, capability-aware device UX, current scanner input contract, additive target schema direction, protected HTTP writes, provider-backed concurrency, and Sales-owned historical template snapshots.

Deferred gates: actual printer/scanner models and physical acceptance, any companion agent, legacy semantic mapping for `s_print_type`, `bar_type`, `bar_size`, `no_decimal`, `no_exp`, `mini_money`, and `auto_unsaved`, approved logo storage, and the production bootstrap command. These are explicit prerequisites for the corresponding optional capabilities, not hidden assumptions.

**Ready to implement within the bounded scope:**
- Only additive, evidence-preserving profile/configuration work whose fields and defaults have an approved target meaning.
- Protected HTTP contracts and a provider-correct concurrency design.
- Capability-aware Settings shell, browser print preview/dialog request, and scanner test panel matching the existing shared component.
- Migration dry-run/reconciliation tooling that records raw values, source state, transformation, and skipped/rejected reasons.

**Gated before the corresponding capability is implemented:**
- Named barcode label format/symbology and receipt format selectors (D-01, D-02, D-03).
- Logo upload/storage (D-05).
- Production bootstrap command and secret handling (D-04).
- `fax`, `license_number_local`, `license_number_en` target fields (D-06, D-07).
- Operational display settings and minimum amount (D-08, D-09, D-11).
- Physical printer/scanner support and any companion agent (D-10).

**Implementation boundary:** do not build a “complete” Settings module by filling these gates with guessed defaults. Implement only the bounded contracts above, then add each optional capability after its evidence and acceptance gate are recorded.
