using Attendance.API.Entities;
using Attendance.API.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Attendance.API.Data.Configurations;

public class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> b)
    {
        b.Property(x => x.Code).HasMaxLength(50);
        b.Property(x => x.Name).HasMaxLength(255);
        b.Property(x => x.IsActive).HasDefaultValue(true).HasSentinel(true);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

public class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> b)
    {
        b.Property(x => x.Code).HasMaxLength(50);
        b.Property(x => x.Name).HasMaxLength(255);
        b.Property(x => x.Address).HasMaxLength(500);
        b.Property(x => x.IsActive).HasDefaultValue(true).HasSentinel(true);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

public class DeviceTypeConfiguration : IEntityTypeConfiguration<DeviceType>
{
    public void Configure(EntityTypeBuilder<DeviceType> b)
    {
        b.Property(x => x.Code).HasMaxLength(50);
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

public class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> b)
    {
        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_devices_device_number", "device_number > 0");
            t.HasCheckConstraint("ck_devices_port", "port BETWEEN 1 AND 65535");
            t.HasCheckConstraint("ck_devices_status", "status IN (0, 1)");
            t.HasCheckConstraint("ck_devices_device_name", "btrim(device_name) <> ''");
        });
        b.Property(x => x.DeviceName).HasMaxLength(255);
        b.Property(x => x.IpAddress).HasColumnType("inet");
        b.Property(x => x.Port).HasDefaultValue(4370);
        b.Property(x => x.Status).HasConversion<short>().HasDefaultValue(DeviceStatus.Active).HasSentinel(DeviceStatus.Active);
        b.Property(x => x.SerialNumber).HasMaxLength(100);
        b.HasIndex(x => x.DeviceNumber).IsUnique();
        // UNIQUE (ip_address, port) lives in the InitialCreate migration: EF Core rejects unique indexes on
        // IPAddress because the CLR type is not comparable. Do not remove it when editing migrations.
        b.HasOne(x => x.DeviceType).WithMany().HasForeignKey(x => x.DeviceTypeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Location).WithMany().HasForeignKey(x => x.LocationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class SyncConfigurationConfiguration : IEntityTypeConfiguration<SyncConfiguration>
{
    public void Configure(EntityTypeBuilder<SyncConfiguration> b)
    {
        b.Property(x => x.IsEnabled).HasDefaultValue(false);
        b.Property(x => x.Schedule).HasMaxLength(255);
        b.HasIndex(x => x.DeviceId).IsUnique();
        b.HasOne(x => x.Device).WithOne(x => x.SyncConfiguration)
            .HasForeignKey<SyncConfiguration>(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class SyncHistoryConfiguration : IEntityTypeConfiguration<SyncHistory>
{
    public void Configure(EntityTypeBuilder<SyncHistory> b)
    {
        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_sync_histories_counts",
                "success_records >= 0 AND failed_records >= 0 AND skipped_records >= 0 AND total_records = success_records + failed_records + skipped_records");
            t.HasCheckConstraint("ck_sync_histories_time", "completed_at >= started_at");
            t.HasCheckConstraint("ck_sync_histories_status", "status IN (1, 2, 3)");
            t.HasCheckConstraint("ck_sync_histories_sync_type", "sync_type IN (1, 2, 3)");
        });
        b.Property(x => x.SourceName).HasMaxLength(255);
        b.Property(x => x.Status).HasConversion<short>();
        b.Property(x => x.SyncType).HasConversion<short>();
        b.Property(x => x.ExecutedBy).HasMaxLength(255);
        b.HasIndex(x => x.OperationId).IsUnique();
        b.HasIndex(x => new { x.DeviceId, x.CompletedAt }).IsDescending(false, true);
        b.HasIndex(x => x.CompletedAt).IsDescending();
        b.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> b)
    {
        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_attendance_records_import_status", "import_status IN (0, 1)");
            t.HasCheckConstraint("ck_attendance_records_source", "source IN (0, 1, 2, 3)");
        });
        b.Property(x => x.AttendanceCode).HasMaxLength(50);
        b.Property(x => x.ImportStatus).HasConversion<short>().HasDefaultValue(ImportStatus.Imported).HasSentinel(ImportStatus.Imported);
        b.Property(x => x.ImportedBy).HasMaxLength(255);
        b.Property(x => x.Source).HasConversion<short>();
        b.Property(x => x.Occurrence).HasDefaultValue(1);
        b.HasIndex(x => new { x.DeviceId, x.AttendanceCode, x.EventTime, x.Occurrence }).IsUnique();
        b.HasIndex(x => new { x.AttendanceCode, x.EventTime }).IsDescending(false, true);
        b.HasIndex(x => new { x.DeviceId, x.EventTime }).IsDescending(false, true);
        b.HasIndex(x => x.EventTime).IsDescending();
        b.HasIndex(x => x.SyncHistoryId);
        b.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.SyncHistory).WithMany().HasForeignKey(x => x.SyncHistoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
