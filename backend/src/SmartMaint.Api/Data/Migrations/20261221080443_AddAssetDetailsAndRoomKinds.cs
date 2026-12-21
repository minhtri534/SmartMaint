using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAssetDetailsAndRoomKinds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "rooms",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "leased");

            migrationBuilder.AddColumn<int>(
                name: "affected_quantity",
                table: "cases",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "area_m2",
                table: "buildings",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "basement_floors",
                table: "buildings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "stair_count",
                table: "buildings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "year_in_use",
                table: "buildings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "install_date",
                table: "assets",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "model",
                table: "assets",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "photo_path",
                table: "assets",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "quantity",
                table: "assets",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "serial_number",
                table: "assets",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "specs",
                table: "assets",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "year_made",
                table: "assets",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tracking",
                table: "asset_types",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "item");

            migrationBuilder.AddColumn<decimal>(
                name: "area_m2",
                table: "asset_change_items",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "basement_floors",
                table: "asset_change_items",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "install_date",
                table: "asset_change_items",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "model",
                table: "asset_change_items",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "photo_path",
                table: "asset_change_items",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "quantity",
                table: "asset_change_items",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "room_kind",
                table: "asset_change_items",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "serial_number",
                table: "asset_change_items",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "specs",
                table: "asset_change_items",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "stair_count",
                table: "asset_change_items",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "year_in_use",
                table: "asset_change_items",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "year_made",
                table: "asset_change_items",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_rooms_kind",
                table: "rooms",
                sql: "kind IN ('leased', 'common', 'technical')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_buildings_area_m2",
                table: "buildings",
                sql: "area_m2 IS NULL OR area_m2 > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_buildings_basement_floors",
                table: "buildings",
                sql: "basement_floors IS NULL OR basement_floors BETWEEN 0 AND 10");

            migrationBuilder.AddCheckConstraint(
                name: "ck_buildings_stair_count",
                table: "buildings",
                sql: "stair_count IS NULL OR stair_count BETWEEN 0 AND 50");

            migrationBuilder.AddCheckConstraint(
                name: "ck_buildings_year_in_use",
                table: "buildings",
                sql: "year_in_use IS NULL OR year_in_use BETWEEN 1900 AND 2100");

            migrationBuilder.AddCheckConstraint(
                name: "ck_assets_quantity",
                table: "assets",
                sql: "quantity BETWEEN 1 AND 100000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_assets_year_made",
                table: "assets",
                sql: "year_made IS NULL OR year_made BETWEEN 1950 AND 2100");

            migrationBuilder.AddCheckConstraint(
                name: "ck_asset_types_tracking",
                table: "asset_types",
                sql: "tracking IN ('item', 'bulk')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_rooms_kind",
                table: "rooms");

            migrationBuilder.DropCheckConstraint(
                name: "ck_buildings_area_m2",
                table: "buildings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_buildings_basement_floors",
                table: "buildings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_buildings_stair_count",
                table: "buildings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_buildings_year_in_use",
                table: "buildings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_assets_quantity",
                table: "assets");

            migrationBuilder.DropCheckConstraint(
                name: "ck_assets_year_made",
                table: "assets");

            migrationBuilder.DropCheckConstraint(
                name: "ck_asset_types_tracking",
                table: "asset_types");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "affected_quantity",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "area_m2",
                table: "buildings");

            migrationBuilder.DropColumn(
                name: "basement_floors",
                table: "buildings");

            migrationBuilder.DropColumn(
                name: "stair_count",
                table: "buildings");

            migrationBuilder.DropColumn(
                name: "year_in_use",
                table: "buildings");

            migrationBuilder.DropColumn(
                name: "install_date",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "model",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "photo_path",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "quantity",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "serial_number",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "specs",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "year_made",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "tracking",
                table: "asset_types");

            migrationBuilder.DropColumn(
                name: "area_m2",
                table: "asset_change_items");

            migrationBuilder.DropColumn(
                name: "basement_floors",
                table: "asset_change_items");

            migrationBuilder.DropColumn(
                name: "install_date",
                table: "asset_change_items");

            migrationBuilder.DropColumn(
                name: "model",
                table: "asset_change_items");

            migrationBuilder.DropColumn(
                name: "photo_path",
                table: "asset_change_items");

            migrationBuilder.DropColumn(
                name: "quantity",
                table: "asset_change_items");

            migrationBuilder.DropColumn(
                name: "room_kind",
                table: "asset_change_items");

            migrationBuilder.DropColumn(
                name: "serial_number",
                table: "asset_change_items");

            migrationBuilder.DropColumn(
                name: "specs",
                table: "asset_change_items");

            migrationBuilder.DropColumn(
                name: "stair_count",
                table: "asset_change_items");

            migrationBuilder.DropColumn(
                name: "year_in_use",
                table: "asset_change_items");

            migrationBuilder.DropColumn(
                name: "year_made",
                table: "asset_change_items");
        }
    }
}
