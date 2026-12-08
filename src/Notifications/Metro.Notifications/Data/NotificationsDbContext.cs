using Metro.Notifications.Domain;
using Microsoft.EntityFrameworkCore;

namespace Metro.Notifications.Data
{
    public sealed class NotificationsDbContext : DbContext
    {
        public const string SchemaName = "notifications";

        public DbSet<Subscription> Subscriptions => Set<Subscription>();
        public DbSet<InAppNotification> InAppNotifications => Set<InAppNotification>();
        public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

        public NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : base(options)
        {
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema(SchemaName);

            modelBuilder.Entity<Subscription>(b =>
            {
                b.ToTable("Subscription");
                b.HasKey(x => x.Id);
                b.Property(x => x.OwnerUserId).IsRequired();
                b.Property(x => x.TargetType).IsRequired();
                b.Property(x => x.TargetId).IsRequired();
                b.Property(x => x.EmailEnabled).IsRequired();
                b.Property(x => x.InAppEnabled).IsRequired();
                b.Property(x => x.IsMuted).IsRequired();
                b.Property(x => x.SubscriberEmail).HasMaxLength(256);
                b.Property(x => x.CreatedAtUtc).IsRequired();

                b.HasIndex(x => new { x.OwnerUserId, x.TargetType, x.TargetId })
                    .IsUnique()
                    .HasDatabaseName("UX_Subscription_Owner_Target");
                b.HasIndex(x => new { x.TargetType, x.TargetId })
                    .HasDatabaseName("IX_Subscription_Target");
            });

            modelBuilder.Entity<InAppNotification>(b =>
            {
                b.ToTable("InAppNotification");
                b.HasKey(x => x.Id);
                b.Property(x => x.OwnerUserId).IsRequired();
                b.Property(x => x.SourceMessageId).IsRequired();
                b.Property(x => x.EventType).IsRequired().HasMaxLength(128);
                b.Property(x => x.CorrelationId).IsRequired().HasMaxLength(128);
                b.Property(x => x.Title).IsRequired().HasMaxLength(256);
                b.Property(x => x.Body).IsRequired().HasMaxLength(2000);
                b.Property(x => x.EmailDispatched).IsRequired();
                b.Property(x => x.CreatedAtUtc).IsRequired();
                b.Property(x => x.ReadAtUtc);

                b.HasIndex(x => new { x.SourceMessageId, x.OwnerUserId })
                    .IsUnique()
                    .HasDatabaseName("UX_Notification_Message_User");
                b.HasIndex(x => new { x.OwnerUserId, x.CreatedAtUtc })
                    .HasDatabaseName("IX_Notification_Owner_Created");
            });

            modelBuilder.Entity<ProcessedMessage>(b =>
            {
                b.ToTable("ProcessedMessage");
                b.HasKey(x => x.MessageId);
                b.Property(x => x.EventType).IsRequired().HasMaxLength(128);
                b.Property(x => x.CorrelationId).IsRequired().HasMaxLength(128);
                b.Property(x => x.ProcessedAtUtc).IsRequired();
            });
        }
    }
}
