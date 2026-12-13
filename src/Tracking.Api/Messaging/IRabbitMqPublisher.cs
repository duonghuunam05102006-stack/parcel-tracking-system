
namespace Tracking.Api.Messaging;

public interface IRabbitMqPublisher
{
    Task PublishShipmentUpdatedAsync(
        ShipmentEventMessage message,
        CancellationToken cancellationToken = default
    );
}
