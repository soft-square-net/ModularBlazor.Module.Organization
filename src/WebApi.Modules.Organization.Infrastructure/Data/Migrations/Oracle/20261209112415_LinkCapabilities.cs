using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Migrations.Oracle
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
                type: "NVARCHAR2(2000)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "CollectionQuotaBytes",
                table: "organization_tenant_links",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultVisibility",
                table: "organization_tenant_links",
                type: "NVARCHAR2(20)",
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
