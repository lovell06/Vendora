using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Vendora.BuildingBlocks.Messaging.EfCore.Inbox;

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("inbox_messages");
        builder.HasKey(message => message.Id);
        builder.HasIndex(message => new { message.ReceivedAt, message.Id })
            .IsDescending(false, false);

        builder.Property(message => message.Id)
            .HasColumnName("id");

        builder.Property(message => message.Type)
            .HasColumnName("type")
            .IsRequired();

        builder.Property(message => message.Payload)
            .HasColumnName("payload")
            .IsRequired();

        builder.Property(message => message.ReceivedAt)
            .HasColumnName("received_at")
            .IsRequired();
        
        builder.Property(message => message.Attempts)
            .HasColumnName("attempts")
            .IsRequired();

        builder.Property(message => message.ProcessedAt)
            .HasColumnName("processed_at")
            .IsRequired(false);

        builder.Property(message => message.NextAttemptAt)
            .HasColumnName("next_attempt_at")
            .IsRequired(false);

        builder.Property(message => message.LastError)
            .HasColumnName("last_error")
            .IsRequired(false);

        builder.Property(message => message.DeadAt)
            .HasColumnName("dead_at")
            .IsRequired(false);
    }
}