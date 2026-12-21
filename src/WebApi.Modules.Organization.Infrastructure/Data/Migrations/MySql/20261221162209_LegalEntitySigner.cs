using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class LegalEntitySigner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SignerJson",
                table: "organization_legal_entities",
                type: "longtext",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SignerUnitId",
                table: "organization_legal_entities",
                type: "char(36)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SignerJson",
                table: "organization_legal_entities");

            migrationBuilder.DropColumn(
                name: "SignerUnitId",
                table: "organization_legal_entities");
        }
    }
}
