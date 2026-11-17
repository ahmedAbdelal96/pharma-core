# System Settings — Implementation Plan

**Status:** Approved for phased implementation — pending owner decisions on blocked items.
**Verdict from `07_RISKS_DECISIONS_AND_ACCEPTANCE.md`:** `PARTIALLY READY — CRITICAL DECISIONS REQUIRED`
**Preceding documents:** All previous `01` through `07` documents.

---

## 1. Prerequisites and Gates

Before writing a single line of implementation code, the following gates must pass:

| Gate | Condition | Owner |
|---|---|---|
| **GATE-1** | Owner reviews and approves all VERIFIED legacy field mappings in `05_DATABASE_AND_MIGRATION_DESIGN.md` | Pharmacy owner |
| **GATE-2** | Owner selects bootstrap authentication strategy (D-04: Option A, B, or C) | Owner + Security Architect |
| **GATE-3** | Logo storage strategy selected (D-05) | Architecture team |
| **GATE-4** | Architecture checks pass on current baseline | Engineering |

> [!IMPORTANT]
> GATE-1 and GATE-2 are hard blockers for Production. Implementation can begin on the unblocked scope (see Phase 1A below) in parallel with owner review.

---

## 2. Phased Implementation Plan

### Phase 1A — Unblocked Foundation (Can Start Immediately)

**Estimated scope:** Backend scaffold + database migration + unblocked settings forms.

#### Step 1: Database Migration

**Owner:** Backend / Infrastructure

1. Add columns to `pharmacy_profiles` (additive, non-breaking):
   - `owner_name varchar(100) nullable`
   - `manager_name varchar(100) nullable`
   - `xmin` concurrency token via Npgsql `UseXminAsConcurrencyToken()`
2. Create `receipt_print_configs` table (without `format` enum until D-03 resolved — use `varchar`).
3. Create `installation_operational_configs` table.
4. Create `barcode_label_configs` table (without `label_format` / `label_size` enums until D-01/D-02 resolved — use `varchar`).
5. Generate and review EF Core migration.
6. Apply to local development PostgreSQL.
7. Verify: `dotnet ef migrations list` shows new migration; `dotnet ef database update` completes without errors.

**Files to create:**
```
backend/src/PharmaCore.Api/Modules/SystemSettings/Entities/
├── PharmacyProfile.cs          (extend existing — add owner_name, manager_name, xmin)
├── ReceiptPrintConfig.cs
├── BarcodeLabelConfig.cs
└── InstallationOperationalConfig.cs

backend/src/PharmaCore.Infrastructure/Database/Configurations/SystemSettings/
├── PharmacyProfileConfiguration.cs   (extend existing)
├── ReceiptPrintConfigConfiguration.cs
├── BarcodeLabelConfigConfiguration.cs
└── InstallationOperationalConfigConfiguration.cs

backend/src/PharmaCore.Infrastructure/Database/Migrations/
└── <timestamp>_AddSystemSettingsConfigTables.cs   (generated)
```

---

#### Step 2: Backend Module Implementation

**Owner:** Backend

1. Extend `PharmacyProfile.cs` entity with new properties.
2. Create `ReceiptPrintConfig.cs`, `BarcodeLabelConfig.cs`, `InstallationOperationalConfig.cs` entities.
3. Create EF Core configurations for all new entities.
4. Create all DTOs in `Modules/SystemSettings/DTOs/`:
   - `PharmacyProfileResponse.cs`
   - `UpdatePharmacyProfileRequest.cs`
   - `ReceiptPrintConfigResponse.cs`
   - `UpdateReceiptPrintConfigRequest.cs`
   - `BarcodeLabelConfigResponse.cs`
   - `UpdateBarcodeLabelConfigRequest.cs`
   - `OperationalConfigResponse.cs`
   - `UpdateOperationalConfigRequest.cs`
