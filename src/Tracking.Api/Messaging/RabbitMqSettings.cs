
namespace Tracking.Api.Messaging;

public class RabbitMqSettings
{
    public string HostName { get; set; } = "localhost";

    public int Port { get; set; } = 5672;

    public string VirtualHost { get; set; } = "/";

    public string ExchangeName { get; set; } = "shipment.events";

    public string QueueName { get; set; } =
        "notification.shipment-events";

    public string RoutingKey { get; set; } =
        "shipment.updated";
}
