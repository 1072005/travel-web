using System.Security.Claims;
namespace Travel.Application;

public record Actor(Guid Id, string UserName, bool IsAdmin, bool IsActive, bool MustChangePassword, string? DisplayName = null);
public class Fault(int code, string message) : Exception(message) { public int Code => code; }
public record Member(string Alias, bool Photo, [property: System.Text.Json.Serialization.JsonIgnore] string? Key, string? DisplayName = null);
public record Board(string? Title, string Version, Member[] People, string[] Editors, DateTimeOffset? LastEdit);
public interface IAccounts
{
    Task<Board> BoardAsync();
    Task<Actor> DisplayNameAsync(ClaimsPrincipal principal, string? name);
    Task RenameAsync(Guid actor, string title, string version);
    Task PhotoAsync(Guid id, string key);
    Task<(Guid Id, string Token)> InviteAsync(string name);
    Task JoinAsync(Guid id, string token, string password);
    Task InitializeAsync(string password);
    Task<Actor> RequireAsync(ClaimsPrincipal principal, bool admin = false, bool changing = false);
    Task<Actor> LoginAsync(string name, string password);
    Task LogoutAsync();
    Task ChangeAsync(ClaimsPrincipal user, string oldPassword, string password);
    Task<Actor[]> ListAsync();
    Task<Actor> CreateAsync(string name, string password);
    Task UpdateAsync(Guid id, bool? active, string? password);
}
