# PharmaCore Canonical Module Blueprint & Architectural Invariants

This document establishes the **strict, mandatory architectural contract** for every functional module in PharmaCore (e.g. Products, Inventory, Sales, Purchases, Reports).

Every development agent and engineer must follow this identical blueprint. No agent is permitted to improvise alternate directory layouts, invent ad-hoc UI primitives, or place business logic in API controllers.

---

## 1. Frontend Canonical Module Blueprint

Every frontend module must be placed in `frontend/src/modules/<module-name>/` and adhere strictly to the following canonical structure:

```
frontend/src/modules/<module-name>/
├── components/                    # Module-specific presentation components composed from common/
├── hooks/                         # TanStack Query hooks (e.g. useProducts.ts) wrapping services
├── pages/                         # Route screens (ListPage, DetailPage, FormPage)
├── services/                      # Typed API client calls (e.g. products.api.ts) using common/api/apiClient
├── types/                         # TypeScript interfaces mirroring backend DTOs & domain models
├── routes.tsx                     # RouteObject[] definition registered in app router
├── navigation.ts                  # Optional NavItem exported if module appears in main sidebar
└── index.ts                       # Public barrel export (routes, navigation, public contracts only)
```

### Mandatory UI Primitives Reuse Contract
Every screen must be built from the unified design system in `@/common/components`:

| Use Case | Mandatory Shared Component | Strictly Forbidden |
| :--- | :--- | :--- |
| **Data Lists & Tables** | `<DataTable>`, `<FilterBar>`, `<SearchField>`, `<Pagination>` | Raw HTML `<table>`, ad-hoc pagination |
| **Empty States** | `<EmptyState title="..." description="..." action={...} />` | Custom text divs or empty cards |
| **Error Handling** | `<ErrorState title="..." message="..." onRetry={...} />` | Raw red text alert divs |
| **Forms & Inputs** | `<FormSection>`, `<FormField>`, `<FormActions>`, `<Input>`, `<Combobox>` | Raw unstyled form elements |
| **Searchable Dropdowns** | `<Combobox options={...} value={...} onChange={...} />` | Custom uncontrolled select elements |
| **Monetary Values** | `<MoneyDisplay value="150.00" />` (EGP) | Raw strings (`150 EGP`, `150 ج.م`) |
| **Packaging & Units** | `<PackQuantityDisplay totalUnits={7} unitsPerBox={3} />` | Unformatted numbers without box/strip breakdown |
| **Expiry Dates** | `<ExpiryBadge expiryDate="YYYY-MM-DD" />` | Raw unstyled dates or alarming text |
| **Batches & Expiry** | `<BatchDisplay batchNumber="..." expiryDate="..." />` | Raw concatenated strings |
| **Barcode Scanning** | `<BarcodeScanInput onScan={...} />` | Standard text input without scanner focus |
| **Confirmation** | `<ConfirmDialog open={...} onConfirm={...} />` | Browser `window.confirm()` or custom alert boxes |
| **Detail Views** | `<DetailDrawer open={...} title="...">` | Ad-hoc custom modals or unstyled overlays |
| **Text Isolation** | `<BidiText>` | Raw Latin names / numbers inside RTL Arabic prose |

### Frontend Module Rules:
1. **Zero Direct Network Calls:** Pages and components must NEVER call `fetch()` or `axios` directly. All network interaction must go through typed query hooks in `hooks/` using typed API services in `services/<module>.api.ts` with `apiClient`.
2. **Encapsulation:** Modules may only import from their own folder or from `@/common/`. Direct imports into another module's internal files (e.g. `@/modules/other/components/private.tsx`) are strictly blocked by `audit_frontend.py`.
3. **Authentic Terminology:** All copy must adhere to authentic Egyptian pharmacy terminology (`أصناف`, `سعر الجمهور`, `سعر الشراء`, `قرب ينتهي`, `منتهي الصلاحية`, `نواقص`, `تشغيلة`). Never use literal translations (`وشيك الانتهاء`, `منتجات`, `سلع`).

---

## 2. Backend Canonical Module Blueprint

Every backend module in `backend/src/PharmaCore.Api/Modules/<ModuleName>/` must adhere strictly to the following canonical structure:

```
backend/src/PharmaCore.Api/Modules/<ModuleName>/
├── Controllers/
│   └── <ModuleName>Controller.cs  # Thin controller, [ApiController], [Route("api/[controller]")]
├── Services/
│   └── <ModuleName>Service.cs     # Real business logic, validations, transactions
├── Interfaces/
│   ├── I<ModuleName>Service.cs    # Application service interface
│   └── I<ModuleName>Repository.cs # If repository is needed (optional)
├── Repositories/                  # Optional: only when providing measurable query encapsulation
│   └── <ModuleName>Repository.cs
├── DTOs/
│   ├── Create<Entity>Request.cs   # Validation-ready request DTOs
│   ├── Update<Entity>Request.cs
│   ├── Query<Entity>Request.cs    # Paging, filtering, sorting parameters
│   └── <Entity>Response.cs        # Immutable response DTOs
├── Entities/
│   └── <Entity>.cs                # EF Core domain entity
├── Errors/                        # Module-specific business error constants
│   └── <ModuleName>Errors.cs
├── DependencyInjection.cs         # Single entry point: Add<ModuleName>Module(this IServiceCollection services)
└── README.md                      # Module ownership and contract specification
```

### Backend Architectural Rules:
1. **Thin Controllers:** Controllers only receive DTOs, invoke the service, and map the outcome to HTTP status codes (200, 201, 204, or ProblemDetails). Controllers MUST NOT execute queries or business calculations. Direct `DbContext` usage in controllers is blocked by `audit_backend.py`.
2. **Database Separation:** 
   - Entities reside in `Modules/<ModuleName>/Entities/`.
   - Entity EF configurations reside in `Infrastructure/Database/Configurations/<ModuleName>/`.
   - Migrations reside in `Infrastructure/Database/Migrations/`.
3. **Standard Contracts:**
   - Paginated endpoints must accept `PageRequest` and return `PagedResult<T>`.
   - Error responses must conform to RFC 7807 `ProblemDetails`.
   - All financial amounts must use `decimal` with explicit database precision.
4. **Single Registration Entry Point:** Each module provides a single extension method:
   ```csharp
   public static IServiceCollection Add<ModuleName>Module(this IServiceCollection services)
   ```
   called from `Program.cs`.

---

## 3. Automated Enforcement Gates

Every pull request and change must pass both automated audit scripts:

- **Frontend Audit:** `python .agents/skills/pharma-frontend-architect/scripts/audit_frontend.py .`
  - Blocks dangerous HTML, localStorage tokens, raw `<table>` elements, cross-module private imports, and artificial machine-translated Arabic words.
- **Backend Audit:** `python .agents/skills/backend-architect/scripts/audit_backend.py .`
  - Blocks controller data access, cross-module private dependencies, Common module dependencies on features, wildcard CORS, and EF InMemory database usage.
