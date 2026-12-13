
using Microsoft.EntityFrameworkCore;
using Tracking.Api.Data;
using Tracking.Api.Models;
using Tracking.Api.Messaging;

// =============================================
// 1. CAU HINH UNG DUNG
// =============================================

var builder = WebApplication.CreateBuilder(args);

// Ket noi SQL Server
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

// Cau hinh RabbitMQ
builder.Services.Configure<RabbitMqSettings>(
    builder.Configuration.GetSection("RabbitMq")
);

// Dang ky RabbitMQ Publisher
builder.Services.AddSingleton<
    IRabbitMqPublisher,
    RabbitMqPublisher
>();

var app = builder.Build();

// Cac trang thai hop le
var allowedStatuses = new HashSet<string>(
    StringComparer.OrdinalIgnoreCase)
{
    "Created",
    "InTransit",
    "AtHub",
    "Delivered",
    "Failed"
};

// =============================================
// 2. KIEM TRA TRACKING API
// =============================================

app.MapGet("/", () =>
{
    return Results.Ok(new
    {
        service = "Parcel Tracking API",
        status = "Running",
        database = "SQL Server",
        messageBroker = "RabbitMQ",
        version = "3.0"
    });
});

// =============================================
// 3. API TAO BUU GUI
// POST /shipments
// =============================================

app.MapPost("/shipments",
    async Task<IResult> (
        CreateShipmentRequest request,
        AppDbContext db,
        IRabbitMqPublisher publisher) =>
{
    // Kiem tra du lieu
    if (string.IsNullOrWhiteSpace(request.Sender) ||
        string.IsNullOrWhiteSpace(request.Recipient) ||
        string.IsNullOrWhiteSpace(request.Location))
    {
        return Results.BadRequest(new
        {
            message = "Vui long nhap day du thong tin."
        });
    }

    // Sinh ma van don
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

    // Tao doi tuong buu gui
    var shipment = new Shipment
    {
        TrackingCode = trackingCode,
        Sender = request.Sender.Trim(),
        Recipient = request.Recipient.Trim(),
        CurrentStatus = "Created",
        CurrentLocation = request.Location.Trim(),
        CreatedAt = now
    };

    // Tao lich su ban dau
    shipment.History.Add(new ShipmentEvent
    {
        Status = "Created",
        Location = request.Location.Trim(),
        OccurredAt = now,
        Description = "Buu gui moi duoc tao."
    });

    // Luu vao SQL Server
    db.Shipments.Add(shipment);

    await db.SaveChangesAsync();

    app.Logger.LogInformation(
        "Created shipment {TrackingCode}",
        trackingCode
    );

    // Gui su kien sang RabbitMQ
    try
    {
        await publisher.PublishShipmentUpdatedAsync(
            new ShipmentEventMessage
            {
                EventType = "ShipmentCreated",
                TrackingCode = shipment.TrackingCode,
                Status = shipment.CurrentStatus,
                Location = shipment.CurrentLocation,
                OccurredAt = now,
                Description = "Buu gui moi duoc tao."
            }
        );

        app.Logger.LogInformation(
            "Published shipment created event {TrackingCode}",
            trackingCode
        );
    }
    catch (Exception ex)
    {
        app.Logger.LogError(
            ex,
            "Failed to publish shipment created event {TrackingCode}",
            trackingCode
        );

        return Results.Problem(
            title: "Buu gui da luu nhung khong gui duoc su kien RabbitMQ.",
            statusCode: 503
        );
    }

    return Results.Created(
        $"/shipments/{trackingCode}",
        shipment
    );
});

// =============================================
// 4. API TRA CUU BUU GUI
// GET /shipments/{trackingCode}
// =============================================

app.MapGet("/shipments/{trackingCode}",
    async Task<IResult> (
        string trackingCode,
        AppDbContext db) =>
{
    var shipment = await db.Shipments
        .Include(s => s.History)
        .AsNoTracking()
        .FirstOrDefaultAsync(
            s => s.TrackingCode == trackingCode
        );

    if (shipment == null)
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay buu gui."
        });
    }

    return Results.Ok(shipment);
});

