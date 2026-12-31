using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class FinancialAccountConfiguration : IEntityTypeConfiguration<FinancialAccount>
{
    public void Configure(EntityTypeBuilder<FinancialAccount> b)
    {
        b.ToTable("financial_accounts", t => t.HasCheckConstraint("ck_financial_accounts_name_non_empty", "btrim(name) <> ''"));
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.StoreLocationId).HasColumnName("store_location_id").IsRequired();
        b.Property(x => x.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(20).IsRequired(); b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.ExternalReferenceMasked).HasColumnName("external_reference_masked").HasMaxLength(120); b.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active").IsRequired(); b.Property(x => x.IsDefault).HasColumnName("is_default").IsRequired(); b.Property(x => x.RequireCashierShift).HasColumnName("require_cashier_shift").IsRequired(); b.Property(x => x.PaymentFeeMode).HasColumnName("payment_fee_mode").HasConversion<string>().HasMaxLength(20).HasDefaultValue(PaymentFeeMode.None).IsRequired(); b.Property(x => x.PaymentFeeValue).HasColumnName("payment_fee_value").HasPrecision(20,4).HasDefaultValue(0m).IsRequired(); b.Property(x => x.PaymentFeeMinimum).HasColumnName("payment_fee_minimum").HasPrecision(20,4); b.Property(x => x.PaymentFeeMaximum).HasColumnName("payment_fee_maximum").HasPrecision(20,4); b.Property(x => x.PaymentFeeBearer).HasColumnName("payment_fee_bearer").HasConversion<string>().HasMaxLength(20).HasDefaultValue(PaymentFeeBearer.Pharmacy).IsRequired(); b.Property(x => x.AllowCustomerFee).HasColumnName("allow_customer_fee").HasDefaultValue(false).IsRequired(); b.Property(x => x.AssignedUserId).HasColumnName("assigned_user_id");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired(); b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired(); b.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id");
        b.HasIndex(x => new { x.StoreLocationId, x.Type, x.IsActive, x.IsDefault }); b.HasIndex(x => new { x.StoreLocationId, x.Type, x.Name }).IsUnique();
        b.HasOne<StoreLocation>().WithMany().HasForeignKey(x => x.StoreLocationId).OnDelete(DeleteBehavior.Restrict); b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class AccountMovementConfiguration : IEntityTypeConfiguration<AccountMovement>
{
    public void Configure(EntityTypeBuilder<AccountMovement> b)
    {
        b.ToTable("account_movements", t => { t.HasCheckConstraint("ck_account_movements_source_non_empty", "btrim(source_module) <> '' AND btrim(source_document_id) <> ''"); t.HasCheckConstraint("ck_account_movements_amount_non_zero", "amount <> 0"); });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.AccountId).HasColumnName("account_id").IsRequired(); b.Property(x => x.MovementType).HasColumnName("movement_type").HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.Amount).HasColumnName("amount").HasPrecision(20, 4).IsRequired(); b.Property(x => x.AmountText).HasColumnName("amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.SourceModule).HasColumnName("source_module").HasMaxLength(50).IsRequired(); b.Property(x => x.SourceDocumentId).HasColumnName("source_document_id").HasMaxLength(120).IsRequired(); b.Property(x => x.SourceLineId).HasColumnName("source_line_id").HasMaxLength(120); b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired(); b.Property(x => x.OperatorReference).HasColumnName("operator_reference").HasMaxLength(200); b.Property(x => x.ExternalReconciliationStatus).HasColumnName("external_reconciliation_status").HasConversion<string>().HasMaxLength(30).IsRequired(); b.Property(x => x.ActorUserId).HasColumnName("actor_user_id"); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);
        b.Property(x => x.BusinessDate).HasColumnName("business_date");
        b.Property(x => x.ClassificationCode).HasColumnName("classification_code").HasMaxLength(80);
        b.Property(x => x.CashierShiftId).HasColumnName("cashier_shift_id");
        b.Property(x => x.ReversesMovementId).HasColumnName("reverses_movement_id");
        b.Property(x => x.TransferGroupId).HasColumnName("transfer_group_id");
        b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => new { x.SourceModule, x.SourceDocumentId, x.SourceLineId }); b.HasIndex(x => new { x.AccountId, x.BusinessDate, x.CreatedAtUtc }); b.HasIndex(x => new { x.MovementType, x.BusinessDate }).HasDatabaseName("ix_account_movements_type_business_date"); b.HasIndex(x => new { x.CashierShiftId, x.BusinessDate, x.CreatedAtUtc }); b.HasIndex(x => x.ReversesMovementId).IsUnique().HasFilter("reverses_movement_id IS NOT NULL"); b.HasIndex(x => x.TransferGroupId); b.HasIndex(x => new { x.BusinessDate, x.AccountId, x.CreatedAtUtc }).HasDatabaseName("ix_account_movements_business_date_account_created"); b.HasIndex(x => new { x.ActorUserId, x.BusinessDate }).HasDatabaseName("ix_account_movements_actor_business_date"); b.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict); b.HasOne<AccountMovement>().WithMany().HasForeignKey(x => x.ReversesMovementId).OnDelete(DeleteBehavior.Restrict); b.HasOne<CashierShift>().WithMany().HasForeignKey(x => x.CashierShiftId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupplierPayableConfiguration : IEntityTypeConfiguration<SupplierPayable>
{
    public void Configure(EntityTypeBuilder<SupplierPayable> b)
    {
        b.ToTable("supplier_payables", t => { t.HasCheckConstraint("ck_supplier_payables_original_nonnegative", "original_amount >= 0"); t.HasCheckConstraint("ck_supplier_payables_precision", "original_amount = round(original_amount, 4) AND outstanding_amount = round(outstanding_amount, 4)"); });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.SupplierId).HasColumnName("supplier_id").IsRequired(); b.Property(x => x.SourceDocumentId).HasColumnName("source_document_id").HasMaxLength(120).IsRequired(); b.Property(x => x.OriginalAmount).HasColumnName("original_amount").HasPrecision(20,4).IsRequired(); b.Property(x => x.OutstandingAmount).HasColumnName("outstanding_amount").HasPrecision(20,4).IsRequired(); b.Property(x => x.OriginalAmountText).HasColumnName("original_amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.OutstandingAmountText).HasColumnName("outstanding_amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired(); b.Property(x => x.BusinessDate).HasColumnName("business_date").IsRequired(); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired(); b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => new { x.SupplierId, x.BusinessDate, x.CreatedAtUtc }); b.HasIndex(x => new { x.SupplierId, x.SourceDocumentId }).IsUnique(); b.HasOne<PharmaCore.Api.Modules.SuppliersPurchases.Entities.Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupplierPaymentAllocationConfiguration : IEntityTypeConfiguration<SupplierPaymentAllocation>
{
    public void Configure(EntityTypeBuilder<SupplierPaymentAllocation> b)
    {
        b.ToTable("supplier_payment_allocations", t => t.HasCheckConstraint("ck_supplier_payment_allocations_positive", "amount > 0")); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.AccountMovementId).HasColumnName("account_movement_id").IsRequired(); b.Property(x => x.SupplierPayableId).HasColumnName("supplier_payable_id").IsRequired(); b.Property(x => x.Amount).HasColumnName("amount").HasPrecision(20,4).IsRequired(); b.Property(x => x.AmountText).HasColumnName("amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired(); b.HasIndex(x => new { x.AccountMovementId, x.SupplierPayableId }).IsUnique(); b.HasIndex(x => new { x.SupplierPayableId, x.CreatedAtUtc }).HasDatabaseName("ix_supplier_payment_allocations_payable_created"); b.HasOne<AccountMovement>().WithMany().HasForeignKey(x => x.AccountMovementId).OnDelete(DeleteBehavior.Cascade); b.HasOne<SupplierPayable>().WithMany().HasForeignKey(x => x.SupplierPayableId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupplierPayableAdjustmentConfiguration : IEntityTypeConfiguration<SupplierPayableAdjustment>
{
    public void Configure(EntityTypeBuilder<SupplierPayableAdjustment> b)
    {
        b.ToTable("supplier_payable_adjustments", t => t.HasCheckConstraint("ck_supplier_payable_adjustments_positive", "amount > 0")); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.SupplierPayableId).HasColumnName("supplier_payable_id").IsRequired(); b.Property(x => x.SourceDocumentId).HasColumnName("source_document_id").HasMaxLength(120).IsRequired(); b.Property(x => x.Amount).HasColumnName("amount").HasPrecision(20,4).IsRequired(); b.Property(x => x.AmountText).HasColumnName("amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired(); b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(1000).IsRequired(); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired(); b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => new { x.SupplierPayableId, x.CreatedAtUtc }).HasDatabaseName("ix_supplier_payable_adjustments_payable_created"); b.HasIndex(x => x.SourceDocumentId).HasDatabaseName("ix_supplier_payable_adjustments_source"); b.HasOne<SupplierPayable>().WithMany().HasForeignKey(x => x.SupplierPayableId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FinancialOpeningBalanceConfiguration : IEntityTypeConfiguration<FinancialOpeningBalance>
{
    public void Configure(EntityTypeBuilder<FinancialOpeningBalance> b)
    {
        b.ToTable("financial_opening_balances", t => { t.HasCheckConstraint("ck_financial_opening_balances_amount_nonnegative", "amount >= 0"); t.HasCheckConstraint("ck_financial_opening_balances_reason", "btrim(reason) <> ''"); t.HasCheckConstraint("ck_financial_opening_balances_status", "status IN ('PendingApproval','Approved','Rejected')"); }); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.TargetType).HasColumnName("target_type").HasConversion<string>().HasMaxLength(30).IsRequired(); b.Property(x => x.TargetId).HasColumnName("target_id").IsRequired(); b.Property(x => x.Amount).HasColumnName("amount").HasPrecision(20,4).IsRequired(); b.Property(x => x.AmountText).HasColumnName("amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.EffectiveDate).HasColumnName("effective_date").IsRequired(); b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(1000).IsRequired(); b.Property(x => x.SourceEvidenceIdsJson).HasColumnName("source_evidence_ids_json").HasColumnType("jsonb").IsRequired(); b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired(); b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired(); b.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired(); b.Property(x => x.ApprovedByUserId).HasColumnName("approved_by_user_id"); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired(); b.Property(x => x.ApprovedAtUtc).HasColumnName("approved_at_utc"); b.Property(x => x.PostedMovementId).HasColumnName("posted_movement_id"); b.Property(x => x.ReviewNote).HasColumnName("review_note").HasMaxLength(500); b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => new { x.TargetType, x.TargetId }).IsUnique().HasFilter("status IN ('PendingApproval','Approved')"); b.HasIndex(x => x.Status); b.HasOne<AccountMovement>().WithMany().HasForeignKey(x => x.PostedMovementId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CashBalanceReconciliationConfiguration : IEntityTypeConfiguration<CashBalanceReconciliation>
{
    public void Configure(EntityTypeBuilder<CashBalanceReconciliation> b)
    {
        b.ToTable("cash_balance_reconciliations"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.AccountId).HasColumnName("account_id").IsRequired(); b.Property(x => x.BusinessDate).HasColumnName("business_date").IsRequired(); b.Property(x => x.BookBalance).HasColumnName("book_balance").HasPrecision(20,4).IsRequired(); b.Property(x => x.BookBalanceText).HasColumnName("book_balance_text").HasMaxLength(40).IsRequired(); b.Property(x => x.CountedBalance).HasColumnName("counted_balance").HasPrecision(20,4).IsRequired(); b.Property(x => x.CountedBalanceText).HasColumnName("counted_balance_text").HasMaxLength(40).IsRequired(); b.Property(x => x.Variance).HasColumnName("variance").HasPrecision(20,4).IsRequired(); b.Property(x => x.VarianceText).HasColumnName("variance_text").HasMaxLength(40).IsRequired(); b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(1000).IsRequired(); b.Property(x => x.ActorUserId).HasColumnName("actor_user_id").IsRequired(); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired(); b.HasIndex(x => new { x.AccountId, x.BusinessDate, x.CreatedAtUtc }); b.HasOne<FinancialAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerReceivableConfiguration : IEntityTypeConfiguration<CustomerReceivable>
{
    public void Configure(EntityTypeBuilder<CustomerReceivable> b)
    {
        b.ToTable("customer_receivables", t => t.HasCheckConstraint("ck_customer_receivables_amounts_non_negative", "original_amount >= 0 AND outstanding_amount >= 0 AND outstanding_amount <= original_amount"));
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.CustomerId).HasColumnName("customer_id").IsRequired(); b.Property(x => x.SourceDocumentId).HasColumnName("source_document_id").HasMaxLength(120).IsRequired(); b.Property(x => x.OriginalAmount).HasColumnName("original_amount").HasPrecision(20, 4).IsRequired(); b.Property(x => x.OutstandingAmount).HasColumnName("outstanding_amount").HasPrecision(20, 4).IsRequired(); b.Property(x => x.OriginalAmountText).HasColumnName("original_amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.OutstandingAmountText).HasColumnName("outstanding_amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired(); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired(); b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => new { x.CustomerId, x.OutstandingAmount }); b.HasIndex(x => new { x.CustomerId, x.CreatedAtUtc }).HasDatabaseName("ix_customer_receivables_customer_created"); b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict); b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class CustomerReceivableAdjustmentConfiguration : IEntityTypeConfiguration<CustomerReceivableAdjustment>
{
    public void Configure(EntityTypeBuilder<CustomerReceivableAdjustment> b)
    {
        b.ToTable("customer_receivable_adjustments", t => t.HasCheckConstraint("ck_customer_receivable_adjustments_amount_positive", "amount > 0"));
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.CustomerReceivableId).HasColumnName("customer_receivable_id").IsRequired();
        b.Property(x => x.Amount).HasColumnName("amount").HasPrecision(20, 4).IsRequired(); b.Property(x => x.AmountText).HasColumnName("amount_text").HasMaxLength(40).IsRequired();
        b.Property(x => x.SourceModule).HasColumnName("source_module").HasMaxLength(50).IsRequired(); b.Property(x => x.SourceDocumentId).HasColumnName("source_document_id").HasMaxLength(120).IsRequired(); b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired(); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => new { x.CustomerReceivableId, x.CreatedAtUtc }); b.HasOne(x => x.CustomerReceivable).WithMany().HasForeignKey(x => x.CustomerReceivableId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerCollectionAllocationConfiguration : IEntityTypeConfiguration<CustomerCollectionAllocation>
{
    public void Configure(EntityTypeBuilder<CustomerCollectionAllocation> b)
    {
        b.ToTable("customer_collection_allocations", t => t.HasCheckConstraint("ck_customer_collection_allocations_amount_positive", "amount > 0"));
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.AccountMovementId).HasColumnName("account_movement_id").IsRequired(); b.Property(x => x.CustomerReceivableId).HasColumnName("customer_receivable_id").IsRequired(); b.Property(x => x.Amount).HasColumnName("amount").HasPrecision(20, 4).IsRequired(); b.Property(x => x.AmountText).HasColumnName("amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.HasIndex(x => new { x.AccountMovementId, x.CustomerReceivableId }).IsUnique(); b.HasIndex(x => new { x.CustomerReceivableId, x.CreatedAtUtc }).HasDatabaseName("ix_customer_collection_allocations_receivable_created"); b.HasOne(x => x.AccountMovement).WithMany().HasForeignKey(x => x.AccountMovementId).OnDelete(DeleteBehavior.Cascade); b.HasOne(x => x.CustomerReceivable).WithMany().HasForeignKey(x => x.CustomerReceivableId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LegacyFinancialEvidenceConfiguration : IEntityTypeConfiguration<LegacyFinancialEvidence>
{
    public void Configure(EntityTypeBuilder<LegacyFinancialEvidence> b)
    {
        b.ToTable("legacy_financial_evidence", t =>
        {
            t.HasCheckConstraint("ck_legacy_financial_evidence_identity", "btrim(source_lineage_id) <> '' AND btrim(source_table) <> '' AND btrim(source_record_id) <> '' AND btrim(source_fingerprint) <> ''");
            t.HasCheckConstraint("ck_legacy_financial_evidence_review_status", "review_status IN ('NeedsReview','ReviewedDeferred')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.SourceLineageId).HasColumnName("source_lineage_id").HasMaxLength(120).IsRequired();
        b.Property(x => x.SourceTable).HasColumnName("source_table").HasMaxLength(120).IsRequired();
        b.Property(x => x.SourceRecordId).HasColumnName("source_record_id").HasMaxLength(240).IsRequired();
        b.Property(x => x.SourceFingerprint).HasColumnName("source_fingerprint").HasMaxLength(64).IsRequired();
        b.Property(x => x.EvidenceKind).HasColumnName("evidence_kind").HasMaxLength(50).IsRequired();
        b.Property(x => x.ClassificationStatus).HasColumnName("classification_status").HasMaxLength(60).IsRequired();
        b.Property(x => x.SourceInsertedAtText).HasColumnName("source_inserted_at_text").HasMaxLength(50);
        b.Property(x => x.SourceDate).HasColumnName("source_date");
        b.Property(x => x.AmountText).HasColumnName("amount_text").HasMaxLength(80);
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.SupplierId).HasColumnName("supplier_id");
        b.Property(x => x.ActorSourceId).HasColumnName("actor_source_id").HasMaxLength(120);
        b.Property(x => x.ActorNameAr).HasColumnName("actor_name_ar").HasMaxLength(160);
        b.Property(x => x.SafeFieldsJson).HasColumnName("safe_fields_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.RawEvidenceJson).HasColumnName("raw_evidence_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.IsCurrentSnapshot).HasColumnName("is_current_snapshot").IsRequired();
        b.Property(x => x.ReviewStatus).HasColumnName("review_status").HasMaxLength(30).IsRequired();
        b.Property(x => x.ReviewNote).HasColumnName("review_note").HasMaxLength(500);
        b.Property(x => x.ReviewedByUserId).HasColumnName("reviewed_by_user_id");
        b.Property(x => x.ReviewedAtUtc).HasColumnName("reviewed_at_utc");
        b.Property(x => x.ImportedAtUtc).HasColumnName("imported_at_utc").IsRequired();
        b.HasIndex(x => new { x.SourceLineageId, x.SourceTable, x.SourceRecordId, x.SourceFingerprint }).IsUnique();
        b.HasIndex(x => new { x.SourceLineageId, x.SourceTable, x.SourceRecordId, x.IsCurrentSnapshot });
        b.HasIndex(x => new { x.SourceDate, x.EvidenceKind });
        b.HasIndex(x => x.CustomerId);
        b.HasIndex(x => x.SupplierId);
        b.HasMany(x => x.Links).WithOne(x => x.FinancialEvidence).HasForeignKey(x => x.FinancialEvidenceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LegacyFinancialEvidenceLinkConfiguration : IEntityTypeConfiguration<LegacyFinancialEvidenceLink>
{
    public void Configure(EntityTypeBuilder<LegacyFinancialEvidenceLink> b)
    {
        b.ToTable("legacy_financial_evidence_links");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.FinancialEvidenceId).HasColumnName("financial_evidence_id").IsRequired();
        b.Property(x => x.RelationshipKind).HasColumnName("relationship_kind").HasMaxLength(50).IsRequired();
        b.Property(x => x.RelatedSourceTable).HasColumnName("related_source_table").HasMaxLength(120).IsRequired();
        b.Property(x => x.RelatedSourceRecordId).HasColumnName("related_source_record_id").HasMaxLength(240).IsRequired();
        b.Property(x => x.TargetDocumentId).HasColumnName("target_document_id");
        b.Property(x => x.TargetLineId).HasColumnName("target_line_id");
        b.Property(x => x.ResolutionStatus).HasColumnName("resolution_status").HasMaxLength(50).IsRequired();
        b.Property(x => x.ReferenceField).HasColumnName("reference_field").HasMaxLength(120).IsRequired();
        b.HasIndex(x => new { x.FinancialEvidenceId, x.RelationshipKind, x.RelatedSourceTable, x.RelatedSourceRecordId, x.ReferenceField }).IsUnique();
        b.HasIndex(x => new { x.RelatedSourceTable, x.RelatedSourceRecordId });
        b.HasIndex(x => x.TargetDocumentId);
    }
}
