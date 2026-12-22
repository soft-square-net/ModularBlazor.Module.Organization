using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Replica.Migrations.MySql
{
    /// <inheritdoc />
    public partial class LegalEntity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "organization_replica_legal_entity",
                columns: table => new
                {
                    SeedId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    OrgId = table.Column<Guid>(type: "char(36)", nullable: false),
                    LegalNameAr = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    LegalNameEn = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    DisplayNameAr = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    DisplayNameEn = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    RegistrationNumber = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    TaxId = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    CountryCode = table.Column<string>(type: "varchar(2)", maxLength: 2, nullable: true),
                    Address = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Domains = table.Column<string>(type: "longtext", nullable: false),
                    PrimaryDomain = table.Column<string>(type: "varchar(253)", maxLength: 253, nullable: true),
                    ResponsibleUnitId = table.Column<Guid>(type: "char(36)", nullable: true),
                    ResponsiblePersonId = table.Column<Guid>(type: "char(36)", nullable: true),
                    SignerUnitId = table.Column<Guid>(type: "char(36)", nullable: true),
                    SignerJson = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true),
                    ResolvedPersonId = table.Column<Guid>(type: "char(36)", nullable: true),
                    ResponsiblePersonName = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    ResolvedUnitId = table.Column<Guid>(type: "char(36)", nullable: true),
                    ResolvedIsOverride = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ContactEmail = table.Column<string>(type: "varchar(254)", maxLength: 254, nullable: true),
                    ContactPhone = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true),
                    PrivacyPolicyUrl = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    TermsUrl = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    DataDeletionUrl = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_organization_replica_legal_entity", x => x.SeedId);
                })
                .Annotation("MySQL:Charset", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "organization_replica_legal_entity");
        }
    }
}
