
using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Tracking.Api.Messaging;

public sealed class RabbitMqPublisher :
    IRabbitMqPublisher, IAsyncDisposable
{
    private readonly RabbitMqSettings _settings;
    private readonly IConfiguration _configuration;
    private readonly ILogger<RabbitMqPublisher> _logger;

    private readonly SemaphoreSlim _lock = new(1, 1);

    private IConnection? _connection;
    private IChannel? _channel;

    public RabbitMqPublisher(
        IOptions<RabbitMqSettings> options,
        IConfiguration configuration,
        ILogger<RabbitMqPublisher> logger)
    {
        _settings = options.Value;
        _configuration = configuration;
        _logger = logger;
    }

    private async Task EnsureConnectedAsync()
    {
        if (_connection?.IsOpen == true &&
            _channel?.IsOpen == true)
        {
            return;
        }

        await DisposeConnectionAsync();

        var username =
            _configuration["RabbitMq:UserName"]
            ?? throw new InvalidOperationException(
                "Missing RabbitMQ username.");

        var password =
            _configuration["RabbitMq:Password"]
            ?? throw new InvalidOperationException(
                "Missing RabbitMQ password.");

        var factory = new ConnectionFactory
        {
            HostName = _settings.HostName,
            Port = _settings.Port,
            VirtualHost = _settings.VirtualHost,
            UserName = username,
            Password = password,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(10),
            ClientProvidedName = "ParcelTracking-API"
        };

        _connection = await factory.CreateConnectionAsync();

        _channel = await _connection.CreateChannelAsync();

        // Tao Topic Exchange
        await _channel.ExchangeDeclareAsync(
            exchange: _settings.ExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false
        );

        // Tao Queue
        await _channel.QueueDeclareAsync(
            queue: _settings.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false
        );

        // Ket noi Queue voi Exchange
        await _channel.QueueBindAsync(
            queue: _settings.QueueName,
            exchange: _settings.ExchangeName,
            routingKey: _settings.RoutingKey
        );

        _logger.LogInformation(
            "Connected to RabbitMQ. Queue: {QueueName}",
            _settings.QueueName);
    }

    public async Task PublishShipmentUpdatedAsync(
        ShipmentEventMessage message,
        CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);

        try
        {
            await EnsureConnectedAsync();

            var body = JsonSerializer.SerializeToUtf8Bytes(
                message);

            var properties = new BasicProperties
            {
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
                MessageId = message.EventId
            };

            await _channel!.BasicPublishAsync(
                exchange: _settings.ExchangeName,
                routingKey: _settings.RoutingKey,
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken
            );

            _logger.LogInformation(
                "Published shipment event {EventId} for {TrackingCode}",
                message.EventId,
                message.TrackingCode);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task DisposeConnectionAsync()
    {
        if (_channel != null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }

        if (_connection != null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _lock.WaitAsync();

        try
        {
            await DisposeConnectionAsync();
        }
        finally
        {
            _lock.Release();
            _lock.Dispose();
        }
    }
}
