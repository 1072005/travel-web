namespace Travel.Infrastructure.Identity;

public class BoardSettings
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Timestamp] public byte[] Version { get; set; } = [];
}
