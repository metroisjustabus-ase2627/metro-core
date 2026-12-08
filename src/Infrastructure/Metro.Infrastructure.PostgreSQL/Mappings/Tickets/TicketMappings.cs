using Metro.Domain.Occupancy.Entities;
using Metro.Domain.Tickets.Entities;
using Metro.Domain.Validations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Metro.Infrastructure.PostgreSQL.Mappings.Tickets
{
    public sealed class TicketTypeMap : IEntityTypeConfiguration<TicketType>
    {
        public void Configure(EntityTypeBuilder<TicketType> builder)
        {
            builder.ToTable("TicketType", table =>
            {
                table.HasCheckConstraint("CK_TicketType_Price", "\"Price\" > 0");
                table.HasCheckConstraint("CK_TicketType_ValidityDurationMinutes", "\"ValidityDurationMinutes\" > 0");
                table.HasCheckConstraint("CK_TicketType_PermittedJourneys", "\"PermittedJourneys\" IS NULL OR \"PermittedJourneys\" > 0");
            });

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Name).IsRequired().HasMaxLength(150);
            builder.Property(x => x.Price).IsRequired().HasColumnType("numeric(10,2)");
            builder.Property(x => x.ValidityDurationMinutes).IsRequired();
            builder.Property(x => x.ConditionsOfUse).IsRequired().HasMaxLength(1000);
            builder.Property(x => x.PermittedJourneys);
            builder.Property(x => x.IsOnSale).IsRequired();
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);
        }
    }

    public sealed class TicketMap : IEntityTypeConfiguration<Ticket>
    {
        public void Configure(EntityTypeBuilder<Ticket> builder)
        {
            builder.ToTable("Ticket");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.TicketTypeId).IsRequired();
            builder.Property(x => x.TypeNameSnapshot).IsRequired().HasMaxLength(150);
            builder.Property(x => x.PriceSnapshot).IsRequired().HasColumnType("numeric(10,2)");
            builder.Property(x => x.ConditionsOfUseSnapshot).IsRequired().HasMaxLength(1000);
            builder.Property(x => x.ValidityDurationMinutesSnapshot).IsRequired();
            builder.Property(x => x.PermittedJourneysSnapshot);
            builder.Property(x => x.OwnerUserId).IsRequired();
            builder.Property(x => x.IdempotencyKey).IsRequired().HasMaxLength(128);
            builder.Property(x => x.RemainingJourneys);
            builder.Property(x => x.PurchasedAtUtc).IsRequired();
            builder.Property(x => x.ActivatedAtUtc);
            builder.Property(x => x.ValidFromUtc);
            builder.Property(x => x.ExpiresAtUtc);
            builder.Property(x => x.PersistedState).IsRequired();
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);

            builder.HasOne<TicketType>()
                .WithMany()
                .HasForeignKey(x => x.TicketTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Domain.Users.Entities.User>()
                .WithMany()
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.OwnerUserId, x.IdempotencyKey })
                .IsUnique()
                .HasDatabaseName("UX_Ticket_Owner_IdempotencyKey");
            builder.HasIndex(x => new { x.OwnerUserId, x.PurchasedAtUtc })
                .HasDatabaseName("IX_Ticket_Owner_PurchasedAt");
        }
    }

    public sealed class ValidationRecordMap : IEntityTypeConfiguration<ValidationRecord>
    {
        public void Configure(EntityTypeBuilder<ValidationRecord> builder)
        {
            builder.ToTable("ValidationRecord");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.TicketId).IsRequired();
            builder.Property(x => x.TripTemplateId).IsRequired();
            builder.Property(x => x.TripDate).IsRequired();
            builder.Property(x => x.ValidatedAtUtc).IsRequired();
            builder.Property(x => x.LineIdSnapshot).IsRequired();
            builder.Property(x => x.TicketTypeIdSnapshot).IsRequired();
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);

            builder.HasOne<Ticket>()
                .WithMany()
                .HasForeignKey(x => x.TicketId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.TicketId, x.TripTemplateId, x.TripDate })
                .IsUnique()
                .HasDatabaseName("UX_Validation_Ticket_Trip_Date");
        }
    }

    public sealed class ValidationAttemptLogMap : IEntityTypeConfiguration<ValidationAttemptLog>
    {
        public void Configure(EntityTypeBuilder<ValidationAttemptLog> builder)
        {
            // VAL-D3: intentionally NO foreign keys on SubmittedTicketId / SubmittedTripTemplateId.
            builder.ToTable("ValidationAttemptLog");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.SubmittedTicketId).IsRequired();
            builder.Property(x => x.SubmittedTripTemplateId).IsRequired();
            builder.Property(x => x.TripDate).IsRequired();
            builder.Property(x => x.AttemptedAtUtc).IsRequired();
            builder.Property(x => x.Accepted).IsRequired();
            builder.Property(x => x.ReasonCode).HasMaxLength(64);
            builder.Property(x => x.TicketTypeIdSnapshot);
            builder.Property(x => x.LineIdSnapshot);
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);

            builder.HasIndex(x => new { x.AttemptedAtUtc, x.LineIdSnapshot, x.TicketTypeIdSnapshot })
                .HasDatabaseName("IX_ValidationAttemptLog_Report");
        }
    }

    public sealed class TripOccupancyMap : IEntityTypeConfiguration<TripOccupancy>
    {
        public void Configure(EntityTypeBuilder<TripOccupancy> builder)
        {
            builder.ToTable("TripOccupancy", table =>
                table.HasCheckConstraint("CK_TripOccupancy_Count", "\"OccupancyCount\" >= 0"));
            builder.HasKey(x => new { x.TripTemplateId, x.TripDate });
            builder.Property(x => x.TripTemplateId).IsRequired();
            builder.Property(x => x.TripDate).IsRequired();
            builder.Property(x => x.OccupancyCount).IsRequired();
        }
    }
}
