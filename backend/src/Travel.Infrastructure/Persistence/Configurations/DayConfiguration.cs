using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Travel.Domain.Entities;
namespace Travel.Infrastructure.Persistence.Configurations;

public class DayConfiguration : IEntityTypeConfiguration<ItineraryDay>, IEntityTypeConfiguration<ItineraryItem>
{
    public void Configure(EntityTypeBuilder<ItineraryDay> b)
    {
        b.HasOne(d => d.Hotel).WithMany().HasForeignKey(d => d.HotelId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(d => d.LocalDate).IsUnique(); b.Property(d => d.RowVersion).IsRowVersion();
        b.HasMany(d => d.Items).WithOne().HasForeignKey(i => i.DayId);
    }
    public void Configure(EntityTypeBuilder<ItineraryItem> b)
    {
        b.Property(i => i.Id).ValueGeneratedNever();
        b.Property(i => i.Revision).IsConcurrencyToken();
        b.HasMany(x => x.Options).WithOne().HasForeignKey(x => x.SlotId);
        b.HasMany(x => x.Members).WithOne().HasForeignKey(x => x.SlotId);
        b.ToTable("ItineraryItems"); b.HasOne(i => i.Place).WithMany().HasForeignKey(i => i.PlaceId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PlanningConfiguration : IEntityTypeConfiguration<SlotOption>, IEntityTypeConfiguration<SlotMember>
{
    public void Configure(EntityTypeBuilder<SlotOption> b)
    {
        b.ToTable("SlotOptions");
        b.HasKey(o => new { o.SlotId, o.Id });
        b.HasIndex(o => new { o.SlotId, o.PlaceId }).IsUnique();
        b.HasOne(o => o.Place).WithMany().HasForeignKey(o => o.PlaceId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<SlotMember> b)
    {
        b.ToTable("SlotMembers");
        b.HasKey(m => new { m.SlotId, m.Actor });
        b.HasOne<SlotOption>().WithMany().HasForeignKey(m => new { m.SlotId, m.Choice }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SlotOption>().WithMany().HasForeignKey(m => new { m.SlotId, m.Vote }).OnDelete(DeleteBehavior.Restrict);
    }
}
