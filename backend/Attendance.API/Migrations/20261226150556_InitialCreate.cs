using System;
using System.Net;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Attendance.API.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "device_types",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_device_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "locations",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_locations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "organizations",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_organizations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "devices",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    device_number = table.Column<int>(type: "integer", nullable: false),
                    device_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ip_address = table.Column<IPAddress>(type: "inet", nullable: false),
                    port = table.Column<int>(type: "integer", nullable: false, defaultValue: 4370),
                    device_type_id = table.Column<long>(type: "bigint", nullable: false),
                    location_id = table.Column<long>(type: "bigint", nullable: true),
                    organization_id = table.Column<long>(type: "bigint", nullable: true),
                    status = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    note = table.Column<string>(type: "text", nullable: true),
                    serial_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_devices", x => x.id);
                    table.CheckConstraint("ck_devices_device_name", "btrim(device_name) <> ''");
                    table.CheckConstraint("ck_devices_device_number", "device_number > 0");
                    table.CheckConstraint("ck_devices_port", "port BETWEEN 1 AND 65535");
                    table.CheckConstraint("ck_devices_status", "status IN (0, 1)");
                    table.ForeignKey(
                        name: "fk_devices_device_types_device_type_id",
                        column: x => x.device_type_id,
                        principalTable: "device_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_devices_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_devices_organizations_organization_id",
                        column: x => x.organization_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sync_configurations",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    device_id = table.Column<long>(type: "bigint", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    schedule = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    last_connected_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_connection_info = table.Column<string>(type: "text", nullable: true),
                    next_sync_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_configurations", x => x.id);
                    table.ForeignKey(
                        name: "fk_sync_configurations_devices_device_id",
                        column: x => x.device_id,
                        principalTable: "devices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sync_histories",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    device_id = table.Column<long>(type: "bigint", nullable: true),
                    source_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    status = table.Column<short>(type: "smallint", nullable: false),
                    message = table.Column<string>(type: "text", nullable: false),
                    total_records = table.Column<int>(type: "integer", nullable: false),
                    success_records = table.Column<int>(type: "integer", nullable: false),
                    failed_records = table.Column<int>(type: "integer", nullable: false),
                    skipped_records = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    sync_type = table.Column<short>(type: "smallint", nullable: false),
                    executed_by = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    is_simulated = table.Column<bool>(type: "boolean", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_histories", x => x.id);
                    table.CheckConstraint("ck_sync_histories_counts", "success_records >= 0 AND failed_records >= 0 AND skipped_records >= 0 AND total_records = success_records + failed_records + skipped_records");
                    table.CheckConstraint("ck_sync_histories_status", "status IN (1, 2, 3)");
                    table.CheckConstraint("ck_sync_histories_sync_type", "sync_type IN (1, 2, 3)");
                    table.CheckConstraint("ck_sync_histories_time", "completed_at >= started_at");
                    table.ForeignKey(
                        name: "fk_sync_histories_devices_device_id",
                        column: x => x.device_id,
                        principalTable: "devices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "attendance_records",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    attendance_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    device_id = table.Column<long>(type: "bigint", nullable: false),
                    event_time = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    import_status = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    imported_by = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    imported_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    sync_history_id = table.Column<long>(type: "bigint", nullable: true),
                    source = table.Column<short>(type: "smallint", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attendance_records", x => x.id);
                    table.CheckConstraint("ck_attendance_records_import_status", "import_status IN (0, 1)");
                    table.CheckConstraint("ck_attendance_records_source", "source IN (0, 1, 2, 3)");
                    table.ForeignKey(
                        name: "fk_attendance_records_devices_device_id",
                        column: x => x.device_id,
                        principalTable: "devices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_attendance_records_sync_histories_sync_history_id",
                        column: x => x.sync_history_id,
                        principalTable: "sync_histories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_attendance_records_attendance_code_event_time",
                table: "attendance_records",
                columns: new[] { "attendance_code", "event_time" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_attendance_records_device_id_attendance_code_event_time",
                table: "attendance_records",
                columns: new[] { "device_id", "attendance_code", "event_time" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_attendance_records_device_id_event_time",
                table: "attendance_records",
                columns: new[] { "device_id", "event_time" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_attendance_records_event_time",
                table: "attendance_records",
                column: "event_time",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_attendance_records_sync_history_id",
                table: "attendance_records",
                column: "sync_history_id");

            migrationBuilder.CreateIndex(
                name: "ix_device_types_code",
                table: "device_types",
                column: "code",
                unique: true);

            // Declared by hand: EF Core cannot model a unique index over inet (see DeviceConfiguration).
            migrationBuilder.CreateIndex(
                name: "ix_devices_ip_address_port",
                table: "devices",
                columns: new[] { "ip_address", "port" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_devices_device_number",
                table: "devices",
                column: "device_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_devices_device_type_id",
                table: "devices",
                column: "device_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_devices_location_id",
                table: "devices",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_devices_organization_id",
                table: "devices",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_locations_code",
                table: "locations",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_organizations_code",
                table: "organizations",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sync_configurations_device_id",
                table: "sync_configurations",
                column: "device_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sync_histories_completed_at",
                table: "sync_histories",
                column: "completed_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_sync_histories_device_id_completed_at",
                table: "sync_histories",
                columns: new[] { "device_id", "completed_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_sync_histories_operation_id",
                table: "sync_histories",
                column: "operation_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "attendance_records");

            migrationBuilder.DropTable(
                name: "sync_configurations");

            migrationBuilder.DropTable(
                name: "sync_histories");

            migrationBuilder.DropTable(
                name: "devices");

            migrationBuilder.DropTable(
                name: "device_types");

            migrationBuilder.DropTable(
                name: "locations");

            migrationBuilder.DropTable(
                name: "organizations");
        }
    }
}
