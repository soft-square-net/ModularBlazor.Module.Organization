using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Migrations.PostgreSql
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

            migrationBuilder.AddColumn<int>(
                name: "Settings_MaxPositionPermissions",
                schema: "organization",
                table: "orgs",
                type: "integer",
                nullable: false,
                defaultValue: 100);

            migrationBuilder.CreateTable(
                name: "legal_entities",
                schema: "organization",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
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
                    ResolvedPersonId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolvedPersonName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ResolvedUnitId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolvedIsOverride = table.Column<bool>(type: "boolean", nullable: false),
                    SignerUnitId = table.Column<Guid>(type: "uuid", nullable: true),
                    SignerJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ContactEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    ContactPhone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    PrivacyPolicyUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TermsUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DataDeletionUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedByIssuer = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    UpdatedBySubject = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legal_entities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "legal_entity_audit",
                schema: "organization",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrgId = table.Column<Guid>(type: "uuid", nullable: false),
                    SeedId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ByIssuer = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    BySubject = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Changes = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legal_entity_audit", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_legal_entities_OrgId",
                schema: "organization",
                table: "legal_entities",
                column: "OrgId");

            migrationBuilder.CreateIndex(
                name: "IX_legal_entity_audit_SeedId_Version",
                schema: "organization",
                table: "legal_entity_audit",
                columns: new[] { "SeedId", "Version" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "legal_entities",
                schema: "organization");

            migrationBuilder.DropTable(
                name: "legal_entity_audit",
                schema: "organization");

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

            migrationBuilder.DropColumn(
                name: "Settings_MaxPositionPermissions",
                schema: "organization",
                table: "orgs");
        }
    }
}
