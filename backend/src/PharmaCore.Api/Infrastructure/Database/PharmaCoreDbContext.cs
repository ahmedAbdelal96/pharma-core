using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Platform.Entities;
using PharmaCore.Api.Modules.SystemSettings.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.Reports.Entities;
using PharmaCore.Api.Modules.DuplicateCleanup.Entities;

namespace PharmaCore.Api.Infrastructure.Database;

public sealed class PharmaCoreDbContext(DbContextOptions<PharmaCoreDbContext> options) : DbContext(options)
{
    public DbSet<PlatformInstallation> PlatformInstallations => Set<PlatformInstallation>();
    public DbSet<FieldAcceptanceAttestation> FieldAcceptanceAttestations => Set<FieldAcceptanceAttestation>();

    public DbSet<PharmacyProfile> PharmacyProfiles => Set<PharmacyProfile>();

    public DbSet<ReceiptPrintConfig> ReceiptPrintConfigs => Set<ReceiptPrintConfig>();

    public DbSet<BarcodeLabelConfig> BarcodeLabelConfigs => Set<BarcodeLabelConfig>();

    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();

    public DbSet<UserCredential> UserCredentials => Set<UserCredential>();

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<UserPermissionOverride> UserPermissionOverrides => Set<UserPermissionOverride>();

    public DbSet<SecurityAuditLog> SecurityAuditLogs => Set<SecurityAuditLog>();

    public DbSet<LegacyIdentityStaging> LegacyIdentityStaging => Set<LegacyIdentityStaging>();

    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<MonthlySalaryObligation> MonthlySalaryObligations => Set<MonthlySalaryObligation>();
    public DbSet<SalaryPayment> SalaryPayments => Set<SalaryPayment>();

    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<CatalogProduct> CatalogProducts => Set<CatalogProduct>();

    public DbSet<ProductIdentifier> ProductIdentifiers => Set<ProductIdentifier>();

    public DbSet<UnitDefinition> UnitDefinitions => Set<UnitDefinition>();

    public DbSet<ProductPackagingDefinition> ProductPackagingDefinitions => Set<ProductPackagingDefinition>();

    public DbSet<ProductPackagingLevel> ProductPackagingLevels => Set<ProductPackagingLevel>();

    public DbSet<ProductSalePrice> ProductSalePrices => Set<ProductSalePrice>();
    public DbSet<ProductActiveIngredient> ProductActiveIngredients => Set<ProductActiveIngredient>();
    public DbSet<ProductLabelPrintQueueItem> ProductLabelPrintQueueItems => Set<ProductLabelPrintQueueItem>();
    public DbSet<ProductPriceBulkBatch> ProductPriceBulkBatches => Set<ProductPriceBulkBatch>();

    public DbSet<StoreLocation> StoreLocations => Set<StoreLocation>();

    public DbSet<StockIdentity> StockIdentities => Set<StockIdentity>();

    public DbSet<StockBalance> StockBalances => Set<StockBalance>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<InventoryCostLayer> InventoryCostLayers => Set<InventoryCostLayer>();

    public DbSet<InventoryCostMovement> InventoryCostMovements => Set<InventoryCostMovement>();

    public DbSet<InventoryCostLayerSnapshot> InventoryCostLayerSnapshots => Set<InventoryCostLayerSnapshot>();

    public DbSet<OpeningStockBaseline> OpeningStockBaselines => Set<OpeningStockBaseline>();

    public DbSet<StockCountSession> StockCountSessions => Set<StockCountSession>();

    public DbSet<StockCountLine> StockCountLines => Set<StockCountLine>();
    public DbSet<StockCountItem> StockCountItems => Set<StockCountItem>();
    public DbSet<StockCountItemLine> StockCountItemLines => Set<StockCountItemLine>();
    public DbSet<StockCountScopeProduct> StockCountScopeProducts => Set<StockCountScopeProduct>();

    public DbSet<ProductStoreMinimumStock> ProductStoreMinimumStocks => Set<ProductStoreMinimumStock>();
    public DbSet<InventoryShortage> InventoryShortages => Set<InventoryShortage>();
    public DbSet<InventoryShortagePurchaseLink> InventoryShortagePurchaseLinks => Set<InventoryShortagePurchaseLink>();

