namespace Vendora.BuildingBlocks.Messaging.RabbitMq;

public sealed class RabbitMqConsumerOptions
{
    public const string SectionName = "RabbitMqConsumer";

    public string QueueName { get; set; } = null!;
    public ushort PrefetchCount { get; init; } = 1;
}