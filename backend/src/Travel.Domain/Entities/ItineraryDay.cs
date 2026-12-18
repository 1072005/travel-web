namespace Travel.Domain.Entities;

public class ItineraryDay
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? HotelId { get; set; }
    public Place? Hotel { get; set; }
    public DateOnly LocalDate { get; set; }
    public string Title { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<ItineraryItem> Items { get; set; } = [];
}
public class ItineraryItem
{
    public Guid Id { get; set; }
    public Guid? EditorId { get; set; }
    public DateTimeOffset? EditedAt { get; set; }
    public Guid? FinalId { get; set; }
    public Guid? Creator { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public List<SlotOption> Options { get; set; } = [];
    public List<SlotMember> Members { get; set; } = [];
    public Guid DayId { get; set; }
    public Guid PlaceId { get; set; }
    public Place Place { get; set; } = null!;
    public int SortOrder { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string Note { get; set; } = "";
}
