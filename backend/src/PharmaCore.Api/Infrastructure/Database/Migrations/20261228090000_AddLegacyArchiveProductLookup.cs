using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PharmaCore.Api.Infrastructure.Database;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations;

[DbContext(typeof(PharmaCoreDbContext))]
[Migration("20261228090000_AddLegacyArchiveProductLookup")]
public sealed class AddLegacyArchiveProductLookup : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE INDEX ix_legacy_archive_rows_product_lookup ON legacy_archive_rows (source_snapshot_id, source_table, (data_json ->> 'product_id'), row_ordinal);");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP INDEX IF EXISTS ix_legacy_archive_rows_product_lookup;");
    }
}
