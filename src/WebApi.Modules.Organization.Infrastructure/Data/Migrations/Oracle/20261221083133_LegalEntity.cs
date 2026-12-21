using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class LegalEntity : Migration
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

            migrationBuilder.AddColumn<int>(
                name: "Settings_MaxPositionPermissions",
                table: "organization_orgs",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 100);

            migrationBuilder.CreateTable(
                name: "organization_legal_entities",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    OrgId = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LegalNameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    LegalNameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    DisplayNameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    DisplayNameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    RegistrationNumber = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    TaxId = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    CountryCode = table.Column<string>(type: "NVARCHAR2(2)", maxLength: 2, nullable: true),
                    Address = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    Domains = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    PrimaryDomain = table.Column<string>(type: "NVARCHAR2(253)", maxLength: 253, nullable: true),
                    ResponsibleUnitId = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ResponsiblePersonId = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ResolvedPersonId = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ResolvedPersonName = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    ResolvedUnitId = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ResolvedIsOverride = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SignerUnitId = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SignerJson = table.Column<string>(type: "NVARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ContactEmail = table.Column<string>(type: "NVARCHAR2(254)", maxLength: 254, nullable: true),
                    ContactPhone = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: true),
                    PrivacyPolicyUrl = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    TermsUrl = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    DataDeletionUrl = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    UpdatedByIssuer = table.Column<string>(type: "NVARCHAR2(256)", maxLength: 256, nullable: false),
                    UpdatedBySubject = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_organization_legal_entities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "organization_legal_entity_audit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OrgId = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SeedId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    At = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    ByIssuer = table.Column<string>(type: "NVARCHAR2(256)", maxLength: 256, nullable: false),
                    BySubject = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: false),
                    ByName = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Changes = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_organization_legal_entity_audit", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_organization_legal_entities_OrgId",
                table: "organization_legal_entities",
                column: "OrgId");

            migrationBuilder.CreateIndex(
                name: "IX_organization_legal_entity_audit_SeedId_Version",
                table: "organization_legal_entity_audit",
                columns: new[] { "SeedId", "Version" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "organization_legal_entities");

            migrationBuilder.DropTable(
                name: "organization_legal_entity_audit");

            migrationBuilder.DropColumn(
                name: "Capabilities",
                table: "organization_tenant_links");

            migrationBuilder.DropColumn(
                name: "CollectionQuotaBytes",
                table: "organization_tenant_links");

            migrationBuilder.DropColumn(
                name: "DefaultVisibility",
                table: "organization_tenant_links");

            migrationBuilder.DropColumn(
                name: "Settings_MaxPositionPermissions",
                table: "organization_orgs");
        }
    }
}
