using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Travel.Infrastructure.Identity;
using Travel.Domain.Entities;
namespace Travel.Infrastructure.Persistence;

public class TravelDbContext(DbContextOptions<TravelDbContext> options) : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<ItineraryDay> Days => Set<ItineraryDay>();
    public DbSet<BoardSettings> Boards => Set<BoardSettings>();
    public DbSet<Place> Places => Set<Place>();
    public DbSet<PlaceImage> PlaceImages => Set<PlaceImage>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<McpRequest> McpRequests => Set<McpRequest>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.ApplyConfigurationsFromAssembly(typeof(TravelDbContext).Assembly);
    }
}
