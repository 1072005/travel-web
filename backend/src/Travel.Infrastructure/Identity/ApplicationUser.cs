using Microsoft.AspNetCore.Identity;
namespace Travel.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; } = true;
    public bool IsAdmin { get; set; }
}
