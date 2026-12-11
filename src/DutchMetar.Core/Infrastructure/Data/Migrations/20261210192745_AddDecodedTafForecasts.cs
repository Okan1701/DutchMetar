using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DutchMetar.Core.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDecodedTafForecasts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tafs_AirportId",
                table: "Tafs");

            migrationBuilder.AddColumn<bool>(
                name: "IsAmended",
                table: "Tafs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsCorrected",
                table: "Tafs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsNil",
                table: "Tafs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ValidFrom",
                table: "Tafs",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ValidTo",
                table: "Tafs",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TafForecasts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TafId = table.Column<int>(type: "int", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    IsHeaderSegment = table.Column<bool>(type: "bit", nullable: false),
                    ForecastType = table.Column<int>(type: "int", nullable: false),
                    ProbabilityPercent = table.Column<int>(type: "int", nullable: true),
                    ValidFrom = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ValidTo = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsCavok = table.Column<bool>(type: "bit", nullable: false),
                    NoCloudsDetected = table.Column<bool>(type: "bit", nullable: false),
                    WindDirection = table.Column<int>(type: "int", nullable: true),
                    WindSpeedKnots = table.Column<int>(type: "int", nullable: true),
                    WindSpeedGustsKnots = table.Column<int>(type: "int", nullable: true),
                    VisibilityMeters = table.Column<int>(type: "int", nullable: true),
                    WeatherTokens = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastUpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TafForecasts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TafForecasts_Tafs_TafId",
                        column: x => x.TafId,
                        principalTable: "Tafs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TafForecastCloudLayers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TafForecastId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Height = table.Column<int>(type: "int", nullable: false),
                    IsCumulonimbus = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastUpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TafForecastCloudLayers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TafForecastCloudLayers_TafForecasts_TafForecastId",
                        column: x => x.TafForecastId,
                        principalTable: "TafForecasts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tafs_AirportId_IssuedAt",
                table: "Tafs",
                columns: new[] { "AirportId", "IssuedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TafForecastCloudLayers_TafForecastId",
                table: "TafForecastCloudLayers",
                column: "TafForecastId");

            migrationBuilder.CreateIndex(
                name: "IX_TafForecasts_TafId_Sequence",
                table: "TafForecasts",
                columns: new[] { "TafId", "Sequence" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TafForecastCloudLayers");

            migrationBuilder.DropTable(
                name: "TafForecasts");

            migrationBuilder.DropIndex(
                name: "IX_Tafs_AirportId_IssuedAt",
                table: "Tafs");

            migrationBuilder.DropColumn(
                name: "IsAmended",
                table: "Tafs");

            migrationBuilder.DropColumn(
                name: "IsCorrected",
                table: "Tafs");

            migrationBuilder.DropColumn(
                name: "IsNil",
                table: "Tafs");

            migrationBuilder.DropColumn(
                name: "ValidFrom",
                table: "Tafs");

            migrationBuilder.DropColumn(
                name: "ValidTo",
                table: "Tafs");

            migrationBuilder.CreateIndex(
                name: "IX_Tafs_AirportId",
                table: "Tafs",
                column: "AirportId");
        }
    }
}