// =============================================
// 5. API CAP NHAT TRANG THAI BUU GUI
// POST /shipments/{trackingCode}/events
// =============================================

app.MapPost("/shipments/{trackingCode}/events",
    async Task<IResult> (
        string trackingCode,
        AddShipmentEventRequest request,
        AppDbContext db,
        IRabbitMqPublisher publisher) =>
{
    // Tim buu gui trong SQL Server
    var shipment = await db.Shipments
        .Include(s => s.History)
        .FirstOrDefaultAsync(
            s => s.TrackingCode == trackingCode
        );

    if (shipment == null)
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay buu gui."
        });
    }

    // Kiem tra trang thai
    var status = allowedStatuses.FirstOrDefault(
        s => string.Equals(
            s,
            request.Status?.Trim(),
            StringComparison.OrdinalIgnoreCase
        )
    );

    if (status == null)
    {
        return Results.BadRequest(new
        {
            message = "Trang thai khong hop le."
        });
    }

    // Kiem tra vi tri
    if (string.IsNullOrWhiteSpace(request.Location))
    {
        return Results.BadRequest(new
        {
            message = "Vi tri khong duoc de trong."
        });
    }

    var now = DateTimeOffset.UtcNow;

    // Tao su kien moi
    var newEvent = new ShipmentEvent
    {
        ShipmentId = shipment.Id,
        Status = status,
        Location = request.Location.Trim(),
        OccurredAt = now,
        Description = request.Description?.Trim()
            ?? "Cap nhat hanh trinh."
    };

    // Cap nhat thong tin hien tai
    shipment.CurrentStatus = status;
    shipment.CurrentLocation = request.Location.Trim();

    // Them lich su
    shipment.History.Add(newEvent);

    // Luu SQL Server truoc
    await db.SaveChangesAsync();

    app.Logger.LogInformation(
        "Shipment {TrackingCode} updated to {Status}",
        trackingCode,
        status
    );

    // Gui su kien sang RabbitMQ
    try
    {
        await publisher.PublishShipmentUpdatedAsync(
            new ShipmentEventMessage
            {
                EventType = "ShipmentStatusChanged",
                TrackingCode = shipment.TrackingCode,
                Status = status,
                Location = shipment.CurrentLocation,
                OccurredAt = now,
                Description = newEvent.Description
            }
        );

        app.Logger.LogInformation(
            "Published shipment update event {TrackingCode}",
            trackingCode
        );
    }
    catch (Exception ex)
    {
        app.Logger.LogError(
            ex,
            "Failed to publish shipment update event {TrackingCode}",
            trackingCode
        );

        return Results.Problem(
            title: "Buu gui da duoc cap nhat nhung khong gui duoc su kien RabbitMQ.",
            statusCode: 503
        );
    }

    return Results.Ok(shipment);
});

// =============================================
// 6. API XEM LICH SU HANH TRINH
// GET /shipments/{trackingCode}/history
// =============================================

app.MapGet("/shipments/{trackingCode}/history",
    async Task<IResult> (
        string trackingCode,
        AppDbContext db) =>
{
    // Tim buu gui
    var shipment = await db.Shipments
        .AsNoTracking()
        .FirstOrDefaultAsync(
            s => s.TrackingCode == trackingCode
        );

    if (shipment == null)
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay buu gui."
        });
    }

    // Lay toan bo lich su
    var history = await db.ShipmentEvents
        .Where(e => e.ShipmentId == shipment.Id)
        .OrderBy(e => e.OccurredAt)
        .AsNoTracking()
        .ToListAsync();

    return Results.Ok(history);
});

// =============================================
// 7. KHOI DONG UNG DUNG
// =============================================

app.Run();

// =============================================
// 8. DTO NHAN DU LIEU TU CLIENT
// =============================================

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
