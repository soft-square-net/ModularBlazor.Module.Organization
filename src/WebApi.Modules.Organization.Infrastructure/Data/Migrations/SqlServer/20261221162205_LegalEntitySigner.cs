using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class LegalEntitySigner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SignerJson",
                schema: "organization",
                table: "legal_entities",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SignerUnitId",
                schema: "organization",
                table: "legal_entities",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SignerJson",
                schema: "organization",
                table: "legal_entities");

            migrationBuilder.DropColumn(
                name: "SignerUnitId",
                schema: "organization",
                table: "legal_entities");
        }
    }
}
