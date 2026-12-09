using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Replica.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class LinkTenantIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FromDeploymentId",
                schema: "organization",
                table: "replica_links",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FromTenantId",
                schema: "organization",
                table: "replica_links",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ToDeploymentId",
                schema: "organization",
                table: "replica_links",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ToTenantId",
                schema: "organization",
                table: "replica_links",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FromDeploymentId",
                schema: "organization",
                table: "replica_links");

            migrationBuilder.DropColumn(
                name: "FromTenantId",
                schema: "organization",
                table: "replica_links");

            migrationBuilder.DropColumn(
                name: "ToDeploymentId",
                schema: "organization",
                table: "replica_links");

            migrationBuilder.DropColumn(
                name: "ToTenantId",
                schema: "organization",
                table: "replica_links");
        }
    }
}
