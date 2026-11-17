# System Settings — Backend and Frontend Contracts

**Status:** Proposed API design — not yet implemented.  
**Preceding documents:** `02_PRODUCT_REQUIREMENTS.md`, `05_DATABASE_AND_MIGRATION_DESIGN.md`

---

## 1. Backend Module Structure

Under the approved blueprint:

```
backend/src/PharmaCore.Api/Modules/SystemSettings/
├── Controllers/
│   └── SystemSettingsController.cs
├── Services/
│   └── SystemSettingsService.cs
├── Interfaces/
│   └── ISystemSettingsService.cs
├── DTOs/
│   ├── PharmacyProfileResponse.cs
│   ├── UpdatePharmacyProfileRequest.cs
│   ├── ReceiptPrintConfigResponse.cs
│   ├── UpdateReceiptPrintConfigRequest.cs
│   ├── BarcodeLabelConfigResponse.cs
│   ├── UpdateBarcodeLabelConfigRequest.cs
│   ├── OperationalConfigResponse.cs
│   └── UpdateOperationalConfigRequest.cs
├── Entities/
│   ├── PharmacyProfile.cs          (extends existing)
│   ├── ReceiptPrintConfig.cs
│   ├── BarcodeLabelConfig.cs
│   └── InstallationOperationalConfig.cs
├── Errors/
│   └── SystemSettingsErrors.cs
├── DependencyInjection.cs
└── README.md
```

The existing `SystemSettings/Entities/PharmacyProfile.cs` and `SystemSettings/DependencyInjection.cs` stubs exist and must be extended, not replaced.

---

## 2. Proposed API Endpoints

All routes under `[Route("api/[controller]")]` → `/api/system-settings/`  
All routes require authorization (see Section 4 — bootstrap strategy).

### 2.1 Pharmacy Profile

| Method | Route | Description | Response |
|---|---|---|---|
| `GET` | `/api/system-settings/profile` | Get current pharmacy profile | `200 PharmacyProfileResponse` / `404` if not initialized |
| `PUT` | `/api/system-settings/profile` | Create or update pharmacy profile | `200 PharmacyProfileResponse` / `400 ProblemDetails` / `409 conflict` |

#### `PharmacyProfileResponse`

```csharp
public sealed record PharmacyProfileResponse(
    Guid Id,
    string NameAr,
    string? NameEn,
    string? OwnerName,
    string? ManagerName,
    string? Phone,
    string? Fax,                   // null until column added
    string? Address,
    string? LicenseNumberLocal,    // null until column added
    string? LicenseNumberEn,       // null until column added
    string? LogoStorageKey,        // null until storage strategy approved
    DateTimeOffset UpdatedAtUtc,
    string? ConcurrencyToken       // xmin as string for optimistic concurrency
);
```

#### `UpdatePharmacyProfileRequest`

```csharp
public sealed record UpdatePharmacyProfileRequest(
    [Required, MaxLength(100)] string NameAr,
    [MaxLength(100)] string? NameEn,
    [MaxLength(100)] string? OwnerName,
    [MaxLength(100)] string? ManagerName,
    [MaxLength(30)] string? Phone,
    [MaxLength(20)] string? Fax,
    [MaxLength(250)] string? Address,
    [MaxLength(50)] string? LicenseNumberLocal,
    [MaxLength(50)] string? LicenseNumberEn,
    string? ConcurrencyToken    // must match current xmin; 409 if stale
);
```

---

### 2.2 Receipt Print Configuration

| Method | Route | Description | Response |
|---|---|---|---|
| `GET` | `/api/system-settings/receipt-print` | Get receipt print config | `200 ReceiptPrintConfigResponse` / `404` |
| `PUT` | `/api/system-settings/receipt-print` | Create or update config | `200` / `400` / `409` |

#### `ReceiptPrintConfigResponse`

