using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskFlow.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_notifications_user_id_is_read",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_comments_task_id",
                table: "comments");

            migrationBuilder.CreateIndex(
                name: "ix_tasks_due_date_open",
                table: "tasks",
                column: "due_date",
                filter: "due_date IS NOT NULL AND status <> 'Done'");

            migrationBuilder.CreateIndex(
                name: "ix_tasks_team_due_date_open",
                table: "tasks",
                columns: new[] { "team_id", "due_date" },
                filter: "due_date IS NOT NULL AND status <> 'Done'");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_processing_stuck",
                table: "outbox_messages",
                columns: new[] { "updated_at", "created_at" },
                filter: "status = 'Processing'");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_sent_processed_at",
                table: "outbox_messages",
                column: "processed_at",
                filter: "status = 'Sent' AND processed_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_user_created_at",
                table: "notifications",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_user_is_read_created_at",
                table: "notifications",
                columns: new[] { "user_id", "is_read", "created_at" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "ix_comments_task_created_at",
                table: "comments",
                columns: new[] { "task_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tasks_due_date_open",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_tasks_team_due_date_open",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_outbox_messages_processing_stuck",
                table: "outbox_messages");

            migrationBuilder.DropIndex(
                name: "ix_outbox_messages_sent_processed_at",
                table: "outbox_messages");

            migrationBuilder.DropIndex(
                name: "ix_notifications_user_created_at",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_notifications_user_is_read_created_at",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_comments_task_created_at",
                table: "comments");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_user_id_is_read",
                table: "notifications",
                columns: new[] { "user_id", "is_read" });

            migrationBuilder.CreateIndex(
                name: "ix_comments_task_id",
                table: "comments",
                column: "task_id");
        }
    }
}
