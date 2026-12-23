using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <summary>
    /// Team note 23/12, step 2 of 2: "year made" became the production date. A year without a day cannot be one, so it moves
    /// to the asset's specs ("Year made: 2022"). Run it only once the API that no longer reads year_made is live. Down brings
    /// the years back from the specs.
    /// </summary>
    public partial class DropYearMade : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var table in new[] { "assets", "asset_change_items" })
            {
                migrationBuilder.Sql($"""
                    UPDATE {table}
                    SET specs = COALESCE(specs, '[]'::jsonb)
                                || jsonb_build_array(jsonb_build_object('Name', 'Year made', 'Value', year_made::text))
                    WHERE year_made IS NOT NULL;
                    """);
            }

            migrationBuilder.DropCheckConstraint(
                name: "ck_assets_year_made",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "year_made",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "year_made",
                table: "asset_change_items");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "year_made",
                table: "assets",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "year_made",
                table: "asset_change_items",
                type: "integer",
                nullable: true);

            foreach (var table in new[] { "assets", "asset_change_items" })
            {
                migrationBuilder.Sql($"""
                    UPDATE {table} t
                    SET year_made = (y.row ->> 'Value')::int,
                        specs = (SELECT COALESCE(jsonb_agg(e), '[]'::jsonb) FROM jsonb_array_elements(t.specs) e WHERE e ->> 'Name' <> 'Year made')
                    FROM (SELECT x.id, e AS row FROM {table} x, jsonb_array_elements(x.specs) e
                          WHERE e ->> 'Name' = 'Year made' AND e ->> 'Value' ~ '^[0-9][0-9][0-9][0-9]$') y
                    WHERE y.id = t.id;
                    """);
            }

            migrationBuilder.AddCheckConstraint(
                name: "ck_assets_year_made",
                table: "assets",
                sql: "year_made IS NULL OR year_made BETWEEN 1950 AND 2100");
        }
    }
}
