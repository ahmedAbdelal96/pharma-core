# System Settings — Product Requirements

**Status:** Discovery — requires owner review before implementation.  
**Preceding document:** `01_LEGACY_DISCOVERY.md`

---

## 1. Business Goals

System Settings is the administrative foundation that must be fully configured before any pharmacy transaction module can operate reliably. Its business goals are:

1. **Establish pharmacy identity** — The name, contact, and license information that appears on every printed receipt and label.
2. **Configure receipt printing** — Header, footer, copy count, and display toggles so every printed receipt is legally identifiable and operationally correct.
3. **Configure barcode labels** — What appears on a label (name, phone, barcode, expiry, price) and what label format/dimensions to use.
4. **Support workstation printing** — Provide a browser-safe print-preview/dialog workflow. Native printer enumeration, silent selection, and physical readiness are not available to the browser and are conditional on a separately approved companion agent.
5. **Validate scanner input** — Confirming that the barcode scanner connected to this workstation sends clean input before daily operations begin.
6. **Control approved operational display rules** — Only settings whose legacy meaning is verified may be migrated as authoritative behavior; opaque legacy flags remain preserved evidence until decoded.

System Settings does NOT:
- Own sales logic, pricing, or stock calculations.
- Own user accounts, roles, or permissions (future Identity module).
- Own employee HR data (future Employees module).
- Own product definitions (future Products module).
- Perform financial reconciliation or cash management.

---

## 2. User Workflows

### 2.1 Initial Pharmacy Setup (First Run)

**Actor:** Pharmacy owner or technician  
**Trigger:** First launch of PharmaCore after installation  
**Goal:** System is ready to process transactions

Steps:
1. Enter Arabic pharmacy name, English name (optional), owner name, manager name, telephone, address.
2. Enter license numbers (optional, for receipt display).
3. Upload pharmacy logo (optional, for receipts/labels).
4. Configure receipt: header text, footer text, whether to show customer/employee names, copy count.
5. Configure barcode label: pharmacy name and phone to display on labels, what fields to include.
6. Review the browser print-preview instructions; no browser printer list or silent device status is promised.
7. Request a test receipt print through the browser dialog and record only that the dialog was requested.
8. Preview a test barcode label. A physical label test is a hardware acceptance gate, not a browser-only success.
9. Test barcode input with the supported keyboard-wedge contract.
10. Confirm the configuration is saved and note any deferred hardware gates.

### 2.2 Change Receipt Header or Footer

**Actor:** Pharmacy owner  
**Goal:** Update the message printed on all future receipts  
Steps: Navigate to إعدادات الطباعة → تعديل رأس الفاتورة → حفظ. Changes apply to future prints immediately.

### 2.3 Change Number of Copies

**Actor:** Pharmacy manager  
**Goal:** Print 2 copies for specific customers or auditing  
Steps: Navigate to إعدادات الطباعة → عدد النسخ → حفظ.

### 2.4 Change Barcode Label Format

**Actor:** Technician or owner  
**Goal:** Adjust label dimensions or toggle fields (e.g., show/hide expiry)  
Steps: Navigate to إعدادات الباركود → اختيار حجم الليبل → معاينة → حفظ.

### 2.5 Change Assigned Printer

**Actor:** Technician  
**Trigger:** Printer replacement or malfunction  
Steps: Navigate to الطابعات والأجهزة → اختيار طابعة الفواتير / طابعة الليبلات → طباعة تجريبية → حفظ.

### 2.6 Reprint an Invoice

**Actor:** Cashier  
**Trigger:** Customer requests another copy; initial print failed  
Steps: (Owned by future Sales module, not Settings.) Settings provides the template; Sales provides the reprint action.

### 2.7 Test Barcode Scanner

**Actor:** Technician or cashier  
**Trigger:** New scanner connected; suspected layout issue  
Steps: Navigate to اختبار قارئ الباركود → scan a test item → verify displayed value is complete and correct.

---

## 3. Functional Requirements

### FR-01: Pharmacy Profile

