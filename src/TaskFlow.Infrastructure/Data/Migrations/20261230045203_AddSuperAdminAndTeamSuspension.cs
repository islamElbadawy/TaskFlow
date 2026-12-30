using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskFlow.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSuperAdminAndTeamSuspension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_super_admin",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_suspended",
                table: "teams",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "suspended_at",
                table: "teams",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "suspended_by_user_id",
                table: "teams",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "suspension_reason",
                table: "teams",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "system_announcements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    target_audience = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    send_email = table.Column<bool>(type: "boolean", nullable: false),
                    recipient_count = table.Column<int>(type: "integer", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_system_announcements", x => x.id);
                    table.ForeignKey(
                        name: "fk_system_announcements_users_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_teams_suspended_by_user_id",
                table: "teams",
                column: "suspended_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_system_announcements_created_at",
                table: "system_announcements",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_system_announcements_created_by_user_id",
                table: "system_announcements",
                column: "created_by_user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_teams_users_suspended_by_user_id",
                table: "teams",
                column: "suspended_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_teams_users_suspended_by_user_id",
                table: "teams");

            migrationBuilder.DropTable(
                name: "system_announcements");

            migrationBuilder.DropIndex(
                name: "ix_teams_suspended_by_user_id",
                table: "teams");

            migrationBuilder.DropColumn(
                name: "is_super_admin",
                table: "users");

            migrationBuilder.DropColumn(
                name: "is_suspended",
                table: "teams");

            migrationBuilder.DropColumn(
                name: "suspended_at",
                table: "teams");

            migrationBuilder.DropColumn(
                name: "suspended_by_user_id",
                table: "teams");

            migrationBuilder.DropColumn(
                name: "suspension_reason",
                table: "teams");
        }
    }
}
