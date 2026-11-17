# System Settings — Product Requirements

**Status:** Discovery — requires owner review before implementation.  
**Preceding document:** `01_LEGACY_DISCOVERY.md`

---

## 1. Business Goals

System Settings is the administrative foundation that must be fully configured before any pharmacy transaction module can operate reliably. Its business goals are:

1. **Establish pharmacy identity** — The name, contact, and license information that appears on every printed receipt and label.
2. **Configure receipt printing** — Header, footer, copy count, and display toggles so every printed receipt is legally identifiable and operationally correct.
3. **Configure barcode labels** — What appears on a label (name, phone, barcode, expiry, price) and what label format/dimensions to use.
4. **Associate printers with this workstation** — Selecting a receipt printer and a label printer so each workstation uses the correct device.
5. **Validate scanner input** — Confirming that the barcode scanner connected to this workstation sends clean input before daily operations begin.
6. **Control operational display rules** — Whether decimal places are shown, whether expiry dates are required, copy count per transaction.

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
6. Select receipt printer from available Windows printers list.
7. Select barcode label printer from available Windows printers list.
8. Print a test receipt.
9. Print a test barcode label.
10. Test barcode scanner input.
11. Confirm setup complete and system is ready.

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
| FR-02-06 | Configure number of copies per transaction (integer, 1–5, default 1) | Must |
| FR-02-07 | Toggle whether customer name prints on receipt (boolean, default on) | Should |
| FR-02-08 | Toggle whether cashier/employee name prints on receipt (boolean, default on) | Should |
| FR-02-09 | Configure receipt printer type/paper format (pending `s_print_type` decode — owner required) | Should |
| FR-02-10 | Trigger a test receipt print for verification | Must |

### FR-03: Barcode Label Configuration

| ID | Requirement | Priority |
|---|---|---|
| FR-03-01 | Store pharmacy name to print on labels (optional, may differ from profile name) | Should |
| FR-03-02 | Store phone to print on labels (optional) | Should |
| FR-03-03 | Toggle whether pharmacy name appears on label (boolean, default on) | Should |
| FR-03-04 | Toggle whether phone appears on label (boolean, default on) | Should |
| FR-03-05 | Select barcode label type/size (enum — pending owner confirmation of `bar_type`/`bar_size` values) | Must |
| FR-03-06 | Configure which product fields appear on label: name, expiry, price (per-field toggles) | Should |
| FR-03-07 | Preview a sample barcode label before saving | Must |
| FR-03-08 | Trigger a test label print | Must |

### FR-04: Printer Configuration (Workstation-Level)

| ID | Requirement | Priority |
|---|---|---|
| FR-04-01 | Select receipt printer from Windows-installed printers list (workstation-specific) | Must |
| FR-04-02 | Select barcode label printer from Windows-installed printers list (workstation-specific) | Must |
| FR-04-03 | Test print to confirm selected printer is reachable | Must |
| FR-04-04 | Display printer status (ready/unavailable) | Should |
| FR-04-05 | Provide guidance when no compatible printer is found | Should |

### FR-05: Barcode Scanner Setup

| ID | Requirement | Priority |
|---|---|---|
| FR-05-01 | Provide a test input field for scanner verification | Must |
| FR-05-02 | Confirm scanner is sending complete barcode values | Must |
| FR-05-03 | Warn if scanner appears to send malformed or truncated input | Should |
| FR-05-04 | Display decoded barcode value with character count | Should |

### FR-06: Operational Display Settings

| ID | Requirement | Priority |
|---|---|---|
| FR-06-01 | Toggle whether decimal places are shown in prices (default: show) | Should |
| FR-06-02 | Toggle whether expiry dates are required/displayed (default: show) — pending `no_exp` semantics confirmation | Could |
| FR-06-03 | Minimum transaction amount (pending `mini_money` semantics confirmation) | Could |

---

## 4. Non-Functional Requirements

| ID | Requirement |
|---|---|
| NFR-01 | Settings save operations must be atomic; partial saves must not corrupt existing configuration |
| NFR-02 | The `pharmacy_profiles` table must have optimistic concurrency protection |
| NFR-03 | Settings changes must be audited (who changed what and when) |
| NFR-04 | Receipt and label templates must be versioned so a reprint always uses the template active at transaction time |
| NFR-05 | Printer selection is workstation-local — not persisted in PostgreSQL by default |
| NFR-06 | Settings API must require authorization (not anonymous in Production) |
| NFR-07 | The module must be operable without Users & Permissions being implemented yet (bootstrap access strategy required — see Section 7) |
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
| Printer selection is workstation-local and survives page refresh | Browser localStorage/sessionStorage verification |
| Scanner test field correctly displays scanned input | Manual scan test with known barcode |
| Settings require authorization in Production environment | Integration test: anonymous request returns 401 |
| Concurrent edit from two tabs results in a 409 conflict, not data loss | Integration test: second save with stale token fails gracefully |
| Legacy `co_inf` VERIFIED fields migrate without silent data loss | Migration dry-run with reconciliation report |

---

## 7. Bootstrap Access Strategy (Critical Unresolved Dependency)

System Settings must be configurable before Users & Permissions is implemented.

**Problem:** In Production, the `ProtectedApi` policy requires JWT authentication. But with no users or roles configured, no JWT can be issued.

**Proposed safe bootstrap strategy (requires owner approval):**
- During initial installation (detected by `pharmacy_profiles` being empty), allow a one-time unauthenticated Settings write to establish the pharmacy profile.
- After profile creation, all Settings writes require authentication.
- This "first-run" state must be clearly communicated in the UI with a warning banner.
- The bootstrap window must NOT expose or modify user accounts, permissions, or sensitive configuration.

**Alternative:** Provide a CLI or migration-script mechanism for the initial profile record, completely bypassing the API for the initial seed. This is safer but requires a supported admin toolchain.

**Decision required from:** Product owner and security architect before implementation begins.

---

## 8. Settings Not Ready for Implementation (Owner Approval Required)

| Setting | Blocking question |
|---|---|
| `bar_type` values | What do `'0'`, `'1'`, etc. mean in the legacy app? What barcode symbologies are used? |
| `bar_size` values | What do `'0'`, `'1'`, etc. represent in physical label dimensions? |
| `s_print_type` values | Is `'0'` thermal/narrow and `'1'` A4? Or another distinction? |
| `mini_money` behavior | Is this enforced by the system or just a display setting? |
| `auto_unsaved` | What does this control? |
| `syndicate_id` | What pharmacy syndicate catalog does this reference? |
| Logo storage | File system, object storage, or PostgreSQL bytea? |
| `no_exp` behavior | Does this affect product entry, receipt printing, or stock calculations? |
