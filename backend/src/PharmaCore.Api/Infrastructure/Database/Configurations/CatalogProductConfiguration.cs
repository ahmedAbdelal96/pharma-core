using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class CatalogProductConfiguration : IEntityTypeConfiguration<CatalogProduct>
{
    public void Configure(EntityTypeBuilder<CatalogProduct> builder)
    {
        builder.ToTable("catalog_products", table =>
        {
            table.HasCheckConstraint("ck_catalog_products_name_ar_non_empty", "btrim(name_ar) <> ''");
            table.HasCheckConstraint("ck_catalog_products_lifecycle_valid", "lifecycle IN ('Draft', 'Active', 'Retired')");
            table.HasCheckConstraint("ck_catalog_products_unit_evidence_valid", "unit_evidence_status IN ('Unresolved', 'Approved')");
            table.HasCheckConstraint("ck_catalog_products_legacy_operational_status_valid", "legacy_operational_status IN ('UNASSESSED', 'READY', 'REVIEW', 'INACTIVE', 'MANUAL')");
        });

        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.LegacySourceSystem).HasColumnName("legacy_source_system").HasMaxLength(100);
        builder.Property(item => item.LegacySourceTable).HasColumnName("legacy_source_table").HasMaxLength(100);
        builder.Property(item => item.LegacySourceId).HasColumnName("legacy_source_id").HasMaxLength(100);
        builder.Property(item => item.NameAr).HasColumnName("name_ar").HasMaxLength(200).IsRequired();
        builder.Property(item => item.NameEn).HasColumnName("name_en").HasMaxLength(200);
        builder.Property(item => item.ScientificNameCandidate).HasColumnName("scientific_name_candidate").HasMaxLength(200);
        builder.Property(item => item.DosageFormCode).HasColumnName("dosage_form_code").HasMaxLength(40);
        builder.Property(item => item.AlternativeDataStatus).HasColumnName("alternative_data_status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(AlternativeDataStatus.Undocumented).IsRequired();
        builder.Property(item => item.AlternativeDataVerifiedByUserId).HasColumnName("alternative_data_verified_by_user_id");
        builder.Property(item => item.AlternativeDataVerifiedAtUtc).HasColumnName("alternative_data_verified_at_utc");
        builder.Property(item => item.Notes).HasColumnName("notes").HasMaxLength(2000);
        builder.Property(item => item.IsExpiryTracked).HasColumnName("is_expiry_tracked").HasDefaultValue(true).IsRequired();
        builder.Property(item => item.Lifecycle).HasColumnName("lifecycle").HasConversion<string>().HasMaxLength(20).HasDefaultValue(ProductLifecycle.Active).HasSentinel(ProductLifecycle.Active).IsRequired();
        builder.Property(item => item.LegacyActiveRaw).HasColumnName("legacy_active_raw").HasMaxLength(50);
        builder.Property(item => item.LegacyDeletedRaw).HasColumnName("legacy_deleted_raw").HasMaxLength(50);
        builder.Property(item => item.LegacyProductDrugRaw).HasColumnName("legacy_product_drug_raw").HasMaxLength(50);
        builder.Property(item => item.LegacyProductHasExpireRaw).HasColumnName("legacy_product_has_expire_raw").HasMaxLength(50);
        builder.Property(item => item.LegacyAmountZeroRaw).HasColumnName("legacy_amount_zero_raw").HasMaxLength(50);
        builder.Property(item => item.LegacyProductMinusRaw).HasColumnName("legacy_product_minus_raw").HasMaxLength(50);
        builder.Property(item => item.LegacyProductMadeRaw).HasColumnName("legacy_product_made_raw").HasMaxLength(50);
        builder.Property(item => item.LegacyPrintBarcodeFlagRaw).HasColumnName("legacy_print_barcode_flag_raw").HasMaxLength(50);
        builder.Property(item => item.LegacyOperationalStatus).HasColumnName("legacy_operational_status").HasMaxLength(20).HasDefaultValue("UNASSESSED").IsRequired();
        builder.Property(item => item.LegacyOperationalReviewReason).HasColumnName("legacy_operational_review_reason").HasMaxLength(1000);
        builder.Property(item => item.LegacyUnit1Raw).HasColumnName("legacy_unit1_raw").HasMaxLength(100);
        builder.Property(item => item.LegacyUnit2Raw).HasColumnName("legacy_unit2_raw").HasMaxLength(100);
        builder.Property(item => item.LegacyUnit3Raw).HasColumnName("legacy_unit3_raw").HasMaxLength(100);
        builder.Property(item => item.LegacyUnit1Part2Raw).HasColumnName("legacy_unit1_part2_raw").HasMaxLength(100);
        builder.Property(item => item.LegacyUnit1Part3Raw).HasColumnName("legacy_unit1_part3_raw").HasMaxLength(100);
        builder.Property(item => item.LegacySaleUnitRaw).HasColumnName("legacy_sale_unit_raw").HasMaxLength(100);
        builder.Property(item => item.LegacyUnit1SaleRaw).HasColumnName("legacy_unit1_sale_raw").HasMaxLength(100);
        builder.Property(item => item.LegacyUnit1NameCandidate).HasColumnName("legacy_unit1_name_candidate").HasMaxLength(200);
        builder.Property(item => item.LegacyUnit2NameCandidate).HasColumnName("legacy_unit2_name_candidate").HasMaxLength(200);
        builder.Property(item => item.LegacyUnit3NameCandidate).HasColumnName("legacy_unit3_name_candidate").HasMaxLength(200);
        builder.Property(item => item.LegacyCompanyNameArCandidate).HasColumnName("legacy_company_name_ar_candidate").HasMaxLength(200);
        builder.Property(item => item.LegacyCompanyNameEnCandidate).HasColumnName("legacy_company_name_en_candidate").HasMaxLength(200);
        builder.Property(item => item.LegacyGroupNameArCandidate).HasColumnName("legacy_group_name_ar_candidate").HasMaxLength(200);
        builder.Property(item => item.LegacyGroupNameEnCandidate).HasColumnName("legacy_group_name_en_candidate").HasMaxLength(200);
        builder.Property(item => item.LegacyDescriptionNameArCandidate).HasColumnName("legacy_description_name_ar_candidate").HasMaxLength(200);
        builder.Property(item => item.LegacyDescriptionNameEnCandidate).HasColumnName("legacy_description_name_en_candidate").HasMaxLength(200);
        builder.Property(item => item.LegacySellPriceCandidate).HasColumnName("legacy_sell_price_candidate").HasMaxLength(100);
        builder.Property(item => item.LegacyBuyPriceCandidate).HasColumnName("legacy_buy_price_candidate").HasMaxLength(100);
        builder.Property(item => item.LegacyTaxPriceCandidate).HasColumnName("legacy_tax_price_candidate").HasMaxLength(100);
        builder.Property(item => item.LegacyUnit2SellPriceCandidate).HasColumnName("legacy_unit2_sell_price_candidate").HasMaxLength(100);
        builder.Property(item => item.LegacyUnit3SellPriceCandidate).HasColumnName("legacy_unit3_sell_price_candidate").HasMaxLength(100);
        builder.Property(item => item.UnitEvidenceStatus).HasColumnName("unit_evidence_status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(UnitEvidenceStatus.Unresolved).IsRequired();
        builder.Property(item => item.LegacyCompanyId).HasColumnName("legacy_company_id");
        builder.Property(item => item.LegacyGroupId).HasColumnName("legacy_group_id");
        builder.Property(item => item.LegacyDescriptionId).HasColumnName("legacy_description_id");
        builder.Property(item => item.LegacyDoseId).HasColumnName("legacy_dose_id");
        builder.Property(item => item.LegacySiteId).HasColumnName("legacy_site_id");
        builder.Property(item => item.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(item => item.UpdatedByUserId).HasColumnName("updated_by_user_id");
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();

        builder.HasIndex(item => new { item.LegacySourceSystem, item.LegacySourceTable, item.LegacySourceId }).IsUnique().HasFilter("legacy_source_system IS NOT NULL AND legacy_source_table IS NOT NULL AND legacy_source_id IS NOT NULL");
        builder.HasIndex(item => item.NameAr);
        builder.HasIndex(item => item.NameEn);
        builder.HasIndex(item => item.Lifecycle);
        builder.HasIndex(item => new { item.AlternativeDataStatus, item.DosageFormCode });
        builder.HasIndex(item => item.LegacySourceId).HasDatabaseName("ix_catalog_products_legacy_source_id");
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}
