using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Travel.Domain.Entities;
namespace Travel.Infrastructure.Persistence.Configurations;

public class DayConfiguration : IEntityTypeConfiguration<ItineraryDay>, IEntityTypeConfiguration<ItineraryItem>
{
    public void Configure(EntityTypeBuilder<ItineraryDay> b)
    {
        b.HasIndex(d => d.LocalDate).IsUnique(); b.Property(d => d.RowVersion).IsRowVersion();
        b.HasMany(d => d.Items).WithOne().HasForeignKey(i => i.DayId);
    }
    public void Configure(EntityTypeBuilder<ItineraryItem> b)
    {
        b.ToTable("ItineraryItems"); b.HasOne(i => i.Place).WithMany().HasForeignKey(i => i.PlaceId).OnDelete(DeleteBehavior.Restrict);
    }
}
