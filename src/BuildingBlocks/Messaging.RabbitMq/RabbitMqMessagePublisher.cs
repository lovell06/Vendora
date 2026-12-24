using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Vendora.BuildingBlocks.Messaging.Abstractions;
using Vendora.BuildingBlocks.Messaging.Messages;

namespace Vendora.BuildingBlocks.Messaging.RabbitMq;

public sealed class RabbitMqMessagePublisher(
    IOptions<RabbitMqOptions> options, 
    ILogger<RabbitMqMessagePublisher> logger) : IMessagePublisher, IAsyncDisposable
{
    private readonly RabbitMqOptions _options = options.Value;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;
    private bool _disposed;

    public async Task PublishAsync(IntegrationMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(message.Type);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(_options.PublishTimeoutSeconds));
        var token = timeout.Token;

        await _gate.WaitAsync(token);

        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _channel = await EnsureChannelAsync(token);

            var properties = new BasicProperties
            {
                MessageId = message.Id.ToString(),
                Type = message.Type,
                ContentType = "application/json",
                ContentEncoding = "utf-8",
                DeliveryMode = DeliveryModes.Persistent,
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            };

            var body = JsonSerializer.SerializeToUtf8Bytes(message);

            await _channel.BasicPublishAsync(
                exchange: _options.Exchange,
                routingKey: message.Type,
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: token);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            await ResetAsync();
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IChannel> EnsureChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true })
            return _channel;

        await ResetAsync();

        var factory = RabbitMqConnectionFactory.Create(_options, $"{Environment.MachineName}:publisher");
        _connection = await factory.CreateConnectionAsync(ct);
        _channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true), ct);

        await RabbitMqConnectionFactory.ExchangeDeclareAsync(_channel, _options, ct);

        return _channel;
    }

    private async Task ResetAsync()
    {
        if (_channel is not null)
        {
            try
            {
                await _channel.DisposeAsync();
            }
            catch (Exception e)
            {
                logger.LogDebug(e, "Closing the RabbitMQ channel failed.");
            }

            _channel = null;
        }

        if (_connection is not null)
        {
            try
            {
                await _connection.DisposeAsync();
            }
            catch (Exception e)
            {
                logger.LogDebug(e, "Closing the RabbitMQ connection failed.");
            }

            _connection = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync();

        try
        {
            if (_disposed)
                return;

            _disposed = true;
            await ResetAsync();
        }
        finally
        {
            _gate.Release();
        }
    }
}