| ID | Requirement | Priority |
|---|---|---|
| FR-01-01 | Store Arabic pharmacy name (required, max 100 chars) | Must |
| FR-01-02 | Store English pharmacy name (optional, max 100 chars) | Should |
| FR-01-03 | Store owner name (optional, max 100 chars) | Should |
| FR-01-04 | Store manager name (optional, max 100 chars) | Should |
| FR-01-05 | Store primary telephone (optional, max 30 chars) | Must |
| FR-01-06 | Store address (optional, max 250 chars) | Should |
| FR-01-07 | Store Arabic license number (optional, max 50 chars) — pending owner confirmation of `idl` meaning | Should |
| FR-01-08 | Store English license number (optional, max 50 chars) — pending owner confirmation of `ide` meaning | Could |
| FR-01-09 | Store fax number (optional, max 20 chars) — pending owner decision on relevance | Could |
| FR-01-10 | Support pharmacy logo upload (pending approved file storage strategy) | Could |
| FR-01-11 | Persist legacy `co_inf.id=1` identity in migration reconciliation record | Must |

### FR-02: Receipt Printing Configuration

| ID | Requirement | Priority |
|---|---|---|
| FR-02-01 | Store receipt header text (optional, max 200 chars) | Must |
| FR-02-02 | Store receipt footer/closing text (optional, max 200 chars) | Must |
| FR-02-03 | Store pharmacy display name on receipt (may differ from profile name, max 100 chars) | Should |
| FR-02-04 | Store phone number on receipt (may differ from profile phone, max 50 chars) | Should |
| FR-02-05 | Store license number on receipt — Arabic and English (optional) | Could |
| FR-02-06 | Configure number of copies per transaction (integer, 1–5, with an explicit target default) | Must |
| FR-02-07 | Toggle whether customer name prints on receipt (boolean; target default requires an explicit product decision) | Should |
| FR-02-08 | Toggle whether cashier/employee name prints on receipt (boolean; target default requires an explicit product decision) | Should |
| FR-02-09 | Preserve legacy `s_print_type` raw value and expose a named paper format only after mapping evidence exists | Should |
| FR-02-10 | Request a browser print preview/dialog for a test receipt; do not claim printer delivery in browser-only mode | Must |

### FR-03: Barcode Label Configuration

| ID | Requirement | Priority |
|---|---|---|
| FR-03-01 | Store pharmacy name to print on labels (optional, may differ from profile name) | Should |
| FR-03-02 | Store phone to print on labels (optional) | Should |
| FR-03-03 | Toggle whether pharmacy name appears on label (boolean; target default requires an explicit product decision) | Should |
| FR-03-04 | Toggle whether phone appears on label (boolean; target default requires an explicit product decision) | Should |
| FR-03-05 | Select barcode label type/size only from an approved target enum; until then keep the legacy raw values out of the user-facing selector | Must |
| FR-03-06 | Configure which product fields appear on label: name, expiry, price (per-field toggles) | Should |
| FR-03-07 | Preview a sample barcode label before saving | Must |
| FR-03-08 | Request a browser label preview/print dialog; direct label-device printing is conditional on hardware and agent verification | Must |

### FR-04: Printer Configuration (Workstation-Level)

| ID | Requirement | Priority |
|---|---|---|
| FR-04-01 | Explain browser print-dialog selection for the current workstation | Must |
| FR-04-02 | Do not expose a Windows-installed-printer list without a verified companion-agent capability | Must |
| FR-04-03 | Report only that a print preview/dialog was requested in browser-only mode | Must |
| FR-04-04 | Display physical printer status only when an approved agent can observe it | Should |
| FR-04-05 | Provide guidance when the browser dialog or actual device test cannot complete | Should |

### FR-05: Barcode Scanner Setup

| ID | Requirement | Priority |
|---|---|---|
| FR-05-01 | Provide a test input field for scanner verification | Must |
| FR-05-02 | Show the complete submitted value when a supported scanner sends characters followed by Enter | Must |
| FR-05-03 | Warn only about empty input, focus loss, or an explicitly configured terminator; do not infer validity from numeric-only heuristics | Should |
| FR-05-04 | Display the raw submitted value and character count without claiming scanner identification or barcode validity | Should |

### FR-06: Operational Display Settings

| ID | Requirement | Priority |
|---|---|---|
| FR-06-01 | Add a decimal-display setting only after the legacy `no_decimal` meaning is verified | Should |
| FR-06-02 | Add an expiry-display/requirement setting only after the legacy `no_exp` meaning is verified | Could |
| FR-06-03 | Do not create a minimum-transaction setting from `mini_money` until its operational meaning is verified | Could |

---

## 4. Non-Functional Requirements