5. Create `SystemSettingsErrors.cs` with module-specific error codes.
6. Create `ISystemSettingsService.cs` interface.
7. Implement `SystemSettingsService.cs` with:
   - GET / UPSERT pharmacy profile (with `xmin` concurrency check).
   - GET / UPSERT receipt print config.
   - GET / UPSERT barcode label config.
   - GET / UPSERT operational config.
   - `CancellationToken` propagation on all async calls.
8. Create `SystemSettingsController.cs` (thin — calls service only).
9. Update `DependencyInjection.cs` to register service.
10. Register entities in `PharmaCoreDbContext`.

**Verification:**
```powershell
dotnet build backend/src/PharmaCore.Api/PharmaCore.Api.csproj
dotnet test backend/tests/
```

---

#### Step 3: Backend Integration Tests

**Owner:** Backend / QA

Create test class `SystemSettingsIntegrationTests` covering all acceptance criteria from `07_RISKS_DECISIONS_AND_ACCEPTANCE.md` Section 4.1:

```
backend/tests/PharmaCore.Api.IntegrationTests/
└── Modules/
    └── SystemSettings/
        └── SystemSettingsIntegrationTests.cs
```

All integration tests use a real isolated PostgreSQL instance. No EF Core InMemory or SQLite substitutes.

---

#### Step 4: Frontend Module Scaffold

**Owner:** Frontend

Create the module structure under `frontend/src/modules/system-settings/`:

```
frontend/src/modules/system-settings/
├── components/
│   ├── PharmacyProfileForm.tsx
│   ├── ReceiptConfigForm.tsx
│   ├── BarcodeConfigForm.tsx
│   ├── BarcodePreview.tsx           # JsBarcode-based live preview
│   ├── OperationalConfigForm.tsx
│   └── ScannerTestPanel.tsx         # Frontend only, no API
├── hooks/
│   ├── usePharmacyProfile.ts
│   ├── useReceiptConfig.ts
│   ├── useBarcodeConfig.ts
│   └── useOperationalConfig.ts
├── pages/
│   └── SystemSettingsPage.tsx       # 5-tab page
├── services/
│   └── system-settings.service.ts
├── types/
│   └── system-settings.types.ts
├── routes.tsx
├── navigation.ts
└── index.ts
```

**Rules:**
- All form components use `<FormField>`, `<FormSection>`, `<FormActions>`, `<Input>` from `@/common/components`.
- All Arabic labels use natural Egyptian pharmacy terminology.
- All hooks use TanStack Query (`useQuery` / `useMutation`).
- No direct `fetch()` in components; all API calls via `services/system-settings.service.ts`.
- RTL layout verified on all forms.

---

#### Step 5: Frontend Core Pages and Forms

**Owner:** Frontend

1. Implement `SystemSettingsPage.tsx` with 5 tabs:
   - **الصيدلية** (Pharmacy Profile)
   - **إعدادات الطباعة** (Receipt Printing)
   - **طباعة الباركود** (Barcode Labels)
   - **الأجهزة والوحدات** (Devices — printer selection via localStorage)
   - **اختبار الماسح الضوئي** (Scanner Test — frontend only)
2. Implement `PharmacyProfileForm.tsx` (name_ar, name_en, phone, address, owner_name, manager_name).
3. Implement `ReceiptConfigForm.tsx` (intro text, company name, phone, footer, number of copies, show customer, show employee — without format selector until D-03 resolved).
4. Implement `BarcodeConfigForm.tsx` (bar_name, bar_tel, label_format placeholder, label_size placeholder — format and size as free text until D-01/D-02 resolved).
5. Implement `BarcodePreview.tsx` using JsBarcode (renders a sample barcode label matching current config).
6. Implement `OperationalConfigForm.tsx` (show_decimals, show_expiry, min_cash_denomination).
7. Implement `ScannerTestPanel.tsx` (uses `<BarcodeScanInput>` from common components, displays detected barcode value).
8. Register route `/settings` in `routes.tsx`.
9. Register navigation item in `navigation.ts` and in app-level navigation groups.

