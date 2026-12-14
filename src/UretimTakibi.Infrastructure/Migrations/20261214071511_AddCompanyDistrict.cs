using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyDistrict : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "District",
                schema: "erp",
                table: "Companies",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "District",
                schema: "erp",
                table: "Companies");
        }
    }
}
