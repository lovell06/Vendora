using RabbitMQ.Client;

namespace Vendora.BuildingBlocks.Messaging.RabbitMq;

internal static class RabbitMqConnectionFactory
{
    public static ConnectionFactory Create(
        RabbitMqOptions options,
        string clientName)
    {
        return new ConnectionFactory
        {
            HostName = options.Host,
            Port = options.Port,
            VirtualHost = options.VirtualHost,
            UserName = options.UserName,
            Password = options.Password,

            AutomaticRecoveryEnabled = false,
            TopologyRecoveryEnabled = false,

            ClientProvidedName = clientName,

            RequestedHeartbeat = TimeSpan.FromSeconds(30),
            ConsumerDispatchConcurrency = 1
        };
    }

    public static Task ExchangeDeclareAsync(
        IChannel channel,
        RabbitMqOptions options,
        CancellationToken ct)
    {
        return channel.ExchangeDeclareAsync(
            exchange: options.Exchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: ct);
    }
}