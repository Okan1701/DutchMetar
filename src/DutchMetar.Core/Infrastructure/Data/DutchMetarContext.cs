using DutchMetar.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DutchMetar.Core.Infrastructure.Data;

public class DutchMetarContext : DbContext
{
    public DbSet<Airport> Airports { get; set; }
    
    public DbSet<Metar> Metars { get; set; }
    
    public DbSet<MetarCeiling> MetarCeilings { get; set; }
    
    public DbSet<Taf> Tafs { get; set; }

    public DbSet<TafForecast> TafForecasts { get; set; }

    public DbSet<TafForecastCloudLayer> TafForecastCloudLayers { get; set; }
    
    public DbSet<KnmiMetarFile> KnmiMetarFiles { get; set; }

    public DbSet<KnmiTafFile> KnmiTafFiles { get; set; }

    public DutchMetarContext()
    {
    }

    public DutchMetarContext(DbContextOptions options) : base(options)
    {
    }
    
    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<KnmiMetarFile>()
            .HasIndex(u => u.FileName)
            .IsUnique();
        
        builder.Entity<KnmiMetarFile>()
            .Property(d => d.FileContent)
            .HasColumnType("nvarchar(max)");

        builder.Entity<KnmiTafFile>()
            .HasIndex(file => file.FileName)
            .IsUnique();

        builder.Entity<KnmiTafFile>()
            .Property(file => file.FileContent)
            .HasColumnType("nvarchar(max)");

        builder.Entity<Taf>()
            .HasMany(taf => taf.Forecasts)
            .WithOne(forecast => forecast.Taf)
            .HasForeignKey(forecast => forecast.TafId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<TafForecast>()
            .HasMany(forecast => forecast.CloudLayers)
            .WithOne(layer => layer.TafForecast)
            .HasForeignKey(layer => layer.TafForecastId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Taf>()
            .HasIndex(taf => new { taf.AirportId, taf.IssuedAt });

        builder.Entity<TafForecast>()
            .HasIndex(forecast => new { forecast.TafId, forecast.Sequence });
        
        // When deleting a Metar entity, it is safe to auto-delete related MetarCeiling entities
        builder.Entity<Metar>()
            .HasMany(m => m.Ceilings)
            .WithOne(c => c.Metar)
            .HasForeignKey(c => c.MetarId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    public override int SaveChanges()
    {
        SetOrUpdateTrackedEntityProperties();
        return base.SaveChanges();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        SetOrUpdateTrackedEntityProperties();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = new())
    {
        SetOrUpdateTrackedEntityProperties();
        return await base.SaveChangesAsync(cancellationToken);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = new())
    {
        SetOrUpdateTrackedEntityProperties();
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
    
    private void SetOrUpdateTrackedEntityProperties()
    {
        foreach (var changedEntity in ChangeTracker.Entries())
        {
            if (changedEntity.Entity is Entity entity)
            {
                switch (changedEntity.State)
                {
                    case EntityState.Added:
                        entity.CreatedAt = DateTimeOffset.UtcNow;
                        entity.LastUpdatedAt = DateTimeOffset.UtcNow;
                        break;

                    case EntityState.Modified:
                        Entry(entity).Property(x => x.CreatedAt).IsModified = false;
                        entity.LastUpdatedAt = DateTimeOffset.UtcNow;
                        break;
                }
            }
        }
    }
}