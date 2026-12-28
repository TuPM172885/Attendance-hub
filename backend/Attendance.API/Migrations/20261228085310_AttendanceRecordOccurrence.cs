using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.API.Migrations
{
    /// <inheritdoc />
    public partial class AttendanceRecordOccurrence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_attendance_records_device_id_attendance_code_event_time",
                table: "attendance_records");

            migrationBuilder.AddColumn<int>(
                name: "occurrence",
                table: "attendance_records",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "ix_attendance_records_device_id_attendance_code_event_time_occ~",
                table: "attendance_records",
                columns: new[] { "device_id", "attendance_code", "event_time", "occurrence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_attendance_records_device_id_attendance_code_event_time_occ~",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "occurrence",
                table: "attendance_records");

            migrationBuilder.CreateIndex(
                name: "ix_attendance_records_device_id_attendance_code_event_time",
                table: "attendance_records",
                columns: new[] { "device_id", "attendance_code", "event_time" },
                unique: true);
        }
    }
}
