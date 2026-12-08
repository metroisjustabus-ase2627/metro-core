using Metro.Domain.Network.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Metro.Infrastructure.PostgreSQL.Mappings.Network
{
    public sealed class StopMap : IEntityTypeConfiguration<Stop>
    {
        public void Configure(EntityTypeBuilder<Stop> builder)
        {
            builder.ToTable("Stop");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Code).IsRequired().HasMaxLength(32);
            builder.Property(x => x.Name).IsRequired().HasMaxLength(150);
            builder.Property(x => x.IsActive).IsRequired();
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);
            builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_Stop_Code");
        }
    }

    public sealed class LineMap : IEntityTypeConfiguration<Line>
    {
        public void Configure(EntityTypeBuilder<Line> builder)
        {
            builder.ToTable("Line", table =>
                table.HasCheckConstraint("CK_Line_DefaultCapacity", "\"DefaultCapacity\" > 0"));
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Code).IsRequired().HasMaxLength(32);
            builder.Property(x => x.Name).IsRequired().HasMaxLength(150);
            builder.Property(x => x.DefaultCapacity).IsRequired();
            builder.Property(x => x.IsActive).IsRequired();
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);
            builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_Line_Code");

            builder.HasMany(x => x.Stops)
                .WithOne()
                .HasForeignKey(x => x.LineId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Stops).UsePropertyAccessMode(PropertyAccessMode.Field);
        }
    }

    public sealed class LineStopMap : IEntityTypeConfiguration<LineStop>
    {
        public void Configure(EntityTypeBuilder<LineStop> builder)
        {
            builder.ToTable("LineStop", table =>
                table.HasCheckConstraint("CK_LineStop_OrderIndex", "\"OrderIndex\" >= 1"));
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.LineId).IsRequired();
            builder.Property(x => x.StopId).IsRequired();
            builder.Property(x => x.OrderIndex).IsRequired();
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);

            builder.HasOne<Stop>()
                .WithMany()
                .HasForeignKey(x => x.StopId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.LineId, x.OrderIndex })
                .IsUnique()
                .HasDatabaseName("UX_LineStop_Line_Order");
            builder.HasIndex(x => new { x.LineId, x.StopId })
                .IsUnique()
                .HasDatabaseName("UX_LineStop_Line_Stop");
        }
    }

    public sealed class ScheduleMap : IEntityTypeConfiguration<Schedule>
    {
        public void Configure(EntityTypeBuilder<Schedule> builder)
        {
            builder.ToTable("Schedule");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.LineId).IsRequired();
            builder.Property(x => x.ServiceDayType).IsRequired();
            builder.Property(x => x.EffectiveFrom).IsRequired();
            builder.Property(x => x.EffectiveTo);
            builder.Property(x => x.IsActive).IsRequired();
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);

            builder.HasOne<Line>()
                .WithMany()
                .HasForeignKey(x => x.LineId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(x => x.Trips)
                .WithOne()
                .HasForeignKey(x => x.ScheduleId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Trips).UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.HasIndex(x => new { x.LineId, x.ServiceDayType, x.EffectiveFrom, x.EffectiveTo })
                .HasDatabaseName("IX_Schedule_Line_Day_Effective");
        }
    }

    public sealed class ScheduledTripTemplateMap : IEntityTypeConfiguration<ScheduledTripTemplate>
    {
        public void Configure(EntityTypeBuilder<ScheduledTripTemplate> builder)
        {
            builder.ToTable("ScheduledTripTemplate", table =>
                table.HasCheckConstraint(
                    "CK_ScheduledTripTemplate_CapacityOverride",
                    "\"CapacityOverride\" IS NULL OR \"CapacityOverride\" > 0"));
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.ScheduleId).IsRequired();
            builder.Property(x => x.LineId).IsRequired();
            builder.Property(x => x.CapacityOverride);
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);

            builder.HasOne<Line>()
                .WithMany()
                .HasForeignKey(x => x.LineId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(x => x.StopTimes)
                .WithOne()
                .HasForeignKey(x => x.TripTemplateId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.StopTimes).UsePropertyAccessMode(PropertyAccessMode.Field);
        }
    }

    public sealed class TripStopTimeMap : IEntityTypeConfiguration<TripStopTime>
    {
        public void Configure(EntityTypeBuilder<TripStopTime> builder)
        {
            builder.ToTable("TripStopTime");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.TripTemplateId).IsRequired();
            builder.Property(x => x.StopId).IsRequired();
            builder.Property(x => x.StopOrder).IsRequired();
            builder.Property(x => x.ExpectedTime).IsRequired();
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);

            builder.HasOne<Stop>()
                .WithMany()
                .HasForeignKey(x => x.StopId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.TripTemplateId, x.StopOrder })
                .IsUnique()
                .HasDatabaseName("UX_TripStopTime_Trip_Order");
            builder.HasIndex(x => x.StopId)
                .HasDatabaseName("IX_TripStopTime_StopId");
        }
    }
}