```csharp
public sealed record ReceiptPrintConfigResponse(
    Guid Id,
    string? ReceiptPharmacyName,
    string? ReceiptPharmacyPhone,
    string? ReceiptHeader,
    string? ReceiptFooter,
    string? ReceiptLicenseAr,
    string? ReceiptLicenseEn,
    int CopiesPerTransaction,
    bool PrintCustomerName,
    bool PrintCashierName,
    string ReceiptFormat,          // "thermal_80mm" | "thermal_58mm" | "a4"
    DateTimeOffset UpdatedAtUtc,
    string? ConcurrencyToken
);
```

---

### 2.3 Barcode Label Configuration

| Method | Route | Description | Response |
|---|---|---|---|
| `GET` | `/api/system-settings/barcode-label` | Get label config | `200 BarcodeLabelConfigResponse` / `404` |
| `PUT` | `/api/system-settings/barcode-label` | Create or update config | `200` / `400` / `409` |

#### `BarcodeLabelConfigResponse`

```csharp
public sealed record BarcodeLabelConfigResponse(
    Guid Id,
    string? LabelPharmacyName,
    string? LabelPharmacyPhone,
    bool ShowPharmacyName,
    bool ShowPharmacyPhone,
    bool ShowProductName,
    bool ShowExpiry,
    bool ShowPrice,
    string LabelSize,              // "50x30mm" | "70x40mm" | "100x50mm" | "unknown"
    string BarcodeSymbology,       // "code128" | "ean13" | "code39" | "unknown"
    DateTimeOffset UpdatedAtUtc,
    string? ConcurrencyToken
);
```

---

### 2.4 Operational Configuration

| Method | Route | Description | Response |
|---|---|---|---|
| `GET` | `/api/system-settings/operational` | Get operational config | `200 OperationalConfigResponse` / `404` |
| `PUT` | `/api/system-settings/operational` | Create or update config | `200` / `400` / `409` |

#### `OperationalConfigResponse`

```csharp
public sealed record OperationalConfigResponse(
    Guid Id,
    bool ShowPriceDecimals,
    bool ShowExpiryDates,
    decimal? MinimumTransactionAmount,
    DateTimeOffset UpdatedAtUtc,
    string? ConcurrencyToken
);
```

---

### 2.5 System Settings Summary (Read-Only)

For future modules to consume critical settings without coupling to multiple endpoints:

| Method | Route | Description | Response |
|---|---|---|---|
| `GET` | `/api/system-settings/summary` | Key settings consumed by other modules | `200 SystemSettingsSummaryResponse` |

#### `SystemSettingsSummaryResponse` (Cross-Module Public Contract)

```csharp
public sealed record SystemSettingsSummaryResponse(
    string PharmacyNameAr,
    string? PharmacyNameEn,
    string? PharmacyPhone,
    string? ReceiptHeader,
    string? ReceiptFooter,
    int CopiesPerTransaction,
    bool PrintCustomerName,
    bool PrintCashierName,
    bool ShowPriceDecimals,
    bool ShowExpiryDates,
    string ReceiptFormat
    // Label config NOT included — consumed only by label print flow
);
```

This endpoint is the **stable public contract** for other modules. It is the only endpoint future modules may call. Modules must NOT query `pharmacy_profiles` or related tables directly.

---

## 3. Service Responsibilities

`SystemSettingsService` owns:
- Loading the installation's configuration rows (all tables are one-to-one with `platform_installations`).
- Creating initial rows on first access (upsert pattern).
- Validating business rules (copy count range, enum validity).
- Applying concurrency token checking before writes.
- Never exposing EF entity graphs to controllers — always maps to DTOs.

