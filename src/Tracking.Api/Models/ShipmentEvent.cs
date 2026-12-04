using System.Text.Json.Serialization;

namespace Tracking.Api.Models;

public class ShipmentEvent
{
    public int Id { get; set; }

    public int ShipmentId { get; set; }

    [JsonIgnore]
    public Shipment? Shipment { get; set; }

    public string Status { get; set; } = string.Empty;

    public string Location { get; set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; set; }

    public string Description { get; set; } = string.Empty;
}