**Verification:**
```powershell
npm --prefix frontend run typecheck
npm --prefix frontend run lint
```

---

#### Step 6: Frontend Tests

**Owner:** Frontend / QA

```
frontend/src/modules/system-settings/
└── __tests__/
    ├── PharmacyProfileForm.test.tsx
    ├── ReceiptConfigForm.test.tsx
    ├── BarcodeConfigForm.test.tsx
    ├── OperationalConfigForm.test.tsx
    └── SystemSettingsPage.test.tsx
```

Run:
```powershell
npm --prefix frontend run test
```

---

#### Step 7: Architecture and Quality Checks

After all code is committed:

```powershell
powershell -File scripts/check-architecture.ps1
powershell -File scripts/test-architecture.ps1
python .agents/skills/backend-architect/scripts/audit_backend.py .
python .agents/skills/pharma-frontend-architect/scripts/audit_frontend.py .
npm --prefix frontend run typecheck
npm --prefix frontend run lint
dotnet build backend/src/PharmaCore.Api/PharmaCore.Api.csproj
```

All checks must pass before marking Phase 1A complete.

---

#### Step 8: Manual Verification

| Task | Evidence |
|---|---|
| Open `/settings` in browser, verify RTL layout | Browser screenshot |
| Test all 5 tabs navigate correctly | Manual walkthrough |
| Submit pharmacy profile form with valid data | Backend returns 200; profile displayed |
| Submit pharmacy profile form with stale token | 409 conflict dialog shown |
| Submit form with invalid data | Validation errors shown per field |
| Test scanner panel with physical USB HID scanner | Barcode value detected and displayed |
| Print receipt preview using `window.print()` | Printed page renders correctly |
| Print barcode label using `window.print()` | Label renders with readable barcode |
| Verify 1024×768 layout (pharmacy workstation) | No horizontal scroll; all fields visible |

---

### Phase 1B — Blocked Items (After Owner Decisions)

These features are deferred until owner decisions D-01 through D-11 are received and recorded.

| Feature | Blocking Decision |
|---|---|
| Barcode label format dropdown | D-01 (`bar_type` decode), D-02 (`bar_size` decode) |
| Receipt format selector | D-03 (`s_print_type` decode) |
| Logo upload and display | D-05 (logo storage strategy) |
| `fax` field in profile form | D-06 |
| `license_number_local` / `license_number_en` fields | D-07 |
| Bootstrap write in Production | D-04 |
| Exact `show_decimals` behavior | D-08 |
| Exact `show_expiry` behavior | D-09 |

**Procedure for Phase 1B:**
1. Owner meeting to review and answer D-01 through D-11.
2. Record all answers in a formal decision log (append to `07_RISKS_DECISIONS_AND_ACCEPTANCE.md`).
3. Update `05_DATABASE_AND_MIGRATION_DESIGN.md` with confirmed enum values.
4. Add additive migration for any new enum constraints.
5. Implement deferred frontend fields.
6. Re-run all checks.

---

### Phase 2 — Advanced Device Integration (Conditional)

**Trigger:** Pharmacy owner confirms the label printer requires raw ZPL/EPL commands and `window.print()` is insufficient.

| Feature | Description |
|---|---|
| Local companion agent | Small Windows service or Electron app that receives print jobs from PharmaCore API and sends raw ZPL/EPL to printer |
| Printer discovery API | Agent exposes a local HTTP endpoint listing available printers; PharmaCore reads this list |
| Print job queue | Backend queues print jobs for the companion agent |
| Workstation configuration | Companion agent configured per workstation via settings UI |

**Recommendation:** Do NOT build Phase 2 unless the Phase 1 `window.print()` approach is confirmed insufficient on real hardware. Building it speculatively introduces unnecessary complexity.

---