`ISystemSettingsService` interface:
```csharp
Task<PharmacyProfileResponse> GetProfileAsync(CancellationToken ct);
Task<PharmacyProfileResponse> UpdateProfileAsync(UpdatePharmacyProfileRequest request, CancellationToken ct);
Task<ReceiptPrintConfigResponse> GetReceiptPrintConfigAsync(CancellationToken ct);
Task<ReceiptPrintConfigResponse> UpdateReceiptPrintConfigAsync(UpdateReceiptPrintConfigRequest request, CancellationToken ct);
Task<BarcodeLabelConfigResponse> GetBarcodeLabelConfigAsync(CancellationToken ct);
Task<BarcodeLabelConfigResponse> UpdateBarcodeLabelConfigAsync(UpdateBarcodeLabelConfigRequest request, CancellationToken ct);
Task<OperationalConfigResponse> GetOperationalConfigAsync(CancellationToken ct);
Task<OperationalConfigResponse> UpdateOperationalConfigAsync(UpdateOperationalConfigRequest request, CancellationToken ct);
Task<SystemSettingsSummaryResponse> GetSummaryAsync(CancellationToken ct);
```

---

## 4. Authorization

All `SystemSettings` endpoints require the `ProtectedApi` policy except during first-run bootstrap.

**First-run exception (bootstrap):**
- `GET /api/system-settings/profile` returns `404` if no profile exists.
- `PUT /api/system-settings/profile` ONLY allows anonymous in Development.
- In Production, the first-run write requires a specific bootstrap policy (e.g., `FirstRunSetup` policy that checks `pharmacy_profiles` count = 0).
- After profile creation, all endpoints require standard authentication.

This is a **critical unresolved security design decision** that must be approved before implementation.

**Permission codes (proposed, requires Identity module):**

| Code | Description |
|---|---|
| `settings.profile.read` | View pharmacy profile |
| `settings.profile.write` | Edit pharmacy profile |
| `settings.printing.read` | View print configuration |
| `settings.printing.write` | Edit print configuration |
| `settings.barcode.read` | View barcode configuration |
| `settings.barcode.write` | Edit barcode configuration |
| `settings.operational.read` | View operational config |
| `settings.operational.write` | Edit operational config |

Until Identity is implemented, all writes are gated by the `ProtectedApi` policy only.

---

## 5. Concurrency and Stale Update Handling

All settings update endpoints use optimistic concurrency:

1. Client sends `ConcurrencyToken` from the last-read response.
2. Service maps this to the entity's `xmin` value.
3. EF Core's `UseXminAsConcurrencyToken()` causes a `DbUpdateConcurrencyException` if the row was modified since the client read it.
4. Controller catches `DbUpdateConcurrencyException` → returns `409 Conflict` with:
   ```json
   {
     "type": "https://pharmacore.local/errors/stale-update",
     "title": "البيانات تغيرت من جهاز آخر",
     "status": 409,
     "detail": "أعد تحميل الإعدادات قبل الحفظ.",
     "traceId": "..."
   }
   ```

---

## 6. Error Codes

```csharp
public static class SystemSettingsErrors
{
    public const string ProfileNotFound = "SYSTEM_SETTINGS_PROFILE_NOT_FOUND";
    public const string ReceiptConfigNotFound = "SYSTEM_SETTINGS_RECEIPT_CONFIG_NOT_FOUND";
    public const string BarcodeConfigNotFound = "SYSTEM_SETTINGS_BARCODE_CONFIG_NOT_FOUND";
    public const string OperationalConfigNotFound = "SYSTEM_SETTINGS_OPERATIONAL_CONFIG_NOT_FOUND";
    public const string NameArRequired = "SYSTEM_SETTINGS_NAME_AR_REQUIRED";
    public const string InvalidCopiesRange = "SYSTEM_SETTINGS_INVALID_COPIES_RANGE";
    public const string UnknownReceiptFormat = "SYSTEM_SETTINGS_UNKNOWN_RECEIPT_FORMAT";
    public const string UnknownBarcodeSymbology = "SYSTEM_SETTINGS_UNKNOWN_BARCODE_SYMBOLOGY";
    public const string UnknownLabelSize = "SYSTEM_SETTINGS_UNKNOWN_LABEL_SIZE";
    public const string StaleUpdate = "SYSTEM_SETTINGS_STALE_UPDATE";
}
```

