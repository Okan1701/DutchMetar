using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DutchMetar.Core.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class RenameMetarCeilingsToCloudLayers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MetarCeilings_Metars_MetarId",
                table: "MetarCeilings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MetarCeilings",
                table: "MetarCeilings");

            migrationBuilder.RenameTable(
                name: "MetarCeilings",
                newName: "MetarCloudLayers");

            migrationBuilder.RenameIndex(
                name: "IX_MetarCeilings_MetarId",
                table: "MetarCloudLayers",
                newName: "IX_MetarCloudLayers_MetarId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MetarCloudLayers",
                table: "MetarCloudLayers",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_MetarCloudLayers_Metars_MetarId",
                table: "MetarCloudLayers",
                column: "MetarId",
                principalTable: "Metars",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MetarCloudLayers_Metars_MetarId",
                table: "MetarCloudLayers");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MetarCloudLayers",
                table: "MetarCloudLayers");

            migrationBuilder.RenameTable(
                name: "MetarCloudLayers",
                newName: "MetarCeilings");

            migrationBuilder.RenameIndex(
                name: "IX_MetarCloudLayers_MetarId",
                table: "MetarCeilings",
                newName: "IX_MetarCeilings_MetarId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MetarCeilings",
                table: "MetarCeilings",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_MetarCeilings_Metars_MetarId",
                table: "MetarCeilings",
                column: "MetarId",
                principalTable: "Metars",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
