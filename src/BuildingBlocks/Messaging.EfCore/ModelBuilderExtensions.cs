using Microsoft.EntityFrameworkCore;
using Vendora.BuildingBlocks.Messaging.EfCore.Inbox;
using Vendora.BuildingBlocks.Messaging.EfCore.Outbox;

namespace Vendora.BuildingBlocks.Messaging.EfCore;

public static class ModelBuilderExtensions
{
    extension(ModelBuilder modelBuilder)
    {
        public ModelBuilder AddOutbox()
        {
            modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
            return modelBuilder;
        }

        public ModelBuilder AddInbox()
        {
            modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
            return modelBuilder;
        }
    }
}