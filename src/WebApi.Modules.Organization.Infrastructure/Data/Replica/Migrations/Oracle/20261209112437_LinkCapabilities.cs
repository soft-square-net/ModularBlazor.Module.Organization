using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Replica.Migrations.Oracle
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
                type: "NVARCHAR2(2000)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "CollectionQuotaBytes",
                table: "organization_replica_links",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DecidedAt",
                table: "organization_replica_links",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultVisibility",
                table: "organization_replica_links",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RequestedAt",
                table: "organization_replica_links",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RevokedAt",
                table: "organization_replica_links",
                type: "TIMESTAMP(7) WITH TIME ZONE",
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
