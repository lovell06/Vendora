```
src/BuildingBlocks/
├── Messaging/                                   Vendora.BuildingBlocks.Messaging
│   ├── Vendora.BuildingBlocks.Messaging.csproj  (chỉ Microsoft.Extensions.DependencyInjection.Abstractions
│   │                                             + Microsoft.Extensions.Logging.Abstractions)
│   ├── Abstractions/
│   │   ├── IIntegrationEvent.cs
│   │   ├── IIntegrationEventHandler.cs
│   │   ├── IIntegrationEventDispatcher.cs
│   │   ├── IEventTypeRegistry.cs
│   │   ├── IIntegrationEventOutbox.cs           (MỚI, Application dùng)
│   │   ├── IMessagePublisher.cs                 (đổi tên từ IEventBus, chỉ OutboxPublisher dùng)
│   │   └── IInboxWriter.cs                      (MỚI, consumer transport dùng)
│   ├── Messages/
│   │   ├── IntegrationMessage.cs                (envelope, giữ nguyên)
│   │   └── InboxEnvelope.cs                     (MỚI)
│   ├── Dispatching/IntegrationEventDispatcher.cs
│   ├── TypeRegistry/EventTypeRegistry.cs
│   └── DependencyInjection.cs                   AddMessaging(cfg => cfg.Map<T>("name")), AddIntegrationEventHandler<TEvent, THandler>()
│
├── Messaging.RabbitMq/                          Vendora.BuildingBlocks.Messaging.RabbitMq
│   ├── Vendora.BuildingBlocks.Messaging.RabbitMq.csproj  (→ Messaging, RabbitMQ.Client, Microsoft.Extensions.Hosting.Abstractions, Options)
│   ├── RabbitMqOptions.cs                       (SectionName "RabbitMq" giữ nguyên)
│   ├── RabbitMqConsumerOptions.cs               (SectionName "RabbitMqConsumer" giữ nguyên)
│   ├── RabbitMqMessagePublisher.cs              (từ RabbitMqEventBus)
│   ├── RabbitMqConsumer.cs                      (reconnect loop; gọi IInboxWriter thay vì dispatcher)
│   └── DependencyInjection.cs                   AddRabbitMqPublisher(), AddRabbitMqConsumer()
│
└── Messaging.EntityFrameworkCore/               Vendora.BuildingBlocks.Messaging.EntityFrameworkCore
    ├── Vendora.BuildingBlocks.Messaging.EntityFrameworkCore.csproj (→ Messaging, Microsoft.EntityFrameworkCore.Relational
    │                                             cùng phiên bản EF mà Infrastructure đang dùng, Hosting.Abstractions)
    ├── ModelBuilderExtensions.cs                modelBuilder.AddOutbox(), modelBuilder.AddInbox()
    ├── Outbox/
    │   ├── OutboxMessage.cs
    │   ├── OutboxMessageConfiguration.cs
    │   ├── EfCoreIntegrationEventOutbox.cs      (TDbContext) : IIntegrationEventOutbox
    │   ├── OutboxPublisher.cs                   (TDbContext) : BackgroundService  — thay 3 OutboxMessageWorker
    │   └── OutboxOptions.cs                     BatchSize, PollInterval, MaxAttempts, Backoff
    ├── Inbox/
    │   ├── InboxMessage.cs
    │   ├── InboxMessageConfiguration.cs
    │   ├── EfCoreInboxWriter.cs                 (TDbContext) : IInboxWriter
    │   ├── InboxProcessor.cs                    (TDbContext) : BackgroundService
    │   └── InboxOptions.cs
    ├── Cleanup/MessageCleanupService.cs         (TDbContext): xóa outbox/inbox đã xử lý quá Retention
    └── DependencyInjection.cs                   AddOutbox<TDbContext>(), AddOutboxPublisher<TDbContext>(),
                                                 AddInbox<TDbContext>()
```