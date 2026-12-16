using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class ImmutableAccountMovementLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE FUNCTION prevent_account_movement_mutation() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'Posted account movements are immutable; append a compensating movement.'; END; $$; CREATE TRIGGER trg_account_movements_immutable BEFORE UPDATE OR DELETE ON account_movements FOR EACH ROW EXECUTE FUNCTION prevent_account_movement_mutation();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_account_movements_immutable ON account_movements; DROP FUNCTION IF EXISTS prevent_account_movement_mutation();");
        }
    }
}
