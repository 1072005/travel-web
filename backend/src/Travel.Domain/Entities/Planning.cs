namespace Travel.Domain.Entities;

public class SlotOption
{
    public Guid SlotId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlaceId { get; set; }
    public Place Place { get; set; } = null!;
    public List<Guid> Contributors { get; set; } = [];
    public Guid? Author { get; set; }
    public string Note { get; set; } = "";
    public DateTimeOffset Created { get; set; } = DateTimeOffset.UtcNow;
    public Guid Version { get; set; } = Guid.NewGuid();
}

public class SlotMember
{
    public Guid SlotId { get; set; }
    public Guid Actor { get; set; }
    public Guid? PendingVote { get; set; }
    public Guid? Vote { get; set; }
    public Guid? Choice { get; set; }
    public bool Skip { get; set; }
    public bool Proposed { get; set; }
    public Guid VoteVersion { get; set; }
    public Guid ChoiceVersion { get; set; }
}
