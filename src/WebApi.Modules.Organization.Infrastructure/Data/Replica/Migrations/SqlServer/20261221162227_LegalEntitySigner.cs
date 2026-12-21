using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Replica.Migrations.SqlServer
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
                table: "replica_legal_entity",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SignerUnitId",
                schema: "organization",
                table: "replica_legal_entity",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SignerJson",
                schema: "organization",
                table: "replica_legal_entity");

            migrationBuilder.DropColumn(
                name: "SignerUnitId",
                schema: "organization",
                table: "replica_legal_entity");
        }
    }
}
