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
        b.Property(x => x.IsActive).HasColumnName("is_active").IsRequired(); b.Property(x => x.IsDefault).HasColumnName("is_default").IsRequired(); b.Property(x => x.AssignedUserId).HasColumnName("assigned_user_id");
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
        b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => new { x.SourceModule, x.SourceDocumentId, x.SourceLineId }); b.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerReceivableConfiguration : IEntityTypeConfiguration<CustomerReceivable>
{
    public void Configure(EntityTypeBuilder<CustomerReceivable> b)
    {
        b.ToTable("customer_receivables", t => t.HasCheckConstraint("ck_customer_receivables_amounts_non_negative", "original_amount >= 0 AND outstanding_amount >= 0 AND outstanding_amount <= original_amount"));
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.CustomerId).HasColumnName("customer_id").IsRequired(); b.Property(x => x.SourceDocumentId).HasColumnName("source_document_id").HasMaxLength(120).IsRequired(); b.Property(x => x.OriginalAmount).HasColumnName("original_amount").HasPrecision(20, 4).IsRequired(); b.Property(x => x.OutstandingAmount).HasColumnName("outstanding_amount").HasPrecision(20, 4).IsRequired(); b.Property(x => x.OriginalAmountText).HasColumnName("original_amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.OutstandingAmountText).HasColumnName("outstanding_amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired(); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired(); b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => new { x.CustomerId, x.OutstandingAmount }); b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict); b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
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
        b.HasIndex(x => new { x.AccountMovementId, x.CustomerReceivableId }).IsUnique(); b.HasOne(x => x.AccountMovement).WithMany().HasForeignKey(x => x.AccountMovementId).OnDelete(DeleteBehavior.Cascade); b.HasOne(x => x.CustomerReceivable).WithMany().HasForeignKey(x => x.CustomerReceivableId).OnDelete(DeleteBehavior.Restrict);
    }
}
