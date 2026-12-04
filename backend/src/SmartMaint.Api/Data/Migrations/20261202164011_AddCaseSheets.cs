using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <summary>
    /// Database cleanup phase 2 (02/12), step 1 of 2, "expand": safe while the API deployed before still runs. Five tables take
    /// over 18 columns of the wide cases table (alerts, outside-party requests, "not fixed" reports, incident reports,
    /// ratings) and get a copy of their values. Nothing is dropped here: DropCaseSheetColumns does that.
    /// </summary>
    public partial class AddCaseSheets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "case_alerts",
                columns: table => new
                {
                    case_id = table.Column<long>(type: "bigint", nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_case_alerts", x => new { x.case_id, x.kind });
                    table.CheckConstraint("ck_case_alerts_kind", "kind IN ('sla_warning', 'sla_overdue', 'accept_reminder', 'backup_alert', 'manager_alert')");
                    table.ForeignKey(
                        name: "fk_case_alerts_cases_case_id",
                        column: x => x.case_id,
                        principalTable: "cases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "case_not_fixed_reports",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    case_id = table.Column<long>(type: "bigint", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    reported_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    answer = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    answer_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    answered_by_id = table.Column<long>(type: "bigint", nullable: true),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_case_not_fixed_reports", x => x.id);
                    table.CheckConstraint("ck_case_not_fixed_reports_answer", "answer IN ('reopened', 'declined')");
                    table.CheckConstraint("ck_case_not_fixed_reports_answered", "(answer IS NULL) = (answered_at IS NULL)");
                    table.ForeignKey(
                        name: "fk_case_not_fixed_reports_cases_case_id",
                        column: x => x.case_id,
                        principalTable: "cases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_case_not_fixed_reports_staff_answered_by_id",
                        column: x => x.answered_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "case_outside_requests",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    case_id = table.Column<long>(type: "bigint", nullable: false),
                    requested_by_id = table.Column<long>(type: "bigint", nullable: true),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    handed_over_by_id = table.Column<long>(type: "bigint", nullable: true),
                    handed_over_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_case_outside_requests", x => x.id);
                    table.CheckConstraint("ck_case_outside_requests_moment", "requested_at IS NOT NULL OR handed_over_at IS NOT NULL");
                    table.CheckConstraint("ck_case_outside_requests_request", "requested_at IS NULL OR (description IS NOT NULL AND reason IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_case_outside_requests_cases_case_id",
                        column: x => x.case_id,
                        principalTable: "cases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_case_outside_requests_staff_handed_over_by_id",
                        column: x => x.handed_over_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_case_outside_requests_technicians_requested_by_id",
                        column: x => x.requested_by_id,
                        principalTable: "technicians",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "case_ratings",
                columns: table => new
                {
                    case_id = table.Column<long>(type: "bigint", nullable: false),
                    stars = table.Column<int>(type: "integer", nullable: false),
                    comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    rated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_case_ratings", x => x.case_id);
                    table.CheckConstraint("ck_case_ratings_stars", "stars BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "fk_case_ratings_cases_case_id",
                        column: x => x.case_id,
                        principalTable: "cases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "incident_reports",
                columns: table => new
                {
                    case_id = table.Column<long>(type: "bigint", nullable: false),
                    damage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    lessons = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    follow_up = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    reported_by_id = table.Column<long>(type: "bigint", nullable: true),
                    reported_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_incident_reports", x => x.case_id);
                    table.CheckConstraint("ck_incident_reports_follow_up", "follow_up IN ('none', 'preventive_plan', 'replacement_review')");
                    table.ForeignKey(
                        name: "fk_incident_reports_cases_case_id",
                        column: x => x.case_id,
                        principalTable: "cases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_incident_reports_staff_reported_by_id",
                        column: x => x.reported_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_case_not_fixed_reports_answered_by_id",
                table: "case_not_fixed_reports",
                column: "answered_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_case_not_fixed_reports_case_id",
                table: "case_not_fixed_reports",
                column: "case_id");

            migrationBuilder.CreateIndex(
                name: "ix_case_not_fixed_reports_open",
                table: "case_not_fixed_reports",
                column: "case_id",
                unique: true,
                filter: "answer IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_case_outside_requests_case_id",
                table: "case_outside_requests",
                column: "case_id");

            migrationBuilder.CreateIndex(
                name: "ix_case_outside_requests_handed_over_by_id",
                table: "case_outside_requests",
                column: "handed_over_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_case_outside_requests_requested_by_id",
                table: "case_outside_requests",
                column: "requested_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_incident_reports_reported_by_id",
                table: "incident_reports",
                column: "reported_by_id");

            // CONVENTIONS.md 4: every table has RLS on, no policy.
            migrationBuilder.Sql("""
                ALTER TABLE case_alerts ENABLE ROW LEVEL SECURITY;
                ALTER TABLE case_outside_requests ENABLE ROW LEVEL SECURITY;
                ALTER TABLE case_not_fixed_reports ENABLE ROW LEVEL SECURITY;
                ALTER TABLE incident_reports ENABLE ROW LEVEL SECURITY;
                ALTER TABLE case_ratings ENABLE ROW LEVEL SECURITY;
                """);

            CreateCopiedTable(migrationBuilder);
            CopyToSheets(migrationBuilder);
            RememberCopied(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Both ways first, so what either API wrote meanwhile is back in the columns. One thing has no column: an answered
            // "not fixed" report and all but the latest request / first hand-over of a case.
            CopyToSheets(migrationBuilder);
            CopyToCases(migrationBuilder);
            migrationBuilder.Sql("DROP TABLE case_sheets_copied;");

            migrationBuilder.DropTable(
                name: "case_alerts");

            migrationBuilder.DropTable(
                name: "case_not_fixed_reports");

            migrationBuilder.DropTable(
                name: "case_outside_requests");

            migrationBuilder.DropTable(
                name: "case_ratings");

            migrationBuilder.DropTable(
                name: "incident_reports");
        }

        /// <summary>
        /// A helper table for the time between the two migrations: the values that were copied and that the API deployed
        /// before may still set, change or clear. DropCaseSheetColumns compares them with the columns, so it applies only
        /// what that API did and leaves alone what the new API did in the new tables. It is not in the EF model.
        /// </summary>
        internal static void CreateCopiedTable(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("""
                CREATE TABLE case_sheets_copied (
                    case_id                 bigint PRIMARY KEY REFERENCES cases (id) ON DELETE CASCADE,
                    sla_warned_at           timestamptz,
                    sla_overdue_notified_at timestamptz,
                    accept_reminded_at      timestamptz,
                    backup_alerted_at       timestamptz,
                    manager_alerted_at      timestamptz,
                    not_fixed_at            timestamptz
                );
                ALTER TABLE case_sheets_copied ENABLE ROW LEVEL SECURITY;
                """);

        internal static void RememberCopied(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("""
                DELETE FROM case_sheets_copied;
                INSERT INTO case_sheets_copied
                SELECT id, sla_warned_at, sla_overdue_notified_at, accept_reminded_at, backup_alerted_at, manager_alerted_at, not_fixed_at
                FROM cases
                WHERE num_nonnulls(sla_warned_at, sla_overdue_notified_at, accept_reminded_at, backup_alerted_at,
                                   manager_alerted_at, not_fixed_at) > 0;
                """);

        /// <summary>The five alert columns as rows: the value now, and the value copied last time.</summary>
        private const string Alerts = """
            SELECT c.id AS case_id, v.kind, v.now_at, v.copied_at
            FROM cases AS c
            LEFT JOIN case_sheets_copied AS s ON s.case_id = c.id
            CROSS JOIN LATERAL (VALUES
                ('sla_warning',     c.sla_warned_at,           s.sla_warned_at),
                ('sla_overdue',     c.sla_overdue_notified_at, s.sla_overdue_notified_at),
                ('accept_reminder', c.accept_reminded_at,      s.accept_reminded_at),
                ('backup_alert',    c.backup_alerted_at,       s.backup_alerted_at),
                ('manager_alert',   c.manager_alerted_at,      s.manager_alerted_at)
            ) AS v(kind, now_at, copied_at)
            WHERE v.now_at IS DISTINCT FROM v.copied_at
            """;

        /// <summary>
        /// The columns of cases to the new tables. Run again by DropCaseSheetColumns for what the API deployed before wrote
        /// in between; running it twice adds nothing twice.
        /// </summary>
        internal static void CopyToSheets(MigrationBuilder migrationBuilder)
        {
            // Nobody writes a case while the values move (released when the migration ends).
            migrationBuilder.Sql("LOCK TABLE cases IN SHARE ROW EXCLUSIVE MODE;");

            // Alerts: the ones sent, and the ones cleared, since the last copy.
            migrationBuilder.Sql($"""
                INSERT INTO case_alerts (case_id, kind, sent_at)
                SELECT x.case_id, x.kind, x.now_at
                FROM ({Alerts}) AS x
                WHERE x.now_at IS NOT NULL
                ON CONFLICT (case_id, kind) DO UPDATE SET sent_at = GREATEST(case_alerts.sent_at, EXCLUDED.sent_at);

                DELETE FROM case_alerts AS a
                USING ({Alerts}) AS x
                WHERE a.case_id = x.case_id AND a.kind = x.kind AND x.now_at IS NULL AND a.sent_at = x.copied_at;
                """);

            // Outside parties. The time is the key: a request (or a hand-over) that is there already is not copied again.
            // Who did it is read from the history row written at the same moment, when there is one.
            migrationBuilder.Sql("""
                INSERT INTO case_outside_requests (case_id, requested_by_id, description, reason, requested_at)
                SELECT c.id,
                       (SELECT h.changed_by_id
                        FROM case_status_history h JOIN technicians t ON t.id = h.changed_by_id
                        WHERE h.case_id = c.id AND h.changed_at = c.assessed_at
                        LIMIT 1),
                       COALESCE(c.assessment_condition, ''), COALESCE(c.assessment_cause, ''), c.assessed_at
                FROM cases AS c
                WHERE c.assessed_at IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM case_outside_requests r WHERE r.case_id = c.id AND r.requested_at = c.assessed_at);

                -- a hand-over answers the request before it
                UPDATE case_outside_requests AS r
                SET handed_over_at = c.outsourced_at,
                    handed_over_by_id = (SELECT h.changed_by_id
                                         FROM case_status_history h JOIN staff s ON s.id = h.changed_by_id
                                         WHERE h.case_id = c.id AND h.changed_at = c.outsourced_at
                                         LIMIT 1)
                FROM cases AS c
                WHERE c.id = r.case_id AND c.outsourced_at IS NOT NULL AND r.handed_over_at IS NULL
                  AND r.id = (SELECT x.id FROM case_outside_requests x
                              WHERE x.case_id = c.id AND x.requested_at <= c.outsourced_at
                              ORDER BY x.requested_at DESC, x.id DESC
                              LIMIT 1)
                  AND NOT EXISTS (SELECT 1 FROM case_outside_requests x WHERE x.case_id = c.id AND x.handed_over_at = c.outsourced_at);

                -- or stands alone
                INSERT INTO case_outside_requests (case_id, handed_over_by_id, handed_over_at)
                SELECT c.id,
                       (SELECT h.changed_by_id
                        FROM case_status_history h JOIN staff s ON s.id = h.changed_by_id
                        WHERE h.case_id = c.id AND h.changed_at = c.outsourced_at
                        LIMIT 1),
                       c.outsourced_at
                FROM cases AS c
                WHERE c.outsourced_at IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM case_outside_requests r WHERE r.case_id = c.id AND r.handed_over_at = c.outsourced_at);
                """);

            // "Not fixed" reports. First the copied ones that the API deployed before answered (it cleared the column): a
            // reopened case has a history row, otherwise the report was declined. Then the new ones.
            migrationBuilder.Sql("""
                UPDATE case_not_fixed_reports AS r
                SET answer = CASE WHEN h.changed_at IS NULL THEN 'declined' ELSE 'reopened' END,
                    answered_at = COALESCE(h.changed_at, c.updated_at),
                    answered_by_id = (SELECT st.id FROM staff st WHERE st.id = h.changed_by_id)
                FROM cases AS c
                JOIN case_sheets_copied AS s ON s.case_id = c.id
                LEFT JOIN LATERAL (
                    SELECT x.changed_at, x.changed_by_id
                    FROM case_status_history x
                    WHERE x.case_id = c.id AND x.changed_at >= s.not_fixed_at
                      AND x.new_status_id = (SELECT id FROM case_statuses WHERE name = 'reopened')
                    ORDER BY x.changed_at
                    LIMIT 1) AS h ON true
                WHERE r.case_id = c.id AND r.answer IS NULL AND r.reported_at = s.not_fixed_at
                  AND c.not_fixed_at IS DISTINCT FROM s.not_fixed_at;

                -- DO NOTHING: both APIs took a report of the same case; the open one stays
                INSERT INTO case_not_fixed_reports (case_id, reason, reported_at)
                SELECT c.id, COALESCE(c.not_fixed_reason, ''), c.not_fixed_at
                FROM cases AS c
                WHERE c.not_fixed_at IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM case_not_fixed_reports r WHERE r.case_id = c.id AND r.reported_at = c.not_fixed_at)
                ON CONFLICT DO NOTHING;
                """);

            // Incident reports (the newer text wins) and ratings (one per case, the first stays).
            migrationBuilder.Sql("""
                INSERT INTO incident_reports (case_id, damage, lessons, follow_up, reported_at)
                SELECT c.id, COALESCE(c.incident_damage, ''), COALESCE(c.incident_lessons, ''), COALESCE(c.incident_follow_up, 'none'),
                       c.incident_reported_at
                FROM cases AS c
                WHERE c.incident_reported_at IS NOT NULL
                ON CONFLICT (case_id) DO UPDATE
                SET damage = EXCLUDED.damage, lessons = EXCLUDED.lessons, follow_up = EXCLUDED.follow_up,
                    reported_by_id = NULL, reported_at = EXCLUDED.reported_at
                WHERE EXCLUDED.reported_at > incident_reports.reported_at;

                INSERT INTO case_ratings (case_id, stars, comment, rated_at)
                SELECT c.id, c.rating_stars, c.rating_comment, COALESCE(c.rated_at, c.closed_at, c.updated_at)
                FROM cases AS c
                WHERE c.rating_stars IS NOT NULL
                ON CONFLICT (case_id) DO NOTHING;
                """);
        }

        /// <summary>The new tables back to the columns of cases (for both Down).</summary>
        internal static void CopyToCases(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("""
                UPDATE cases AS c
                SET sla_warned_at           = (SELECT a.sent_at FROM case_alerts a WHERE a.case_id = c.id AND a.kind = 'sla_warning'),
                    sla_overdue_notified_at = (SELECT a.sent_at FROM case_alerts a WHERE a.case_id = c.id AND a.kind = 'sla_overdue'),
                    accept_reminded_at      = (SELECT a.sent_at FROM case_alerts a WHERE a.case_id = c.id AND a.kind = 'accept_reminder'),
                    backup_alerted_at       = (SELECT a.sent_at FROM case_alerts a WHERE a.case_id = c.id AND a.kind = 'backup_alert'),
                    manager_alerted_at      = (SELECT a.sent_at FROM case_alerts a WHERE a.case_id = c.id AND a.kind = 'manager_alert'),
                    not_fixed_reason        = (SELECT r.reason FROM case_not_fixed_reports r WHERE r.case_id = c.id AND r.answer IS NULL),
                    not_fixed_at            = (SELECT r.reported_at FROM case_not_fixed_reports r WHERE r.case_id = c.id AND r.answer IS NULL);

                UPDATE cases AS c
                SET assessment_condition = r.description, assessment_cause = r.reason, assessed_at = r.requested_at
                FROM (SELECT DISTINCT ON (case_id) case_id, description, reason, requested_at
                      FROM case_outside_requests
                      WHERE requested_at IS NOT NULL
                      ORDER BY case_id, requested_at DESC, id DESC) AS r
                WHERE r.case_id = c.id;

                UPDATE cases AS c
                SET outsourced_at = r.first_at
                FROM (SELECT case_id, MIN(handed_over_at) AS first_at FROM case_outside_requests GROUP BY case_id) AS r
                WHERE r.case_id = c.id AND r.first_at IS NOT NULL;

                UPDATE cases AS c
                SET incident_damage = r.damage, incident_lessons = r.lessons, incident_follow_up = r.follow_up,
                    incident_reported_at = r.reported_at
                FROM incident_reports AS r
                WHERE r.case_id = c.id;

                UPDATE cases AS c
                SET rating_stars = r.stars, rating_comment = r.comment, rated_at = r.rated_at
                FROM case_ratings AS r
                WHERE r.case_id = c.id;
                """);
    }
}
