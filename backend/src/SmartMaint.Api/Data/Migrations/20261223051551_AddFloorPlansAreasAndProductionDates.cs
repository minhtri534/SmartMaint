using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFloorPlansAreasAndProductionDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "area_m2",
                table: "rooms",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "plan_path",
                table: "floors",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "production_date",
                table: "assets",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "production_date",
                table: "asset_change_items",
                type: "date",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_rooms_area_m2",
                table: "rooms",
                sql: "area_m2 IS NULL OR area_m2 > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_assets_production_date",
                table: "assets",
                sql: "production_date IS NULL OR production_date >= DATE '1950-01-01'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_rooms_area_m2",
                table: "rooms");

            migrationBuilder.DropCheckConstraint(
                name: "ck_assets_production_date",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "area_m2",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "plan_path",
                table: "floors");

            migrationBuilder.DropColumn(
                name: "production_date",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "production_date",
                table: "asset_change_items");
        }
    }
}