| ID | Requirement |
|---|---|
| NFR-01 | Settings save operations must be atomic; partial saves must not corrupt existing configuration |
| NFR-02 | The `pharmacy_profiles` table must have optimistic concurrency protection |
| NFR-03 | Settings changes must be audited (who changed what and when) |
| NFR-04 | Receipt and label templates must be versioned so a reprint always uses the template active at transaction time |
| NFR-05 | Browser-only printing has no actionable persisted printer selection; workstation preferences may be persisted only by a verified local capability |
| NFR-06 | Settings API must require authorization (not anonymous in Production) |
| NFR-07 | Production writes must not rely on an anonymous empty-database check; use an out-of-band deployment/bootstrap prerequisite or wait for Identity |
| NFR-08 | Logo upload must not store binary images in PostgreSQL; a file-storage decision is required |
| NFR-09 | Arabic text fields must be validated for proper character input and length in both backend and frontend |
| NFR-10 | All monetary values must use `numeric` with explicit precision and scale; never `float` |

---

## 5. Explicit Scope Exclusions

The following are explicitly OUT OF SCOPE for this module:

| Excluded Feature | Reason |
|---|---|
| User accounts and authentication | Future Identity module |
| Role and permission assignment | Future Identity module |
| Employee HR profiles | Future Employees module |
| Product catalog | Future Products module |
| Inventory and stock management | Future Inventory module |
| Sales, purchases, returns | Future Sales/Purchases modules |
| Multi-branch configuration | No branch rows in backup; feature not approved for Phase 1 |
| Egyptian fiscal/tax integration | No validated requirement; not found in legacy schema |
| VAT/tax invoice fields | No validated requirement |
| Cloud synchronization | Legacy sync watermarks are not PharmaCore architecture |
| Payment gateway | Not a settings concern |
| SMS or email notifications | Not verified in legacy |
| Backup configuration | `Run_Backup` table exists but scope is undefined |

---

## 6. Acceptance Criteria

| Criterion | Test approach |
|---|---|
| Pharmacy profile saves correctly and displays on receipt template | Integration test: POST profile, verify GET returns same values |
| Receipt test print shows correct header, footer, name, phone | Manual print test on real printer |
| Barcode label preview shows configured fields | UI screenshot + manual label print test |
| Browser print guidance is workstation-local | Verify the print-dialog flow; do not claim a persisted printer assignment in browser-only mode |
| Scanner test field correctly displays scanned input | Manual scan test with known barcode |
| Settings require authorization in Production environment | Integration test: anonymous request returns 401 |
| Concurrent edit from two tabs results in a 409 conflict, not data loss | Integration test: second save with stale token fails gracefully |
| Legacy `co_inf` VERIFIED fields migrate without silent data loss | Migration dry-run with reconciliation report |

---

## 7. Bootstrap Access Strategy (Security Decision)

System Settings must be configurable before Users & Permissions is implemented.

**Problem:** In Production, System Settings requires an authenticated operator session. The explicit Identity bootstrap must create that operator before settings writes are available.

**Mandatory rule:** never authorize an HTTP write because `pharmacy_profiles` is empty. An empty table is state, not proof of operator identity.

For a fresh Production installation, initial configuration must be performed by a future documented local deployment/bootstrap command using local OS/deployment administrator access and explicit secret/configuration handling, or remain unavailable until Identity is delivered. No anonymous Production endpoint is part of this design. Development may use the repository's existing Development-only access for local verification.

---

## 8. Settings Requiring Evidence Before Implementation

| Setting | Blocking question |
|---|---|
| `bar_type` values | Preserve the observed raw value and require source-to-target/hardware evidence before naming a symbology. Do not ask for a guess from an unavailable executable. |
| `bar_size` values | Preserve the observed raw value and require actual label-dimension evidence before naming a size. |
| `s_print_type` values | Preserve the observed raw value; require evidence before naming a receipt format. |
| `mini_money` behavior | Do not create a setting until its enforcement meaning is verified. |
| `auto_unsaved` | Remains unmapped because its purpose is UNKNOWN and the source value is NULL. |
| `syndicate_id` | Remains unmapped because no reference catalog was found; legal/product evidence would be required. |
| Logo storage | File system, object storage, or PostgreSQL bytea? |
| `no_exp` behavior | Preserve the raw value; a target behavior requires verified source evidence and an owning-module decision. |
