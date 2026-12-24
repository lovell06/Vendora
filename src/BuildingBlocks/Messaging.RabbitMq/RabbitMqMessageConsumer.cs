using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Vendora.BuildingBlocks.Messaging.Abstractions;
using Vendora.BuildingBlocks.Messaging.Messages;

namespace Vendora.BuildingBlocks.Messaging.RabbitMq;

public sealed class RabbitMqMessageConsumer(
    IOptions<RabbitMqOptions> rabbitMqOptions,
    IOptions<RabbitMqConsumerOptions> consumerOptions,
    IEventTypeRegistry registry,
    IServiceScopeFactory scopeFactory,
    IServiceProviderIsService isService,
    ILogger<RabbitMqMessageConsumer> logger) : BackgroundService
{
    private static readonly TimeSpan[] Backoff =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(30)
    ];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        uint failures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            var startedAt = DateTimeOffset.UtcNow;
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.LogError(
                    e, "Consuming queue {Queue} failed. Reconnecting.", consumerOptions.Value.QueueName);
            }

            failures = DateTimeOffset.UtcNow - startedAt > TimeSpan.FromMinutes(1) ? 0 : failures + 1;
            var delay = Backoff[Math.Min(failures, Backoff.Length - 1)];

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch(OperationCanceledException)
            {
                break;
            }
        }

    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        var rabbit = rabbitMqOptions.Value;
        var sub = consumerOptions.Value;

        var factory = RabbitMqConnectionFactory.Create(rabbit, $"{sub.QueueName}:consumer");
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        var closed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.ConnectionShutdownAsync += (_, args) =>
        {
            closed.TrySetResult(args.ReplyText);
            return Task.CompletedTask;
        };
        channel.ChannelShutdownAsync += (_, args) =>
        {
            closed.TrySetResult(args.ReplyText);
            return Task.CompletedTask;
        };

        await PrepareRabbitMqAsync(channel, rabbit, sub, ct);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (sender, delivery) 
            => OnReceivedAsync(((AsyncEventingBasicConsumer)sender).Channel, delivery, closed, ct);
        
        await channel.BasicConsumeAsync(
            queue: sub.QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: ct);

        logger.LogInformation("Consuming queue {Queue}.", sub.QueueName);

        var reason = await closed.Task.WaitAsync(ct);

        logger.LogWarning(
            "Stopped consuming queue {Queue}: {Reason}. Reconnecting.", sub.QueueName, reason);
    }

    private async Task PrepareRabbitMqAsync(
        IChannel channel, 
        RabbitMqOptions rabbit, 
        RabbitMqConsumerOptions sub, 
        CancellationToken ct)
    {
        await RabbitMqConnectionFactory.ExchangeDeclareAsync(channel, rabbit, ct);

        // Declare queue
        await channel.QueueDeclareAsync(
            queue: sub.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-queue-type"] = "quorum",
                ["x-delivery-limit"] = -1
            },
            cancellationToken: ct);

        var subcribed = registry.EventTypes()
            .Where(t
                => isService.IsService(typeof(IIntegrationEventHandler<>).MakeGenericType(t)))
            .Select(t => registry[t]);
        
        // Bind exchange - queue
        foreach (var bindingKey in subcribed)
        {
            await channel.QueueBindAsync(
                queue: sub.QueueName,
                exchange: rabbit.Exchange,
                routingKey: bindingKey,
                cancellationToken: ct);
        }

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: sub.PrefetchCount,
            global: false,
            cancellationToken: ct);
    }

    private async Task OnReceivedAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery, 
        TaskCompletionSource<string> closed,
        CancellationToken ct)
    {
        var envelope = ToInboxEnvelope(delivery);

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            var writer = scope.ServiceProvider.GetRequiredService<IInboxMessageWriter>();

            await writer.SaveAsync(envelope, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }
        catch (Exception e)
        {
            logger.LogError(
                e, "Storing message {MessageId} ({MessageType}) failed. It goes back to the queue.",
                envelope.Id, envelope.Type);

            await channel.BasicNackAsync(
                delivery.DeliveryTag, 
                multiple: false, 
                requeue: true,
                cancellationToken: CancellationToken.None);

            closed.TrySetResult("a message could not be stored");
            return;
        }

        await channel.BasicAckAsync(
            delivery.DeliveryTag,
            multiple: false,
            cancellationToken: CancellationToken.None);
    }

    private InboxEnvelope ToInboxEnvelope(BasicDeliverEventArgs delivery)
    {
        var props = delivery.BasicProperties;
        string? error = null;
        var body = delivery.Body.Span;

        if (!Guid.TryParse(props.MessageId, out var id))
        {
            id = Guid.CreateVersion7();
            error = "Missing or invalid MessageId.";
        }

        var type = props.Type;
        if (string.IsNullOrWhiteSpace(type))
        {
            type = "unknown";
            error ??= "Missing Type.";
        }

        if (error is null)
        {
            try
            {
                var message = JsonSerializer.Deserialize<IntegrationMessage>(body);
                if (message is not null)
                    return new InboxEnvelope(id, type, message.Payload, error);

                error = "Empty envelope.";
            }
            catch (JsonException e)
            {
                error = $"Invalid envelope {e.Message}";
            }
        }

        return new InboxEnvelope(id, type, Encoding.UTF8.GetString(body), error);
    }
}