using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Replica.Migrations.MySql
{
    /// <inheritdoc />
    public partial class LinkCapabilities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Capabilities",
                table: "organization_replica_links",
                type: "longtext",
                nullable: false);

            migrationBuilder.AddColumn<long>(
                name: "CollectionQuotaBytes",
                table: "organization_replica_links",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DecidedAt",
                table: "organization_replica_links",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultVisibility",
                table: "organization_replica_links",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RequestedAt",
                table: "organization_replica_links",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "RevokedAt",
                table: "organization_replica_links",
                type: "datetime(6)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Capabilities",
                table: "organization_replica_links");

            migrationBuilder.DropColumn(
                name: "CollectionQuotaBytes",
                table: "organization_replica_links");

            migrationBuilder.DropColumn(
                name: "DecidedAt",
                table: "organization_replica_links");

            migrationBuilder.DropColumn(
                name: "DefaultVisibility",
                table: "organization_replica_links");

            migrationBuilder.DropColumn(
                name: "RequestedAt",
                table: "organization_replica_links");

            migrationBuilder.DropColumn(
                name: "RevokedAt",
                table: "organization_replica_links");
        }
    }
}
