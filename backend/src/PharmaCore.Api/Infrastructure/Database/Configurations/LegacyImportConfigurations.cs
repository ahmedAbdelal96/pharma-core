using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.LegacyImport.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class UnifiedLegacyRefreshExecutionConfiguration : IEntityTypeConfiguration<UnifiedLegacyRefreshExecution>
{
    public void Configure(EntityTypeBuilder<UnifiedLegacyRefreshExecution> builder)
    {
        builder.ToTable("legacy_unified_refresh_executions", table =>
        {
            table.HasCheckConstraint("ck_legacy_unified_refresh_status", "status IN ('Running','Completed','Rejected','Failed')");
            table.HasCheckConstraint("ck_legacy_unified_refresh_source_stage", "source_stage_status IN ('Pending','Running','Completed','Failed','Rejected')");
            table.HasCheckConstraint("ck_legacy_unified_refresh_products_stage", "products_stage_status IN ('Pending','Running','Completed','Failed','Rejected')");
            table.HasCheckConstraint("ck_legacy_unified_refresh_inventory_stage", "inventory_stage_status IN ('Pending','Running','Completed','Failed','Rejected')");
            table.HasCheckConstraint("ck_legacy_unified_refresh_business_stage", "business_stage_status IN ('Pending','Running','Completed','Failed','Rejected')");
        });
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("id");
        builder.Property(row => row.BackupFileName).HasColumnName("backup_file_name").HasMaxLength(260).IsRequired();
        builder.Property(row => row.MappingVersion).HasColumnName("mapping_version").HasMaxLength(100).IsRequired();
        builder.Property(row => row.LegacyImportRunId).HasColumnName("legacy_import_run_id");
        builder.Property(row => row.SourceLineageId).HasColumnName("source_lineage_id").HasMaxLength(120);
        builder.Property(row => row.SourceDatabaseName).HasColumnName("source_database_name").HasMaxLength(200);
        builder.Property(row => row.SnapshotFingerprint).HasColumnName("snapshot_fingerprint").HasMaxLength(64);
        builder.Property(row => row.SourceBackupStartedAtUtc).HasColumnName("source_backup_started_at_utc");
        builder.Property(row => row.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(row => row.CurrentStage).HasColumnName("current_stage").HasMaxLength(60).IsRequired();
        builder.Property(row => row.SourceStageStatus).HasColumnName("source_stage_status").HasMaxLength(20).IsRequired();
        builder.Property(row => row.ProductsStageStatus).HasColumnName("products_stage_status").HasMaxLength(20).IsRequired();
        builder.Property(row => row.InventoryStageStatus).HasColumnName("inventory_stage_status").HasMaxLength(20).IsRequired();
        builder.Property(row => row.BusinessStageStatus).HasColumnName("business_stage_status").HasMaxLength(20).IsRequired();
        builder.Property(row => row.ProductsResultJson).HasColumnName("products_result_json").HasColumnType("jsonb");
        builder.Property(row => row.InventoryResultJson).HasColumnName("inventory_result_json").HasColumnType("jsonb");
        builder.Property(row => row.BusinessResultJson).HasColumnName("business_result_json").HasColumnType("jsonb");
        builder.Property(row => row.FailureCode).HasColumnName("failure_code").HasMaxLength(80);
        builder.Property(row => row.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(row => row.AttemptCount).HasColumnName("attempt_count").IsRequired();
        builder.Property(row => row.StartedAtUtc).HasColumnName("started_at_utc").IsRequired();
        builder.Property(row => row.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        builder.Property(row => row.CompletedAtUtc).HasColumnName("completed_at_utc");
        builder.HasIndex(row => row.LegacyImportRunId).IsUnique().HasFilter("legacy_import_run_id IS NOT NULL");
        builder.HasIndex(row => new { row.Status, row.StartedAtUtc });
        builder.HasOne<LegacyImportRun>().WithMany().HasForeignKey(row => row.LegacyImportRunId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LegacyImportRunConfiguration : IEntityTypeConfiguration<LegacyImportRun>
{
    public void Configure(EntityTypeBuilder<LegacyImportRun> builder)
    {
        builder.ToTable("legacy_import_runs", table =>
        {
            table.HasCheckConstraint("ck_legacy_import_runs_backup_fingerprint_non_empty", "btrim(backup_fingerprint) <> ''");
            table.HasCheckConstraint("ck_legacy_import_runs_mapping_version_non_empty", "btrim(mapping_version) <> ''");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.BackupFileName).HasColumnName("backup_file_name").HasMaxLength(260).IsRequired();
        builder.Property(item => item.SourceLineageId).HasColumnName("source_lineage_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.SourceDatabaseName).HasColumnName("source_database_name").HasMaxLength(200).IsRequired();
        builder.Property(item => item.BackupFingerprint).HasColumnName("backup_fingerprint").HasMaxLength(64).IsRequired();
        builder.Property(item => item.MappingVersion).HasColumnName("mapping_version").HasMaxLength(100).IsRequired();
        builder.Property(item => item.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(item => item.FailureReason).HasColumnName("failure_reason").HasMaxLength(1000);
        builder.Property(item => item.CustomerRowCount).HasColumnName("customer_row_count").IsRequired();
        builder.Property(item => item.SupplierRowCount).HasColumnName("supplier_row_count").IsRequired();
        builder.Property(item => item.CompanyRowCount).HasColumnName("company_row_count").IsRequired();
        builder.Property(item => item.ProductSupplierRowCount).HasColumnName("product_supplier_row_count").IsRequired();
        builder.Property(item => item.FinancialEvidenceRowCount).HasColumnName("financial_evidence_row_count").IsRequired();
        builder.Property(item => item.ArchivedTableCount).HasColumnName("archived_table_count").IsRequired();
        builder.Property(item => item.ArchivedRowCount).HasColumnName("archived_row_count").IsRequired();
        builder.Property(item => item.ExcludedSensitiveColumnCount).HasColumnName("excluded_sensitive_column_count").IsRequired();
        builder.Property(item => item.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(item => item.StartedAtUtc).HasColumnName("started_at_utc").IsRequired();
        builder.Property(item => item.CompletedAtUtc).HasColumnName("completed_at_utc");
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        builder.HasIndex(item => new { item.SourceLineageId, item.BackupFingerprint, item.MappingVersion });
        builder.HasOne(item => item.Snapshot).WithOne(item => item.Run).HasForeignKey<LegacyImportSourceSnapshot>(item => item.RunId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LegacyImportSourceSnapshotConfiguration : IEntityTypeConfiguration<LegacyImportSourceSnapshot>
{
    public void Configure(EntityTypeBuilder<LegacyImportSourceSnapshot> builder)
    {
        builder.ToTable("legacy_import_source_snapshots", table => table.HasCheckConstraint("ck_legacy_import_source_snapshots_lineage_non_empty", "btrim(source_lineage_id) <> ''"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.RunId).HasColumnName("run_id").IsRequired();
        builder.Property(item => item.SourceLineageId).HasColumnName("source_lineage_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.SourceDatabaseName).HasColumnName("source_database_name").HasMaxLength(200).IsRequired();
        builder.Property(item => item.BackupFileName).HasColumnName("backup_file_name").HasMaxLength(260).IsRequired();
        builder.Property(item => item.BackupFingerprint).HasColumnName("backup_fingerprint").HasMaxLength(64).IsRequired();
        builder.Property(item => item.MappingVersion).HasColumnName("mapping_version").HasMaxLength(100).IsRequired();
        builder.Property(item => item.AnalysisDatabaseName).HasColumnName("analysis_database_name").HasMaxLength(128).IsRequired();
        builder.Property(item => item.SchemaFingerprint).HasColumnName("schema_fingerprint").HasMaxLength(64).IsRequired();
        builder.Property(item => item.IsReadOnlyVerified).HasColumnName("is_read_only_verified").IsRequired();
        builder.Property(item => item.BackupSetPosition).HasColumnName("backup_set_position").IsRequired();
        builder.Property(item => item.BackupStartedAtUtc).HasColumnName("backup_started_at_utc");
        builder.Property(item => item.IsCurrentBaseline).HasColumnName("is_current_baseline").IsRequired();
        builder.Property(item => item.CapturedAtUtc).HasColumnName("captured_at_utc").IsRequired();
        builder.HasIndex(item => new { item.SourceLineageId, item.BackupFingerprint, item.BackupSetPosition, item.MappingVersion }).IsUnique();
        builder.HasIndex(item => new { item.SourceLineageId, item.IsCurrentBaseline }).IsUnique().HasFilter("is_current_baseline = TRUE");
    }
}

public sealed class LegacyStoreObservationConfiguration : IEntityTypeConfiguration<LegacyStoreObservation>
{
    public void Configure(EntityTypeBuilder<LegacyStoreObservation> builder)
    {
        builder.ToTable("legacy_store_observations", table => table.HasCheckConstraint("ck_legacy_store_observations_source_non_empty", "btrim(source_record_id) <> ''"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.SourceSnapshotId).HasColumnName("source_snapshot_id").IsRequired();
        builder.Property(item => item.SourceRecordId).HasColumnName("source_record_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.RowFingerprint).HasColumnName("row_fingerprint").HasMaxLength(64).IsRequired();
        builder.Property(item => item.Code).HasColumnName("code").HasMaxLength(100);
        builder.Property(item => item.NameAr).HasColumnName("name_ar").HasMaxLength(300);
        builder.Property(item => item.NameEn).HasColumnName("name_en").HasMaxLength(300);
        builder.Property(item => item.ActiveRaw).HasColumnName("active_raw").HasMaxLength(50);
        builder.Property(item => item.InventoryRowCount).HasColumnName("inventory_row_count").IsRequired();
        builder.Property(item => item.SalesHeaderCount).HasColumnName("sales_header_count").IsRequired();
        builder.Property(item => item.PurchaseHeaderCount).HasColumnName("purchase_header_count").IsRequired();
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.HasIndex(item => new { item.SourceSnapshotId, item.SourceRecordId }).IsUnique();
        builder.HasOne(item => item.SourceSnapshot).WithMany(item => item.Stores).HasForeignKey(item => item.SourceSnapshotId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LegacyBusinessObservationConfiguration : IEntityTypeConfiguration<LegacyBusinessObservation>
{
    public void Configure(EntityTypeBuilder<LegacyBusinessObservation> builder)
    {
        builder.ToTable("legacy_business_observations", table => table.HasCheckConstraint("ck_legacy_business_observations_source_non_empty", "btrim(source_table) <> '' AND btrim(source_record_id) <> ''"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.SourceSnapshotId).HasColumnName("source_snapshot_id").IsRequired();
        builder.Property(item => item.SourceTable).HasColumnName("source_table").HasMaxLength(120).IsRequired();
        builder.Property(item => item.SourceRecordId).HasColumnName("source_record_id").HasMaxLength(240).IsRequired();
        builder.Property(item => item.CanonicalSourceKeyJson).HasColumnName("canonical_source_key_json").HasColumnType("jsonb").IsRequired();
        builder.Property(item => item.RowFingerprint).HasColumnName("row_fingerprint").HasMaxLength(64).IsRequired();
        builder.Property(item => item.DisplayName).HasColumnName("display_name").HasMaxLength(200);
        builder.Property(item => item.RawDataJson).HasColumnName("raw_data_json").HasColumnType("jsonb").IsRequired();
        builder.Property(item => item.ChangeKind).HasColumnName("change_kind").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(item => item.ReviewReason).HasColumnName("review_reason").HasMaxLength(500).IsRequired();
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.HasIndex(item => new { item.SourceSnapshotId, item.SourceTable, item.SourceRecordId }).IsUnique();
        builder.HasIndex(item => new { item.SourceTable, item.SourceRecordId });
        builder.HasOne(item => item.SourceSnapshot).WithMany(item => item.BusinessRows).HasForeignKey(item => item.SourceSnapshotId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LegacyArchiveTableConfiguration : IEntityTypeConfiguration<LegacyArchiveTable>
{
    public void Configure(EntityTypeBuilder<LegacyArchiveTable> builder)
    {
        builder.ToTable("legacy_archive_tables", table => table.HasCheckConstraint("ck_legacy_archive_tables_row_count_non_negative", "source_row_count >= 0"));
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("id");
        builder.Property(row => row.SourceSnapshotId).HasColumnName("source_snapshot_id").IsRequired();
        builder.Property(row => row.SourceTable).HasColumnName("source_table").HasMaxLength(128).IsRequired();
        builder.Property(row => row.SchemaJson).HasColumnName("schema_json").HasColumnType("jsonb").IsRequired();
        builder.Property(row => row.SourceRowCount).HasColumnName("source_row_count").IsRequired();
        builder.Property(row => row.ExcludedSensitiveColumnsJson).HasColumnName("excluded_sensitive_columns_json").HasColumnType("jsonb").IsRequired();
        builder.Property(row => row.CapturedAtUtc).HasColumnName("captured_at_utc").IsRequired();
        builder.HasIndex(row => new { row.SourceSnapshotId, row.SourceTable }).IsUnique();
        builder.HasOne(row => row.SourceSnapshot).WithMany(row => row.ArchiveTables).HasForeignKey(row => row.SourceSnapshotId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LegacyArchiveRowConfiguration : IEntityTypeConfiguration<LegacyArchiveRow>
{
    public void Configure(EntityTypeBuilder<LegacyArchiveRow> builder)
    {
        builder.ToTable("legacy_archive_rows");
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("id");
        builder.Property(row => row.SourceSnapshotId).HasColumnName("source_snapshot_id").IsRequired();
        builder.Property(row => row.SourceTable).HasColumnName("source_table").HasMaxLength(128).IsRequired();
        builder.Property(row => row.RowOrdinal).HasColumnName("row_ordinal").IsRequired();
        builder.Property(row => row.SourceKeyJson).HasColumnName("source_key_json").HasColumnType("jsonb");
        builder.Property(row => row.RowFingerprint).HasColumnName("row_fingerprint").HasMaxLength(64).IsRequired();
        builder.Property(row => row.DataJson).HasColumnName("data_json").HasColumnType("jsonb").IsRequired();
        builder.HasIndex(row => new { row.SourceSnapshotId, row.SourceTable, row.RowOrdinal }).IsUnique();
        builder.HasIndex(row => new { row.SourceSnapshotId, row.SourceTable, row.RowFingerprint });
        builder.HasOne(row => row.SourceSnapshot).WithMany(row => row.ArchiveRows).HasForeignKey(row => row.SourceSnapshotId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LegacyProductMappingConfiguration : IEntityTypeConfiguration<LegacyProductMapping>
{
    public void Configure(EntityTypeBuilder<LegacyProductMapping> builder)
    {
        builder.ToTable("legacy_product_mappings", table => table.HasCheckConstraint("ck_legacy_product_mappings_source_non_empty", "btrim(source_lineage_id) <> '' AND btrim(source_table) <> '' AND btrim(source_record_id) <> ''"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.SourceLineageId).HasColumnName("source_lineage_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.SourceTable).HasColumnName("source_table").HasMaxLength(120).IsRequired();
        builder.Property(item => item.SourceRecordId).HasColumnName("source_record_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.TargetProductId).HasColumnName("target_product_id");
        builder.Property(item => item.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(item => item.CurrentFingerprint).HasColumnName("current_fingerprint").HasMaxLength(64);
        builder.Property(item => item.LastPromotedFingerprint).HasColumnName("last_promoted_fingerprint").HasMaxLength(64);
        builder.Property(item => item.LastObservedSnapshotId).HasColumnName("last_observed_snapshot_id");
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        builder.HasIndex(item => new { item.SourceLineageId, item.SourceTable, item.SourceRecordId }).IsUnique();
    }
}

public sealed class LegacyCatalogReferenceCandidateConfiguration : IEntityTypeConfiguration<LegacyCatalogReferenceCandidate>
{
    public void Configure(EntityTypeBuilder<LegacyCatalogReferenceCandidate> builder)
    {
        builder.ToTable("legacy_catalog_reference_candidates", table =>
        {
            table.HasCheckConstraint("ck_legacy_catalog_reference_candidates_kind_valid", "reference_kind IN ('Company', 'Group', 'Description', 'Unit')");
            table.HasCheckConstraint("ck_legacy_catalog_reference_candidates_review_valid", "review_state IN ('UNREVIEWED', 'CONFLICT', 'APPROVED')");
            table.HasCheckConstraint("ck_legacy_catalog_reference_candidates_identity_non_empty", "btrim(source_lineage_id) <> '' AND btrim(source_table) <> '' AND btrim(source_record_id) <> ''");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.SourceLineageId).HasColumnName("source_lineage_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.ReferenceKind).HasColumnName("reference_kind").HasMaxLength(30).IsRequired();
        builder.Property(item => item.SourceTable).HasColumnName("source_table").HasMaxLength(120).IsRequired();
        builder.Property(item => item.SourceRecordId).HasColumnName("source_record_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.NameAr).HasColumnName("name_ar").HasMaxLength(200);
        builder.Property(item => item.NameEn).HasColumnName("name_en").HasMaxLength(200);
        builder.Property(item => item.SourceStatusRaw).HasColumnName("source_status_raw").HasMaxLength(50);
        builder.Property(item => item.RowFingerprint).HasColumnName("row_fingerprint").HasMaxLength(64).IsRequired();
        builder.Property(item => item.ReviewState).HasColumnName("review_state").HasMaxLength(20).IsRequired();
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        builder.HasIndex(item => new { item.SourceLineageId, item.SourceTable, item.SourceRecordId }).IsUnique();
        builder.HasIndex(item => new { item.SourceLineageId, item.ReferenceKind, item.NameAr });
    }
}

public sealed class LegacyProductObservationConfiguration : IEntityTypeConfiguration<LegacyProductObservation>
{
    public void Configure(EntityTypeBuilder<LegacyProductObservation> builder)
    {
        builder.ToTable("legacy_product_observations", table => table.HasCheckConstraint("ck_legacy_product_observations_source_non_empty", "btrim(source_table) <> '' AND btrim(source_record_id) <> ''"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.SourceSnapshotId).HasColumnName("source_snapshot_id").IsRequired();
        builder.Property(item => item.SourceTable).HasColumnName("source_table").HasMaxLength(120).IsRequired();
        builder.Property(item => item.SourceRecordId).HasColumnName("source_record_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.CanonicalSourceKeyJson).HasColumnName("canonical_source_key_json").HasMaxLength(1000).IsRequired();
        builder.Property(item => item.RowFingerprint).HasColumnName("row_fingerprint").HasMaxLength(64).IsRequired();
        builder.Property(item => item.NameAr).HasColumnName("name_ar").HasMaxLength(200);
        builder.Property(item => item.NameEn).HasColumnName("name_en").HasMaxLength(200);
        builder.Property(item => item.ScientificName).HasColumnName("scientific_name").HasMaxLength(400);
        builder.Property(item => item.ProductCode).HasColumnName("product_code").HasMaxLength(100);
        builder.Property(item => item.FastCode).HasColumnName("fast_code").HasMaxLength(100);
        builder.Property(item => item.InternalCode).HasColumnName("internal_code").HasMaxLength(100);
        builder.Property(item => item.PrintBarcodeFlagRaw).HasColumnName("print_barcode_flag_raw").HasMaxLength(50);
        builder.Property(item => item.Unit1Raw).HasColumnName("unit1_raw").HasMaxLength(100);
        builder.Property(item => item.Unit2Raw).HasColumnName("unit2_raw").HasMaxLength(100);
        builder.Property(item => item.Unit3Raw).HasColumnName("unit3_raw").HasMaxLength(100);
        builder.Property(item => item.Unit1Part2Raw).HasColumnName("unit1_part2_raw").HasMaxLength(100);
        builder.Property(item => item.Unit1Part3Raw).HasColumnName("unit1_part3_raw").HasMaxLength(100);
        builder.Property(item => item.SaleUnitRaw).HasColumnName("sale_unit_raw").HasMaxLength(100);
        builder.Property(item => item.SellPriceText).HasColumnName("sell_price_text").HasMaxLength(120);
        builder.Property(item => item.Unit2SellPriceText).HasColumnName("unit2_sell_price_text").HasMaxLength(120);
        builder.Property(item => item.Unit3SellPriceText).HasColumnName("unit3_sell_price_text").HasMaxLength(120);
        builder.Property(item => item.BuyPriceText).HasColumnName("buy_price_text").HasMaxLength(120);
        builder.Property(item => item.TaxPriceText).HasColumnName("tax_price_text").HasMaxLength(120);
        builder.Property(item => item.ActiveRaw).HasColumnName("active_raw").HasMaxLength(50);
        builder.Property(item => item.DeletedRaw).HasColumnName("deleted_raw").HasMaxLength(50);
        builder.Property(item => item.HasExpiryRaw).HasColumnName("has_expiry_raw").HasMaxLength(50);
        builder.Property(item => item.IdentifierCandidatesJson).HasColumnName("identifier_candidates_json").IsRequired();
        builder.Property(item => item.CompanyNameArCandidate).HasColumnName("company_name_ar_candidate").HasMaxLength(200);
        builder.Property(item => item.CompanyNameEnCandidate).HasColumnName("company_name_en_candidate").HasMaxLength(200);
        builder.Property(item => item.GroupNameArCandidate).HasColumnName("group_name_ar_candidate").HasMaxLength(200);
        builder.Property(item => item.GroupNameEnCandidate).HasColumnName("group_name_en_candidate").HasMaxLength(200);
        builder.Property(item => item.DescriptionNameArCandidate).HasColumnName("description_name_ar_candidate").HasMaxLength(200);
        builder.Property(item => item.DescriptionNameEnCandidate).HasColumnName("description_name_en_candidate").HasMaxLength(200);
        builder.Property(item => item.Unit1NameCandidate).HasColumnName("unit1_name_candidate").HasMaxLength(200);
        builder.Property(item => item.Unit2NameCandidate).HasColumnName("unit2_name_candidate").HasMaxLength(200);
        builder.Property(item => item.Unit3NameCandidate).HasColumnName("unit3_name_candidate").HasMaxLength(200);
        builder.Property(item => item.Unit1SaleRaw).HasColumnName("unit1_sale_raw").HasMaxLength(100);
        builder.Property(item => item.DrugRaw).HasColumnName("drug_raw").HasMaxLength(50);
        builder.Property(item => item.AmountZeroRaw).HasColumnName("amount_zero_raw").HasMaxLength(50);
        builder.Property(item => item.MinusRaw).HasColumnName("minus_raw").HasMaxLength(50);
        builder.Property(item => item.MadeRaw).HasColumnName("made_raw").HasMaxLength(50);
        builder.Property(item => item.ReviewReason).HasColumnName("review_reason").HasMaxLength(500).IsRequired();
        builder.Property(item => item.ChangeKind).HasColumnName("change_kind").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.HasIndex(item => new { item.SourceSnapshotId, item.SourceTable, item.SourceRecordId }).IsUnique();
        builder.HasOne(item => item.SourceSnapshot).WithMany(item => item.Products).HasForeignKey(item => item.SourceSnapshotId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LegacyInventoryObservationConfiguration : IEntityTypeConfiguration<LegacyInventoryObservation>
{
    public void Configure(EntityTypeBuilder<LegacyInventoryObservation> builder)
    {
        builder.ToTable("legacy_inventory_observations", table => table.HasCheckConstraint("ck_legacy_inventory_observations_source_non_empty", "btrim(source_table) <> '' AND btrim(source_record_id) <> ''"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.SourceSnapshotId).HasColumnName("source_snapshot_id").IsRequired();
        builder.Property(item => item.SourceTable).HasColumnName("source_table").HasMaxLength(120).IsRequired();
        builder.Property(item => item.SourceRecordId).HasColumnName("source_record_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.CanonicalSourceKeyJson).HasColumnName("canonical_source_key_json").HasMaxLength(1000).IsRequired();
        builder.Property(item => item.RowFingerprint).HasColumnName("row_fingerprint").HasMaxLength(64).IsRequired();
        builder.Property(item => item.RawQuantityText).HasColumnName("raw_quantity_text").HasMaxLength(120).IsRequired();
        builder.Property(item => item.RawBuyPriceText).HasColumnName("raw_buy_price_text").HasMaxLength(120);
        builder.Property(item => item.RawSellPriceText).HasColumnName("raw_sell_price_text").HasMaxLength(120);
        builder.Property(item => item.RawTaxPriceText).HasColumnName("raw_tax_price_text").HasMaxLength(120);
        builder.Property(item => item.RawExpiryText).HasColumnName("raw_expiry_text").HasMaxLength(120);
        builder.Property(item => item.RawInsertDateText).HasColumnName("raw_insert_date_text").HasMaxLength(120);
        builder.Property(item => item.RawUpdateDateText).HasColumnName("raw_update_date_text").HasMaxLength(120);
        builder.Property(item => item.ReviewReason).HasColumnName("review_reason").HasMaxLength(500).IsRequired();
        builder.Property(item => item.ChangeKind).HasColumnName("change_kind").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.HasIndex(item => new { item.SourceSnapshotId, item.SourceTable, item.SourceRecordId }).IsUnique();
        builder.HasIndex(item => new { item.LegacyStoreId, item.LegacyProductId });
        builder.HasOne(item => item.SourceSnapshot).WithMany(item => item.Inventory).HasForeignKey(item => item.SourceSnapshotId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LegacyImportChangeConfiguration : IEntityTypeConfiguration<LegacyImportChange>
{
    public void Configure(EntityTypeBuilder<LegacyImportChange> builder)
    {
        builder.ToTable("legacy_import_changes", table => table.HasCheckConstraint("ck_legacy_import_changes_source_non_empty", "btrim(domain) <> '' AND btrim(source_table) <> '' AND btrim(source_record_id) <> ''"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.RunId).HasColumnName("run_id").IsRequired();
        builder.Property(item => item.Domain).HasColumnName("domain").HasMaxLength(80).IsRequired();
        builder.Property(item => item.SourceTable).HasColumnName("source_table").HasMaxLength(120).IsRequired();
        builder.Property(item => item.SourceRecordId).HasColumnName("source_record_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.DisplayName).HasColumnName("display_name").HasMaxLength(200);
        builder.Property(item => item.ChangeKind).HasColumnName("change_kind").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(item => item.PreviousFingerprint).HasColumnName("previous_fingerprint").HasMaxLength(64);
        builder.Property(item => item.CurrentFingerprint).HasColumnName("current_fingerprint").HasMaxLength(64);
        builder.Property(item => item.ReviewReason).HasColumnName("review_reason").HasMaxLength(500).IsRequired();
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.HasIndex(item => new { item.RunId, item.Domain, item.SourceTable, item.SourceRecordId, item.ChangeKind }).IsUnique();
        builder.HasIndex(item => new { item.RunId, item.ChangeKind });
        builder.HasIndex(item => new { item.Domain, item.ChangeKind, item.CreatedAtUtc }).HasDatabaseName("ix_legacy_import_changes_domain_kind_created_r16");
        builder.HasIndex(item => new { item.ChangeKind, item.CreatedAtUtc }).HasDatabaseName("ix_legacy_import_changes_kind_created_r16");
        builder.HasOne(item => item.Run).WithMany(item => item.Changes).HasForeignKey(item => item.RunId).OnDelete(DeleteBehavior.Cascade);
    }
}
