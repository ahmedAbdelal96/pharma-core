using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class RemovePhysicalEmployeeJobXmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "xmin", table: "employee_jobs");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(name: "xmin", table: "employee_jobs", type: "xid", rowVersion: true, nullable: false);
        }
    }
}