---

## 7. Frontend Module Structure

```
frontend/src/modules/system-settings/
├── components/
│   ├── PharmacyProfileForm.tsx      # Profile tab form
│   ├── ReceiptPrintConfigForm.tsx   # Receipt settings form
│   ├── BarcodeLabelConfigForm.tsx   # Barcode settings form + preview
│   ├── BarcodeLabelPreview.tsx      # Live label preview SVG/canvas
│   ├── DevicesPanel.tsx             # Printer selection cards
│   ├── ScannerTestPanel.tsx         # Scanner test interface
│   └── ReceiptPreviewDialog.tsx     # Receipt preview in Dialog
├── hooks/
│   ├── usePharmacyProfile.ts        # TanStack Query: GET + PUT profile
│   ├── useReceiptPrintConfig.ts     # TanStack Query: GET + PUT receipt config
│   ├── useBarcodeLabelConfig.ts     # TanStack Query: GET + PUT barcode config
│   ├── useOperationalConfig.ts      # TanStack Query: GET + PUT operational config
│   └── useSystemSettingsSummary.ts  # TanStack Query: GET summary (read-only)
├── pages/
│   └── SystemSettingsPage.tsx       # Tabbed container page
├── services/
│   └── system-settings.service.ts   # apiClient wrappers for all endpoints
├── types/
│   └── system-settings.types.ts     # TypeScript mirror of all DTOs
├── routes.tsx
├── navigation.ts
└── index.ts
```

---

## 8. TanStack Query Keys

```typescript
export const systemSettingsKeys = {
  all: ['system-settings'] as const,
  profile: () => [...systemSettingsKeys.all, 'profile'] as const,
  receiptPrint: () => [...systemSettingsKeys.all, 'receipt-print'] as const,
  barcodeLabel: () => [...systemSettingsKeys.all, 'barcode-label'] as const,
  operational: () => [...systemSettingsKeys.all, 'operational'] as const,
  summary: () => [...systemSettingsKeys.all, 'summary'] as const,
}
```

Invalidation: After any `PUT`, invalidate the specific query key AND `systemSettingsKeys.summary()` to keep the cross-module summary fresh.

---

## 9. Cross-Module Integration Contracts

Future modules that consume settings must:

1. Call only `GET /api/system-settings/summary` — the stable public endpoint.
2. Never import `SystemSettings` module files directly.
3. Never query `pharmacy_profiles`, `receipt_print_configs`, or related tables in their own queries.
4. Never cache the summary longer than the user's session without a known invalidation path.

The following contracts are **stable today:**
- `PharmacyNameAr` and `PharmacyNameEn` — available after profile is created.
- `CopiesPerTransaction` — integer 1–5.
- `ReceiptFormat` — string enum with known values.

The following are **proposals until their modules are specified:**
- Label print flow API between Inventory/Products and SystemSettings.
- Receipt template snapshot strategy between Sales and SystemSettings.
- Logo URL delivery to future Receipt rendering.

---

## 10. Receipt Template and Snapshot Strategy

When a sales transaction is finalized:

1. Sales module calls `GET /api/system-settings/summary` to get the current template state.
2. Sales module stores a `ReceiptTemplateSummary` snapshot alongside the transaction:
   ```json
   {
     "pharmacyName": "...",
     "phone": "...",
     "header": "...",
     "footer": "...",
     "printCustomerName": true,
     "printCashierName": true,
     "receiptFormat": "thermal_80mm"
   }
   ```
3. Reprint uses the stored snapshot, NOT the current live settings.

This ensures historical receipts are reprinted with the template that was active at sale time. System Settings owns the live template; Sales owns the snapshot. No shared code or circular dependency.
