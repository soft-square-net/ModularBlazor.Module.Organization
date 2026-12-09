using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Replica.Migrations.PostgreSql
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
                table: "replica_links",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "CollectionQuotaBytes",
                schema: "organization",
                table: "replica_links",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DecidedAt",
                schema: "organization",
                table: "replica_links",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultVisibility",
                schema: "organization",
                table: "replica_links",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RequestedAt",
                schema: "organization",
                table: "replica_links",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RevokedAt",
                schema: "organization",
                table: "replica_links",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Capabilities",
                schema: "organization",
                table: "replica_links");

            migrationBuilder.DropColumn(
                name: "CollectionQuotaBytes",
                schema: "organization",
                table: "replica_links");

            migrationBuilder.DropColumn(
                name: "DecidedAt",
                schema: "organization",
                table: "replica_links");

            migrationBuilder.DropColumn(
                name: "DefaultVisibility",
                schema: "organization",
                table: "replica_links");

            migrationBuilder.DropColumn(
                name: "RequestedAt",
                schema: "organization",
                table: "replica_links");

            migrationBuilder.DropColumn(
                name: "RevokedAt",
                schema: "organization",
                table: "replica_links");
        }
    }
}
