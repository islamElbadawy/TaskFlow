using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskFlow.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiTeamSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tasks_assigned_to_user_id_status",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_tasks_status_position",
                table: "tasks");

            migrationBuilder.AddColumn<Guid>(
                name: "team_id",
                table: "tasks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "related_team_id",
                table: "notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "teams",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_teams", x => x.id);
                    table.ForeignKey(
                        name: "fk_teams_users_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "team_members",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_team_members", x => x.id);
                    table.ForeignKey(
                        name: "fk_team_members_teams_team_id",
                        column: x => x.team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_team_members_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_team_members_team_id_user_id",
                table: "team_members",
                columns: new[] { "team_id", "user_id" },
                unique: true);

            // Upgrade populated databases safely: move existing users/tasks into a Default Team
            // while remaining a no-op on fresh empty databases.
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    default_team_id uuid := '00000000-0000-0000-0000-000000000001';
                    owner_id uuid;
                BEGIN
                    IF EXISTS (SELECT 1 FROM users) THEN
                        SELECT id INTO owner_id
                        FROM users
                        WHERE role = 'Admin' AND is_active = true
                        ORDER BY created_at
                        LIMIT 1;

                        IF owner_id IS NULL THEN
                            SELECT id INTO owner_id
                            FROM users
                            ORDER BY created_at
                            LIMIT 1;
                        END IF;

                        INSERT INTO teams (id, name, description, created_by_user_id, created_at)
                        VALUES (default_team_id, 'Default Team', 'Migrated workspace from single-team mode.', owner_id, NOW())
                        ON CONFLICT (id) DO NOTHING;

                        INSERT INTO team_members (id, team_id, user_id, role, created_at)
                        SELECT gen_random_uuid(), default_team_id, u.id,
                               CASE WHEN u.role IN ('Admin', 'Manager') THEN u.role ELSE 'Member' END,
                               u.created_at
                        FROM users u
                        ON CONFLICT (team_id, user_id) DO NOTHING;

                        UPDATE tasks SET team_id = default_team_id WHERE team_id IS NULL;
                        UPDATE notifications SET related_team_id = default_team_id
                        WHERE related_task_id IS NOT NULL AND related_team_id IS NULL;
                    END IF;
                END $$;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "team_id",
                table: "tasks",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "role",
                table: "users");

            migrationBuilder.CreateIndex(
                name: "ix_tasks_assigned_to_user_id",
                table: "tasks",
                column: "assigned_to_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_tasks_team_id_assigned_to_user_id_status",
                table: "tasks",
                columns: new[] { "team_id", "assigned_to_user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_tasks_team_id_created_by_user_id",
                table: "tasks",
                columns: new[] { "team_id", "created_by_user_id" });

            migrationBuilder.CreateIndex(
                name: "ix_tasks_team_id_status_position",
                table: "tasks",
                columns: new[] { "team_id", "status", "position" });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_related_team_id",
                table: "notifications",
                column: "related_team_id");

            migrationBuilder.CreateIndex(
                name: "ix_team_members_user_id",
                table: "team_members",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_teams_created_by_user_id",
                table: "teams",
                column: "created_by_user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_teams_related_team_id",
                table: "notifications",
                column: "related_team_id",
                principalTable: "teams",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_tasks_teams_team_id",
                table: "tasks",
                column: "team_id",
                principalTable: "teams",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_notifications_teams_related_team_id",
                table: "notifications");

            migrationBuilder.DropForeignKey(
                name: "fk_tasks_teams_team_id",
                table: "tasks");

            migrationBuilder.DropTable(
                name: "team_members");

            migrationBuilder.DropTable(
                name: "teams");

            migrationBuilder.DropIndex(
                name: "ix_tasks_assigned_to_user_id",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_tasks_team_id_assigned_to_user_id_status",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_tasks_team_id_created_by_user_id",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_tasks_team_id_status_position",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_notifications_related_team_id",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "team_id",
                table: "tasks");

            migrationBuilder.DropColumn(
                name: "related_team_id",
                table: "notifications");

            migrationBuilder.AddColumn<string>(
                name: "role",
                table: "users",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_tasks_assigned_to_user_id_status",
                table: "tasks",
                columns: new[] { "assigned_to_user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_tasks_status_position",
                table: "tasks",
                columns: new[] { "status", "position" });
        }
    }
}
