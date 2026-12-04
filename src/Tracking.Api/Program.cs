
using Microsoft.EntityFrameworkCore;
using Tracking.Api.Data;
using Tracking.Api.Models;

var builder = WebApplication.CreateBuilder(args);

// Dang ky SQL Server va Entity Framework Core
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

var app = builder.Build();

var allowedStatuses = new[]
{
    "Created",
    "InTransit",
    "AtHub",
    "Delivered",
    "Failed"
};

// Kiem tra Tracking API
app.MapGet("/", () =>
{
    return Results.Ok(new
    {
        service = "Parcel Tracking API",
        status = "Running",
        database = "SQL Server",
        version = "2.0"
    });
});

// 1. TAO BUU GUI
app.MapPost("/shipments",
    async Task<IResult> (
        CreateShipmentRequest request,
        AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(request.Sender) ||
        string.IsNullOrWhiteSpace(request.Recipient) ||
        string.IsNullOrWhiteSpace(request.Location))
    {
        return Results.BadRequest(new
        {
            message = "Vui long nhap day du thong tin."
        });
    }

    string trackingCode;

    do
    {
        trackingCode =
            $"PS{DateTimeOffset.UtcNow:yyyyMMddHHmmss}"
            + Random.Shared.Next(1000, 10000);
    }
    while (await db.Shipments.AnyAsync(
        s => s.TrackingCode == trackingCode));

    var now = DateTimeOffset.UtcNow;

    var shipment = new Shipment
    {
        TrackingCode = trackingCode,
        Sender = request.Sender.Trim(),
        Recipient = request.Recipient.Trim(),
        CurrentStatus = "Created",
        CurrentLocation = request.Location.Trim(),
        CreatedAt = now
    };

    shipment.History.Add(new ShipmentEvent
    {
        Status = "Created",
        Location = request.Location.Trim(),
        OccurredAt = now,
        Description = "Buu gui moi duoc tao."
    });

    db.Shipments.Add(shipment);

    await db.SaveChangesAsync();

    return Results.Created(
        $"/shipments/{trackingCode}",
        shipment);
});

// 2. TRA CUU BUU GUI
app.MapGet("/shipments/{trackingCode}",
    async Task<IResult> (
        string trackingCode,
        AppDbContext db) =>
{
    var shipment = await db.Shipments
        .Include(s => s.History)
        .AsNoTracking()
        .FirstOrDefaultAsync(
            s => s.TrackingCode == trackingCode);

    if (shipment == null)
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay buu gui."
        });
    }

    return Results.Ok(shipment);
});

// 3. CAP NHAT TRANG THAI BUU GUI
app.MapPost("/shipments/{trackingCode}/events",
    async Task<IResult> (
        string trackingCode,
        AddShipmentEventRequest request,
        AppDbContext db) =>
{
    var shipment = await db.Shipments
        .Include(s => s.History)
        .FirstOrDefaultAsync(
            s => s.TrackingCode == trackingCode);

    if (shipment == null)
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay buu gui."
        });
    }

    var status = allowedStatuses.FirstOrDefault(
        s => string.Equals(
            s,
            request.Status?.Trim(),
            StringComparison.OrdinalIgnoreCase));

    if (status == null)
    {
        return Results.BadRequest(new
        {
            message = "Trang thai khong hop le."
        });
    }

    if (string.IsNullOrWhiteSpace(request.Location))
    {
        return Results.BadRequest(new
        {
            message = "Vi tri khong duoc de trong."
        });
    }

    var newEvent = new ShipmentEvent
    {
        ShipmentId = shipment.Id,
        Status = status,
        Location = request.Location.Trim(),
        OccurredAt = DateTimeOffset.UtcNow,
        Description = request.Description
            ?? "Cap nhat hanh trinh."
    };

    shipment.CurrentStatus = status;
    shipment.CurrentLocation = request.Location.Trim();

    shipment.History.Add(newEvent);

    await db.SaveChangesAsync();

    return Results.Ok(shipment);
});

// 4. XEM LICH SU HANH TRINH
app.MapGet("/shipments/{trackingCode}/history",
    async Task<IResult> (
        string trackingCode,
        AppDbContext db) =>
{
    var shipmentExists = await db.Shipments
        .AnyAsync(s => s.TrackingCode == trackingCode);

    if (!shipmentExists)
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay buu gui."
        });
    }

    var history = await db.ShipmentEvents
        .Where(e => e.Shipment != null &&
                    e.Shipment.TrackingCode == trackingCode)
        .OrderBy(e => e.OccurredAt)
        .AsNoTracking()
        .ToListAsync();

    return Results.Ok(history);
});

app.Run();

// DTO NHAN DU LIEU TU CLIENT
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
