
using Microsoft.EntityFrameworkCore;
using ShipmentEntity = Tracking.Api.Models.Shipment;
using ShipmentEventEntity = Tracking.Api.Models.ShipmentEvent;

namespace Tracking.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<ShipmentEntity> Shipments => Set<ShipmentEntity>();

    public DbSet<ShipmentEventEntity> ShipmentEvents =>
        Set<ShipmentEventEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Cau hinh bang Shipments
        modelBuilder.Entity<ShipmentEntity>(entity =>
        {
            entity.HasKey(s => s.Id);

            entity.HasIndex(s => s.TrackingCode)
                  .IsUnique();

            entity.Property(s => s.TrackingCode)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(s => s.Sender)
                  .IsRequired()
                  .HasMaxLength(150);

            entity.Property(s => s.Recipient)
                  .IsRequired()
                  .HasMaxLength(150);

            entity.Property(s => s.CurrentStatus)
                  .IsRequired()
                  .HasMaxLength(30);

            entity.Property(s => s.CurrentLocation)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.HasMany(s => s.History)
                  .WithOne(e => e.Shipment)
                  .HasForeignKey(e => e.ShipmentId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // Cau hinh bang ShipmentEvents
        modelBuilder.Entity<ShipmentEventEntity>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Status)
                  .IsRequired()
                  .HasMaxLength(30);

            entity.Property(e => e.Location)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(e => e.Description)
                  .IsRequired()
                  .HasMaxLength(500);

            entity.HasIndex(e => new
            {
                e.ShipmentId,
                e.OccurredAt
            });
        });
    }
}
