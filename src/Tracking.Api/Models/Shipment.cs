namespace Tracking.Api.Models;

public class Shipment
{
    public int Id { get; set; }

    public string TrackingCode { get; set; } = string.Empty;

    public string Sender { get; set; } = string.Empty;

    public string Recipient { get; set; } = string.Empty;

    public string CurrentStatus { get; set; } = "Created";

    public string CurrentLocation { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public List<ShipmentEvent> History { get; set; } = new();
}