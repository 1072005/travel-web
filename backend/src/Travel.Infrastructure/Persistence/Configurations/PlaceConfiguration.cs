using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Travel.Domain.Entities;
using Travel.Infrastructure.Identity;
namespace Travel.Infrastructure.Persistence.Configurations;

public class PlaceConfiguration : IEntityTypeConfiguration<Place>, IEntityTypeConfiguration<McpRequest>, IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<Place> b)
    {
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.EstimatedCost).HasPrecision(18, 2);
        b.Property(x => x.Name).HasMaxLength(200);
        b.HasIndex(x => x.Category); b.HasIndex(x => x.Status); b.HasIndex(x => x.UpdatedAt);
        b.HasMany(x => x.Images).WithOne().HasForeignKey(x => x.PlaceId);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
    }
    public void Configure(EntityTypeBuilder<McpRequest> b) { b.Property(x => x.RequestId).HasMaxLength(100); b.HasIndex(x => new { x.ActorId, x.RequestId }).IsUnique(); }
    public void Configure(EntityTypeBuilder<AuditLog> b) => b.HasIndex(x => x.CreatedAt);
}
