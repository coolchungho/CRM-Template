namespace Crm.Infrastructure.Entities;

public class AuditLogEntry
{
    public long Id { get; set; }
    public string EntityType { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string Action { get; set; } = "";
    public string? Summary { get; set; }
    public string? UserId { get; set; }
    public DateTime CreatedAt { get; set; }
}