    public DbSet<LegacyStockSnapshot> LegacyStockSnapshots => Set<LegacyStockSnapshot>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SupplierProductAssociation> SupplierProductAssociations => Set<SupplierProductAssociation>();
    public DbSet<PurchaseDocument> PurchaseDocuments => Set<PurchaseDocument>();
    public DbSet<PurchaseLine> PurchaseLines => Set<PurchaseLine>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();
    public DbSet<PurchaseReturnDocument> PurchaseReturnDocuments => Set<PurchaseReturnDocument>();
    public DbSet<PurchaseReturnLine> PurchaseReturnLines => Set<PurchaseReturnLine>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<PurchaseOrderAllocation> PurchaseOrderAllocations => Set<PurchaseOrderAllocation>();
    public DbSet<LegacyPurchaseEvidence> LegacyPurchaseEvidence => Set<LegacyPurchaseEvidence>();
    public DbSet<LegacyPurchaseLineEvidence> LegacyPurchaseLineEvidence => Set<LegacyPurchaseLineEvidence>();

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<FinancialAccount> FinancialAccounts => Set<FinancialAccount>();
    public DbSet<CashierShift> CashierShifts => Set<CashierShift>();
    public DbSet<AccountMovement> AccountMovements => Set<AccountMovement>();
    public DbSet<CustomerReceivable> CustomerReceivables => Set<CustomerReceivable>();
    public DbSet<CustomerReceivableAdjustment> CustomerReceivableAdjustments => Set<CustomerReceivableAdjustment>();
    public DbSet<CustomerCollectionAllocation> CustomerCollectionAllocations => Set<CustomerCollectionAllocation>();
    public DbSet<CustomerCreditEntry> CustomerCreditEntries => Set<CustomerCreditEntry>();
    public DbSet<CustomerCreditConsumption> CustomerCreditConsumptions => Set<CustomerCreditConsumption>();
    public DbSet<SupplierPayable> SupplierPayables => Set<SupplierPayable>();
    public DbSet<SupplierPaymentAllocation> SupplierPaymentAllocations => Set<SupplierPaymentAllocation>();
    public DbSet<SupplierPayableAdjustment> SupplierPayableAdjustments => Set<SupplierPayableAdjustment>();
    public DbSet<FinancialOpeningBalance> FinancialOpeningBalances => Set<FinancialOpeningBalance>();
    public DbSet<CashBalanceReconciliation> CashBalanceReconciliations => Set<CashBalanceReconciliation>();
    public DbSet<FinancialCategory> FinancialCategories => Set<FinancialCategory>();
    public DbSet<FinancialDocument> FinancialDocuments => Set<FinancialDocument>();
    public DbSet<RecurringExpenseDefinition> RecurringExpenseDefinitions => Set<RecurringExpenseDefinition>();
    public DbSet<RecurringExpenseOccurrence> RecurringExpenseOccurrences => Set<RecurringExpenseOccurrence>();
    public DbSet<LegacyFinancialEvidence> LegacyFinancialEvidence => Set<LegacyFinancialEvidence>();
    public DbSet<LegacyFinancialEvidenceLink> LegacyFinancialEvidenceLinks => Set<LegacyFinancialEvidenceLink>();
    public DbSet<SaleDocument> SaleDocuments => Set<SaleDocument>();
    public DbSet<SaleLine> SaleLines => Set<SaleLine>();
    public DbSet<SalePaymentAllocation> SalePaymentAllocations => Set<SalePaymentAllocation>();
    public DbSet<SaleReturn> SaleReturns => Set<SaleReturn>();
    public DbSet<LegacySalesEvidence> LegacySalesEvidence => Set<LegacySalesEvidence>();
    public DbSet<LegacySalesLineEvidence> LegacySalesLineEvidence => Set<LegacySalesLineEvidence>();
    public DbSet<SaleReturnLine> SaleReturnLines => Set<SaleReturnLine>();
    public DbSet<SalePrintAttempt> SalePrintAttempts => Set<SalePrintAttempt>();
    public DbSet<SaleCheckoutAttempt> SaleCheckoutAttempts => Set<SaleCheckoutAttempt>();
    public DbSet<SaleLineStockAllocation> SaleLineStockAllocations => Set<SaleLineStockAllocation>();
    public DbSet<HeldSale> HeldSales => Set<HeldSale>();
    public DbSet<HeldSaleLine> HeldSaleLines => Set<HeldSaleLine>();

    public DbSet<LegacyImportRun> LegacyImportRuns => Set<LegacyImportRun>();
    public DbSet<UnifiedLegacyRefreshExecution> UnifiedLegacyRefreshExecutions => Set<UnifiedLegacyRefreshExecution>();
    public DbSet<LegacyImportSourceSnapshot> LegacyImportSourceSnapshots => Set<LegacyImportSourceSnapshot>();
    public DbSet<LegacyProductMapping> LegacyProductMappings => Set<LegacyProductMapping>();
    public DbSet<LegacyCatalogReferenceCandidate> LegacyCatalogReferenceCandidates => Set<LegacyCatalogReferenceCandidate>();
    public DbSet<LegacyProductObservation> LegacyProductObservations => Set<LegacyProductObservation>();
    public DbSet<LegacyInventoryObservation> LegacyInventoryObservations => Set<LegacyInventoryObservation>();
    public DbSet<LegacyStoreObservation> LegacyStoreObservations => Set<LegacyStoreObservation>();
    public DbSet<LegacyBusinessObservation> LegacyBusinessObservations => Set<LegacyBusinessObservation>();
    public DbSet<LegacyArchiveTable> LegacyArchiveTables => Set<LegacyArchiveTable>();
    public DbSet<LegacyArchiveRow> LegacyArchiveRows => Set<LegacyArchiveRow>();
    public DbSet<LegacyImportChange> LegacyImportChanges => Set<LegacyImportChange>();
    public DbSet<UserReportPreferences> UserReportPreferences => Set<UserReportPreferences>();
    public DbSet<DuplicateMerge> DuplicateMerges => Set<DuplicateMerge>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PharmaCoreDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
