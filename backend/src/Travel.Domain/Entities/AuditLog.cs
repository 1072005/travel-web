namespace Travel.Domain.Entities;

public record AuditLog(Guid Id, Guid ActorId, string Source, string Action, string EntityType, Guid EntityId, string? BeforeJson, string? AfterJson, DateTimeOffset CreatedAt);
