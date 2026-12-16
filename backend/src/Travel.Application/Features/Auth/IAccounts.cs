using System.Security.Claims;
namespace Travel.Application;

public record Actor(Guid Id, string UserName, bool IsAdmin, bool IsActive, bool MustChangePassword);
public class Fault(int code, string message) : Exception(message) { public int Code => code; }
public interface IAccounts
{
    Task InitializeAsync(string password);
    Task<Actor> RequireAsync(ClaimsPrincipal principal, bool admin = false, bool changing = false);
    Task<Actor> LoginAsync(string name, string password);
    Task LogoutAsync();
    Task ChangeAsync(ClaimsPrincipal user, string oldPassword, string password);
    Task<Actor[]> ListAsync();
    Task<Actor> CreateAsync(string name, string password);
    Task UpdateAsync(Guid id, bool? active, string? password);
}
