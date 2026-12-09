using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class LinkCapabilities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Capabilities",
                schema: "organization",
                table: "tenant_links",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "CollectionQuotaBytes",
                schema: "organization",
                table: "tenant_links",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultVisibility",
                schema: "organization",
                table: "tenant_links",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Capabilities",
                schema: "organization",
                table: "tenant_links");

            migrationBuilder.DropColumn(
                name: "CollectionQuotaBytes",
                schema: "organization",
                table: "tenant_links");

            migrationBuilder.DropColumn(
                name: "DefaultVisibility",
                schema: "organization",
                table: "tenant_links");
        }
    }
}
