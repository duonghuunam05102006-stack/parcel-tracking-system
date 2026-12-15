
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Notification.Service;

public sealed class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly IConfiguration _configuration;

    public Worker(
        ILogger<Worker> logger,
        IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var host = _configuration["RabbitMq:HostName"]
            ?? "localhost";

        var port = _configuration.GetValue<int>(
            "RabbitMq:Port", 5672);

        var virtualHost =
            _configuration["RabbitMq:VirtualHost"] ?? "/";

        var exchange =
            _configuration["RabbitMq:ExchangeName"]
            ?? "shipment.events";

        var queue =
            _configuration["RabbitMq:QueueName"]
            ?? "notification.shipment-events";

        var routingKey =
            _configuration["RabbitMq:RoutingKey"]
            ?? "shipment.updated";

        var username =
            _configuration["RabbitMq:UserName"]
            ?? throw new InvalidOperationException(
                "Missing RabbitMQ username.");

        var password =
            _configuration["RabbitMq:Password"]
            ?? throw new InvalidOperationException(
                "Missing RabbitMQ password.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var factory = new ConnectionFactory
                {
                    HostName = host,
                    Port = port,
                    VirtualHost = virtualHost,
                    UserName = username,
                    Password = password,

                    AutomaticRecoveryEnabled = true,

                    NetworkRecoveryInterval =
                        TimeSpan.FromSeconds(10),

                    ClientProvidedName =
                        "ParcelTracking-Notification-Service"
                };

                await using var connection =
                    await factory.CreateConnectionAsync(
                        stoppingToken);

                await using var channel =
                    await connection.CreateChannelAsync(
                        cancellationToken: stoppingToken);

                // Dam bao Exchange ton tai
                await channel.ExchangeDeclareAsync(
                    exchange: exchange,
                    type: ExchangeType.Topic,
                    durable: true,
                    autoDelete: false,
                    cancellationToken: stoppingToken);

                // Dam bao Queue ton tai
                await channel.QueueDeclareAsync(
                    queue: queue,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    cancellationToken: stoppingToken);

                // Ket noi Queue voi Exchange
                await channel.QueueBindAsync(
                    queue: queue,
                    exchange: exchange,
                    routingKey: routingKey,
                    cancellationToken: stoppingToken);

                // Moi lan chi xu ly mot message
                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: stoppingToken);

                var consumer =
                    new AsyncEventingBasicConsumer(channel);

                consumer.ReceivedAsync += async (_, ea) =>
                {
                    // Doc message ngay trong callback
                    var body = ea.Body.ToArray();

                    try
                    {
                        var message =
                            JsonSerializer.Deserialize<ShipmentEventMessage>(
                                body);

                        if (message == null)
                        {
                            throw new JsonException(
                                "Invalid shipment event message.");
                        }

                        // Xu ly thong bao
                        _logger.LogInformation(
                            "====================================");

                        _logger.LogInformation(
                            "NHAN DUOC SU KIEN BUU GUI");

                        _logger.LogInformation(
                            "Event ID: {EventId}",
                            message.EventId);

                        _logger.LogInformation(
                            "Event Type: {EventType}",
                            message.EventType);

                        _logger.LogInformation(
                            "Ma van don: {TrackingCode}",
                            message.TrackingCode);

                        _logger.LogInformation(
                            "Trang thai: {Status}",
                            message.Status);

                        _logger.LogInformation(
                            "Vi tri: {Location}",
                            message.Location);

                        _logger.LogInformation(
                            "Thoi gian: {OccurredAt}",
                            message.OccurredAt);

                        _logger.LogInformation(
                            "Noi dung: {Description}",
                            message.Description);

                        _logger.LogInformation(
                            "====================================");

                        // Xac nhan xu ly thanh cong
                        await channel.BasicAckAsync(
                            ea.DeliveryTag,
                            multiple: false);
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogError(
                            ex,
                            "Invalid shipment event JSON.");

                        // Khong dua message loi quay lai queue
                        await channel.BasicNackAsync(
                            ea.DeliveryTag,
                            multiple: false,
                            requeue: false);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(
                            ex,
                            "Shipment event processing failed.");

                        // Dua message loi tam thoi tro lai queue
                        await channel.BasicNackAsync(
                            ea.DeliveryTag,
                            multiple: false,
                            requeue: true);
                    }
                };

                await channel.BasicConsumeAsync(
                    queue: queue,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                _logger.LogInformation(
                    "Notification Service connected to RabbitMQ.");

                _logger.LogInformation(
                    "Listening on queue: {Queue}",
                    queue);

                // Duy tri consumer cho den khi ung dung dung
                await Task.Delay(
                    Timeout.Infinite,
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "RabbitMQ connection failed. Retrying in 5 seconds.");

                try
                {
                    await Task.Delay(
                        TimeSpan.FromSeconds(5),
                        stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}

// DTO nhan su kien tu Tracking API
public sealed class ShipmentEventMessage
{
    public string EventId { get; set; } = "";

    public string EventType { get; set; } = "";

    public string TrackingCode { get; set; } = "";

    public string Status { get; set; } = "";

    public string Location { get; set; } = "";

    public DateTimeOffset OccurredAt { get; set; }

    public string Description { get; set; } = "";
}
