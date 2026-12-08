using Metro.Domain.Disruptions.Entities;
using Metro.Domain.Messaging;
using Metro.Domain.Network.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Metro.Infrastructure.PostgreSQL.Mappings.Disruptions
{
    public sealed class DisruptionMap : IEntityTypeConfiguration<Disruption>
    {
        public void Configure(EntityTypeBuilder<Disruption> builder)
        {
            builder.ToTable("Disruption", table =>
                table.HasCheckConstraint(
                    "CK_Disruption_DelayMinutes",
                    "\"DelayMinutes\" IS NULL OR \"DelayMinutes\" > 0"));
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Type).IsRequired();
            builder.Property(x => x.Scope).IsRequired();
            builder.Property(x => x.TargetLineId);
            builder.Property(x => x.TargetTripTemplateId);
            builder.Property(x => x.TargetDate);
            builder.Property(x => x.StartsAtUtc).IsRequired();
            builder.Property(x => x.EndsAtUtc).IsRequired();
            builder.Property(x => x.DelayMinutes);
            builder.Property(x => x.Description).IsRequired().HasMaxLength(1000);
            builder.Property(x => x.Status).IsRequired();
            builder.Property(x => x.CreatedAtUtc).IsRequired();
            builder.Property(x => x.ClosedAtUtc);
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);

            builder.HasMany(x => x.AffectedStops)
                .WithOne()
                .HasForeignKey(x => x.DisruptionId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.AffectedStops).UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.HasIndex(x => new { x.Status, x.StartsAtUtc, x.EndsAtUtc })
                .HasDatabaseName("IX_Disruption_Status_Window");
        }
    }

    public sealed class DisruptionAffectedStopMap : IEntityTypeConfiguration<DisruptionAffectedStop>
    {
        public void Configure(EntityTypeBuilder<DisruptionAffectedStop> builder)
        {
            builder.ToTable("DisruptionAffectedStop");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.DisruptionId).IsRequired();
            builder.Property(x => x.StopId).IsRequired();
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);

            builder.HasOne<Stop>()
                .WithMany()
                .HasForeignKey(x => x.StopId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.DisruptionId, x.StopId })
                .IsUnique()
                .HasDatabaseName("UX_DisruptionAffectedStop_Disruption_Stop");
        }
    }

    public sealed class OutboxMessageMap : IEntityTypeConfiguration<OutboxMessage>
    {
        public void Configure(EntityTypeBuilder<OutboxMessage> builder)
        {
            builder.ToTable("OutboxMessage");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.MessageId).IsRequired();
            builder.Property(x => x.EventType).IsRequired().HasMaxLength(128);
            builder.Property(x => x.SchemaVersion).IsRequired().HasMaxLength(16);
            builder.Property(x => x.CorrelationId).IsRequired().HasMaxLength(128);
            builder.Property(x => x.PayloadJson).IsRequired();
            builder.Property(x => x.OccurredAtUtc).IsRequired();
            builder.Property(x => x.PublishedAtUtc);
            builder.Property(x => x.RetryCount).IsRequired();
            builder.Property(x => x.LastError).HasMaxLength(1000);
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);

            builder.HasIndex(x => x.MessageId).IsUnique().HasDatabaseName("UX_OutboxMessage_MessageId");
            builder.HasIndex(x => new { x.PublishedAtUtc, x.OccurredAtUtc }).HasDatabaseName("IX_OutboxMessage_Unpublished");
        }
    }
}
