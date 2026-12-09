using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Replica.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class LinkTenantIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FromDeploymentId",
                table: "organization_replica_links",
                type: "NVARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FromTenantId",
                table: "organization_replica_links",
                type: "NVARCHAR2(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ToDeploymentId",
                table: "organization_replica_links",
                type: "NVARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ToTenantId",
                table: "organization_replica_links",
                type: "NVARCHAR2(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FromDeploymentId",
                table: "organization_replica_links");

            migrationBuilder.DropColumn(
                name: "FromTenantId",
                table: "organization_replica_links");

            migrationBuilder.DropColumn(
                name: "ToDeploymentId",
                table: "organization_replica_links");

            migrationBuilder.DropColumn(
                name: "ToTenantId",
                table: "organization_replica_links");
        }
    }
}
