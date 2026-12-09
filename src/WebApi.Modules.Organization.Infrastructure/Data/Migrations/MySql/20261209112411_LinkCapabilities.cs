using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class LinkCapabilities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Capabilities",
                table: "organization_tenant_links",
                type: "longtext",
                nullable: false);

            migrationBuilder.AddColumn<long>(
                name: "CollectionQuotaBytes",
                table: "organization_tenant_links",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultVisibility",
                table: "organization_tenant_links",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Capabilities",
                table: "organization_tenant_links");

            migrationBuilder.DropColumn(
                name: "CollectionQuotaBytes",
                table: "organization_tenant_links");

            migrationBuilder.DropColumn(
                name: "DefaultVisibility",
                table: "organization_tenant_links");
        }
    }
}