## 3. Verification Checklist Before Delivery

### Backend

- [ ] All 4 database tables created and migrated.
- [ ] All 8 DTOs implement `DataAnnotations` validation.
- [ ] All endpoints return correct HTTP status codes.
- [ ] All endpoints return `ProblemDetails` on error.
- [ ] `CancellationToken` passed on every async EF Core call.
- [ ] No `DbContext` usage in controllers.
- [ ] No business logic in controllers.
- [ ] `DependencyInjection.cs` registers service with correct lifetime.
- [ ] Integration tests pass against real PostgreSQL.
- [ ] `409 Conflict` test passes.
- [ ] No sensitive data in API responses or logs.

### Frontend

- [ ] `tsc --noEmit` passes with zero errors.
- [ ] `eslint` passes with zero warnings or errors.
- [ ] All form components use only `@/common/components` primitives.
- [ ] No direct `fetch()` in components.
- [ ] No cross-module private imports.
- [ ] All Arabic labels use natural Egyptian pharmacy terminology.
- [ ] RTL layout correct on all forms.
- [ ] All TanStack Query hooks handle loading, error, and empty states.
- [ ] Vitest tests pass.

### Manual

- [ ] Receipt prints on actual pharmacy printer.
- [ ] Barcode label prints (or confirmed pending Phase 2).
- [ ] USB HID scanner detected in scanner test panel.
- [ ] 1024×768 layout confirmed.
- [ ] Conflict dialog confirmed in manual test.

---

## 4. Dependency Map

```
Phase 1A (unblocked)
├── Step 1: DB Migration          → no dependencies
├── Step 2: Backend               → Step 1
├── Step 3: Backend Tests         → Step 2
├── Step 4: Frontend Scaffold     → Step 2 (types from DTOs)
├── Step 5: Frontend Forms        → Step 4
├── Step 6: Frontend Tests        → Step 5
└── Step 7: Architecture Checks   → Steps 2–6

Phase 1B (blocked on owner)
└── All items                     → Phase 1A complete + owner decisions

Phase 2 (conditional)
└── Companion agent               → Phase 1A complete + printer test result
```

---

## 5. Estimated Effort (Reference Only)

| Phase | Scope | Estimated Engineering Days |
|---|---|---|
| 1A — Backend | Migration + entities + service + controller + tests | 3–4 days |
| 1A — Frontend | Scaffold + 5 forms + hooks + tests | 3–4 days |
| 1A — Manual QA | Printer tests + verification report | 1 day |
| 1B — Blocked features | After owner decisions; scope TBD | 1–2 days |
| 2 — Companion agent | Only if required | 5–10 days |

> [!NOTE]
> Estimates assume a single developer. Parallel frontend/backend work reduces total calendar time.

---

## 6. Final Status

| Document | Status |
|---|---|
| `01_LEGACY_DISCOVERY.md` | ✅ COMPLETE |
| `02_PRODUCT_REQUIREMENTS.md` | ✅ COMPLETE |
| `03_UX_AND_INFORMATION_ARCHITECTURE.md` | ✅ COMPLETE |
| `04_PRINTING_AND_DEVICE_ARCHITECTURE.md` | ✅ COMPLETE |
| `05_DATABASE_AND_MIGRATION_DESIGN.md` | ✅ COMPLETE |
| `06_BACKEND_FRONTEND_CONTRACTS.md` | ✅ COMPLETE |
| `07_RISKS_DECISIONS_AND_ACCEPTANCE.md` | ✅ COMPLETE |
| `08_IMPLEMENTATION_PLAN.md` | ✅ COMPLETE |

**Overall Verdict:** `PARTIALLY READY — CRITICAL DECISIONS REQUIRED`

Phase 1A implementation can begin immediately on the unblocked scope.
Phase 1B and Phase 2 are gated on owner decisions listed in `07_RISKS_DECISIONS_AND_ACCEPTANCE.md`.
