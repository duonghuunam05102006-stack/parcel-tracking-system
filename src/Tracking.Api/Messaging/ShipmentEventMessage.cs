
namespace Tracking.Api.Messaging;

public sealed record ShipmentEventMessage
{
    public string EventId { get; init; } =
        Guid.NewGuid().ToString();

    public string EventType { get; init; } =
        "ShipmentStatusChanged";

    public string TrackingCode { get; init; } = "";

    public string Status { get; init; } = "";

    public string Location { get; init; } = "";

    public DateTimeOffset OccurredAt { get; init; }

    public string Description { get; init; } = "";
}
