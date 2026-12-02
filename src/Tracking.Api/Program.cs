
using System.Collections.Concurrent;

var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

// Kho dữ liệu tạm thời
var shipments = new ConcurrentDictionary<string, Shipment>(
    StringComparer.OrdinalIgnoreCase);

var allowedStatuses = new[]
{
    "Created",
    "InTransit",
    "AtHub",
    "Delivered",
    "Failed"
};

// Trang kiểm tra API
app.MapGet("/", () =>
{
    return Results.Ok(new
    {
        service = "Parcel Tracking API",
        status = "Running",
        version = "1.0"
    });
});

// 1. Tạo bưu gửi
app.MapPost("/shipments", (CreateShipmentRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Sender) ||
        string.IsNullOrWhiteSpace(request.Recipient) ||
        string.IsNullOrWhiteSpace(request.Location))
    {
        return (IResult)Results.BadRequest(new
        {
            message = "Vui long nhap day du thong tin."
        });
    }

    string trackingCode;

    do
    {
        trackingCode =
            $"PS{DateTimeOffset.UtcNow:yyyyMMddHHmmss}{Random.Shared.Next(1000, 10000)}";
    }
    while (shipments.ContainsKey(trackingCode));

    var now = DateTimeOffset.UtcNow;

    var shipment = new Shipment
    {
        TrackingCode = trackingCode,
        Sender = request.Sender.Trim(),
        Recipient = request.Recipient.Trim(),
        CurrentStatus = "Created",
        CurrentLocation = request.Location.Trim(),
        CreatedAt = now,
        History = new List<ShipmentEvent>
        {
            new ShipmentEvent(
                "Created",
                request.Location.Trim(),
                now,
                "Buu gui moi duoc tao."
            )
        }
    };

    if (!shipments.TryAdd(trackingCode, shipment))
    {
        return (IResult)Results.Problem(
            "Khong the tao buu gui.");
    }

    app.Logger.LogInformation(
        "Created shipment {TrackingCode}",
        trackingCode);

    return (IResult)Results.Created(
        $"/shipments/{trackingCode}",
        shipment);
});

// 2. Tra cuu buu gui
app.MapGet(
    "/shipments/{trackingCode}",
    (string trackingCode) =>
{
    if (!shipments.TryGetValue(
        trackingCode, out var shipment))
    {
        return (IResult)Results.NotFound(new
        {
            message = "Khong tim thay buu gui."
        });
    }

    return (IResult)Results.Ok(shipment);
});

// 3. Cap nhat trang thai buu gui
app.MapPost(
    "/shipments/{trackingCode}/events",
    (string trackingCode, AddShipmentEventRequest request) =>
{
    if (!shipments.TryGetValue(
        trackingCode, out var shipment))
    {
        return (IResult)Results.NotFound(new
        {
            message = "Khong tim thay buu gui."
        });
    }

    var status = allowedStatuses.FirstOrDefault(
        s => string.Equals(
            s,
            request.Status,
            StringComparison.OrdinalIgnoreCase));

    if (status == null)
    {
        return (IResult)Results.BadRequest(new
        {
            message = "Trang thai khong hop le."
        });
    }

    if (string.IsNullOrWhiteSpace(request.Location))
    {
        return (IResult)Results.BadRequest(new
        {
            message = "Vi tri khong duoc de trong."
        });
    }

    var newEvent = new ShipmentEvent(
        status,
        request.Location.Trim(),
        DateTimeOffset.UtcNow,
        request.Description ?? "Cap nhat hanh trinh."
    );

    lock (shipment.History)
    {
        shipment.CurrentStatus = status;
        shipment.CurrentLocation = request.Location.Trim();

        shipment.History.Add(newEvent);
    }

    app.Logger.LogInformation(
        "Shipment {TrackingCode} changed to {Status}",
        trackingCode,
        status);

    return (IResult)Results.Ok(shipment);
});

// 4. Xem lich su hanh trinh
app.MapGet(
    "/shipments/{trackingCode}/history",
    (string trackingCode) =>
{
    if (!shipments.TryGetValue(
        trackingCode, out var shipment))
    {
        return (IResult)Results.NotFound(new
        {
            message = "Khong tim thay buu gui."
        });
    }

    lock (shipment.History)
    {
        return (IResult)Results.Ok(
            shipment.History.ToArray());
    }
});

app.Run();

// ===============================
// MODELS
// ===============================

public sealed class Shipment
{
    public string TrackingCode { get; set; } = "";

    public string Sender { get; set; } = "";

    public string Recipient { get; set; } = "";

    public string CurrentStatus { get; set; } = "";

    public string CurrentLocation { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public List<ShipmentEvent> History { get; set; } = new();
}

public sealed record ShipmentEvent(
    string Status,
    string Location,
    DateTimeOffset OccurredAt,
    string Description
);

public sealed record CreateShipmentRequest(
    string Sender,
    string Recipient,
    string Location
);

public sealed record AddShipmentEventRequest(
    string Status,
    string Location,
    string? Description = null
);
