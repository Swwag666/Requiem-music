using Microsoft.EntityFrameworkCore;
using Requiem.Models;

namespace Requiem.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Track> Tracks => Set<Track>();

    public DbSet<Playlist> Playlists => Set<Playlist>();

    public DbSet<PlaylistTrack> PlaylistTracks => Set<PlaylistTrack>();

    public DbSet<PlayEvent> PlayEvents => Set<PlayEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Track>(entity =>
        {
            entity.Property(t => t.Duration).HasConversion(
                value => value.Ticks,
                value => TimeSpan.FromTicks(value));
            entity.HasIndex(t => t.Path).IsUnique();
        });

        modelBuilder.Entity<Playlist>(entity =>
        {
            entity.HasMany(p => p.Tracks)
                .WithOne(pt => pt.Playlist)
                .HasForeignKey(pt => pt.PlaylistId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlaylistTrack>(entity =>
        {
            entity.HasOne(pt => pt.Track)
                .WithMany()
                .HasForeignKey(pt => pt.TrackId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlayEvent>(entity =>
        {
            entity.HasOne(e => e.Track)
                .WithMany()
                .HasForeignKey(e => e.TrackId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
