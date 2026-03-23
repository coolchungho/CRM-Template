namespace Crm.Infrastructure.Entities;

public class EncounterReference
{
    public int Id { get; set; }
    public int CrmCaseId { get; set; }
    public CrmCase CrmCase { get; set; } = null!;

    public string Source { get; set; } = "";
    public DateTime VisitedAt { get; set; }
    public string? Department { get; set; }
    public DateTime? DischargeAt { get; set; }
    public string? PhysicianName { get; set; }
    public string? DiagnosisText { get; set; }
    public string? IcdCode { get; set; }
}
