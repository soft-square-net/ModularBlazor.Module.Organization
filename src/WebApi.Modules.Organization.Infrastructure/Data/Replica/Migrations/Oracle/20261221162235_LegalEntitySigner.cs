using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Data.Replica.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class LegalEntitySigner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SignerJson",
                table: "organization_replica_legal_entity",
                type: "NVARCHAR2(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SignerUnitId",
                table: "organization_replica_legal_entity",
                type: "RAW(16)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SignerJson",
                table: "organization_replica_legal_entity");

            migrationBuilder.DropColumn(
                name: "SignerUnitId",
                table: "organization_replica_legal_entity");
        }
    }
}
