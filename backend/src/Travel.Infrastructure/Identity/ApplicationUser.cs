using Microsoft.AspNetCore.Identity;
namespace Travel.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; } = true;
    [System.ComponentModel.DataAnnotations.MaxLength(24)]
    public string? DisplayName { get; set; }
    public string? AvatarKey { get; set; }
    public bool IsAdmin { get; set; }
}
