using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Replica.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class LegalEntity : Migration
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

            migrationBuilder.CreateTable(
                name: "replica_legal_entity",
                schema: "organization",
                columns: table => new
                {
                    SeedId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OrgId = table.Column<Guid>(type: "uuid", nullable: false),
                    LegalNameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    LegalNameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DisplayNameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DisplayNameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    RegistrationNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    TaxId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Domains = table.Column<string>(type: "text", nullable: false),
                    PrimaryDomain = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: true),
                    ResponsibleUnitId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResponsiblePersonId = table.Column<Guid>(type: "uuid", nullable: true),
                    SignerUnitId = table.Column<Guid>(type: "uuid", nullable: true),
                    SignerJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ResolvedPersonId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResponsiblePersonName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ResolvedUnitId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolvedIsOverride = table.Column<bool>(type: "boolean", nullable: false),
                    ContactEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    ContactPhone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    PrivacyPolicyUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TermsUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DataDeletionUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_replica_legal_entity", x => x.SeedId);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "replica_legal_entity",
                schema: "organization");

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
                name: "FromDeploymentId",
                schema: "organization",
                table: "replica_links");

            migrationBuilder.DropColumn(
                name: "FromTenantId",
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
