namespace Travel.Domain.Entities;

public record McpRequest(Guid Id, Guid ActorId, string RequestId, string ToolName, string PayloadHash, string ResultJson, DateTimeOffset CreatedAt);
