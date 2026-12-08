using Metro.Domain.Auth.Entities;
using Metro.Domain.Disruptions.Entities;
using Metro.Domain.Messaging;
using Metro.Domain.Network.Entities;
using Metro.Domain.Occupancy.Entities;
using Metro.Domain.Tickets.Entities;
using Metro.Domain.Users.Entities;
using Metro.Domain.Validations.Entities;
using Metro.Infrastructure.PostgreSQL.Mappings.Auth;
using Metro.Infrastructure.PostgreSQL.Mappings.Disruptions;
using Metro.Infrastructure.PostgreSQL.Mappings.Network;
using Metro.Infrastructure.PostgreSQL.Mappings.Tickets;
using Metro.Infrastructure.PostgreSQL.Mappings.User;
using Metro.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace Metro.Infrastructure.PostgreSQL.Contexts
{
    public class PostgreSQLContext : DbContext
    {
        public DbSet<User> Users { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<PasswordRecoveryCode> PasswordRecoveryCodes { get; set; }

        public DbSet<Stop> Stops { get; set; }
        public DbSet<Line> Lines { get; set; }
        public DbSet<LineStop> LineStops { get; set; }
        public DbSet<Schedule> Schedules { get; set; }
        public DbSet<ScheduledTripTemplate> ScheduledTripTemplates { get; set; }
        public DbSet<TripStopTime> TripStopTimes { get; set; }

        public DbSet<Disruption> Disruptions { get; set; }
        public DbSet<DisruptionAffectedStop> DisruptionAffectedStops { get; set; }
        public DbSet<OutboxMessage> OutboxMessages { get; set; }

        public DbSet<TicketType> TicketTypes { get; set; }
        public DbSet<Ticket> Tickets { get; set; }
        public DbSet<ValidationRecord> ValidationRecords { get; set; }
        public DbSet<ValidationAttemptLog> ValidationAttemptLogs { get; set; }
        public DbSet<TripOccupancy> TripOccupancies { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.ApplyConfiguration(new UserMap());
            builder.ApplyConfiguration(new RefreshTokenMap());
            builder.ApplyConfiguration(new PasswordRecoveryCodeMap());

            builder.ApplyConfiguration(new StopMap());
            builder.ApplyConfiguration(new LineMap());
            builder.ApplyConfiguration(new LineStopMap());
            builder.ApplyConfiguration(new ScheduleMap());
            builder.ApplyConfiguration(new ScheduledTripTemplateMap());
            builder.ApplyConfiguration(new TripStopTimeMap());

            builder.ApplyConfiguration(new DisruptionMap());
            builder.ApplyConfiguration(new DisruptionAffectedStopMap());
            builder.ApplyConfiguration(new OutboxMessageMap());

            builder.ApplyConfiguration(new TicketTypeMap());
            builder.ApplyConfiguration(new TicketMap());
            builder.ApplyConfiguration(new ValidationRecordMap());
            builder.ApplyConfiguration(new ValidationAttemptLogMap());
            builder.ApplyConfiguration(new TripOccupancyMap());
        }

        public PostgreSQLContext(DbContextOptions<PostgreSQLContext> options) : base(options)
        {
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default(CancellationToken))
        {
            var addedEntities = ChangeTracker.Entries().Where(E => E.State == EntityState.Added).ToList();

            addedEntities.ForEach(E =>
            {
                if (!typeof(Entity).IsInstanceOfType(E.Entity))
                {
                    return;
                }

                var createdAt = E.Property("CreatedAt").CurrentValue as DateTime?;
                if (createdAt is null || createdAt == DateTime.MinValue)
                {
                    E.Property("CreatedAt").CurrentValue = DateTime.UtcNow;
                }
            });

            var editedEntities = ChangeTracker.Entries().Where(E => E.State == EntityState.Modified).ToList();

            editedEntities.ForEach(E =>
            {
                if (!typeof(Entity).IsInstanceOfType(E.Entity))
                {
                    return;
                }

                var updatedAt = E.Property("UpdatedAt").CurrentValue as DateTime?;
                if (updatedAt is null || updatedAt == DateTime.MinValue || updatedAt < DateTime.UtcNow)
                {
                    E.Property("UpdatedAt").CurrentValue = DateTime.UtcNow;
                }
            });

            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
    }
}
