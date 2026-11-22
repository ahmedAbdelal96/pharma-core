# System Settings — Implementation Plan

**Status:** Bounded implementation plan — no System Settings code is authorized by this document alone.
**Verdict from `07_RISKS_DECISIONS_AND_ACCEPTANCE.md`:** `DESIGN READY FOR BOUNDED IMPLEMENTATION`
**Preceding documents:** All previous `01` through `07` documents.

**Delivery note:** Phase 1A browser-safe profile, receipt, barcode-label, device-guidance, and scanner-test contracts are implemented. The correction pass verified the slice against an isolated PostgreSQL 18 cluster (fresh migrations and 21 integration tests) and a real Chromium→API→PostgreSQL Settings acceptance flow. Browser print remains a dialog request only; physical printer, scanner, and legacy-format compatibility remain separate evidence gates.

---

## 1. Prerequisites and Gates

Before writing a single line of implementation code, the following gates must pass:

| Gate | Condition | Owner |
|---|---|---|
| **GATE-1** | Every implemented field has a source classification, target decision, and reconciliation rule; raw unknowns are preserved | Engineering + migration review |
| **GATE-2** | Production writes have Identity/protected access or an approved out-of-band bootstrap command; no anonymous empty-table bypass | Security + deployment |
| **GATE-3** | Optional logo, named format, operational-flag, and hardware capabilities have their own evidence/acceptance decision | Product + architecture |
| **GATE-4** | Architecture, backend, frontend, and relevant PostgreSQL verification checks pass | Engineering |

> [!IMPORTANT]
> GATE-1 and GATE-2 are hard blockers for Production. Only the bounded, browser-safe scope may proceed before the optional capability gates are satisfied.

---

## 2. Phased Implementation Plan

### Phase 1A — Bounded Browser-Safe Foundation

**Estimated scope:** Backend scaffold + database migration + unblocked settings forms.

#### Step 1: Database Migration

**Owner:** Backend / Infrastructure

1. Add only approved, evidence-preserving profile/configuration columns through additive migrations.
2. For mutable entities, use a `uint` concurrency property with supported EF Core metadata such as `.IsRowVersion()`; verify Npgsql 10.0.2 maps it to system `xmin` and the migration does not create an `xmin` column.
3. Create only configuration tables whose fields have approved target semantics. Keep unknown legacy values in a reconciliation/staging record rather than using guessed booleans/enums.
4. Generate and review EF Core migration.
5. Apply to local development PostgreSQL.
6. Verify: `dotnet ef migrations list` shows new migration; `dotnet ef database update` completes without errors.

**Files to create:**
```
backend/src/PharmaCore.Api/Modules/SystemSettings/Entities/
├── PharmacyProfile.cs          (extend existing only for approved fields and provider-backed concurrency)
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
3. Create EF Core configurations only for approved entities and fields.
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
    - GET / UPDATE pharmacy profile (with provider-backed concurrency check; reads do not silently create rows).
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

1. Implement `SystemSettingsPage.tsx` with one route-aware Settings shell and nested tabs:
   - **الصيدلية** (Pharmacy Profile)
   - **إعدادات الطباعة** (Receipt Printing)
   - **طباعة الباركود** (Barcode Labels)
   - **الأجهزة والطباعة** (Devices — browser print guidance; no fake printer list/status)
   - **اختبار قارئ الباركود** (Scanner Test — frontend only, Enter-submission contract)
2. Implement `PharmacyProfileForm.tsx` (name_ar, name_en, phone, address, owner_name, manager_name).
3. Implement `ReceiptConfigForm.tsx` (intro text, company name, phone, footer, number of copies, show customer, show employee — without format selector until D-03 resolved).
4. Implement `BarcodeConfigForm.tsx` only for approved target fields; do not expose raw legacy codes as misleading free-text settings.
5. Implement `BarcodePreview.tsx` using JsBarcode (renders a sample barcode label matching current config).
6. Implement operational settings only after `no_decimal`, `no_exp`, and `mini_money` have verified target semantics.
7. Implement `ScannerTestPanel.tsx` (uses `<BarcodeScanInput>` from common components, displays submitted raw value and character count).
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
| Test scanner panel with manual input and supported Enter-suffix keyboard wedge | Raw submitted value and character count displayed; no scanner-identification claim |
| Request receipt preview/print | The same receipt markup is sent to an isolated print iframe; browser print flow is requested; physical output is a separate hardware gate |
| Request barcode label preview/print | CODE128 demo label renders and the same markup is sent to an isolated print iframe; readable physical output requires actual device acceptance |
| Verify 1024×768 layout (pharmacy workstation) | No horizontal scroll; all fields visible |

---

### Phase 1B — Evidence-Gated Optional Capabilities

These features are deferred until their specific source evidence, target decision, and acceptance gate are recorded. Do not create placeholders that behave as if the decision already exists.

| Feature | Blocking Decision |
|---|---|
| Barcode label format dropdown | D-01 (`bar_type` mapping), D-02 (`bar_size` mapping), hardware test |
| Receipt format selector | D-03 (`s_print_type` decode) |
| Logo upload and display | D-05 (logo storage strategy) |
| `fax` field in profile form | D-06 |
| `license_number_local` / `license_number_en` fields | D-07 |
| Production bootstrap command/write path | D-04; protected deployment procedure or Identity |
| Exact `show_decimals` behavior | D-08 |
| Exact `show_expiry` behavior | D-09 |

**Procedure for Phase 1B:**
1. Capture the relevant evidence and decision in the decision log.
2. Update `05_DATABASE_AND_MIGRATION_DESIGN.md` with source-to-target mappings and reconciliation rules.
3. Add additive migration/constraints only after the target meaning is approved.
4. Implement the corresponding frontend/backend capability and tests.
5. Re-run all checks, including real PostgreSQL and hardware tests where applicable.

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

- [ ] Only the approved bounded target tables/columns are created and migrated.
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

- [ ] Browser receipt flow requests the print dialog from an isolated receipt-only document; actual output accepted only on verified hardware.
- [ ] Barcode label physical output accepted only on verified hardware/driver or approved agent.
- [ ] Supported keyboard-wedge Enter submission displays the raw value; no automatic device detection claim.
- [ ] 1024×768 layout confirmed.
- [ ] Conflict dialog confirmed in manual test.

---

## 4. Dependency Map

```
Phase 1A (bounded)
├── Step 1: DB Migration          → no dependencies
├── Step 2: Backend               → Step 1
├── Step 3: Backend Tests         → Step 2
├── Step 4: Frontend Scaffold     → Step 2 (types from DTOs)
├── Step 5: Frontend Forms        → Step 4
├── Step 6: Frontend Tests        → Step 5
└── Step 7: Architecture Checks   → Steps 2–6

Phase 1B (evidence-gated)
└── Optional capabilities        → bounded scope + capability-specific evidence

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
| 1B — Evidence-gated features | After capability evidence; scope TBD | 1–2 days |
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

**Overall Verdict:** `DESIGN READY FOR BOUNDED IMPLEMENTATION`

The bounded browser-safe scope can be implemented after its normal approval and verification gates. Named legacy mappings, production bootstrap, physical printer/scanner support, and any companion agent remain explicitly gated by evidence; none may be filled with guessed defaults.
