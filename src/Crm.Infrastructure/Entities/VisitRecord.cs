using Crm.Infrastructure;

namespace Crm.Infrastructure.Entities;

public class VisitRecord
{
    public int Id { get; set; }
    public int CrmCaseId { get; set; }
    public CrmCase CrmCase { get; set; } = null!;

    public DateTime VisitDate { get; set; }
    public VisitMode VisitMode { get; set; }
    public VisitPhase Phase { get; set; }
    public bool ScheduleNextFollowUp { get; set; }
    public DateTime? NextFollowUpAt { get; set; }
    public string? IntervieweesJson { get; set; }
    public string? PrimaryCaregiver { get; set; }
    public string? AssessmentPayloadJson { get; set; }

    public string? CreatedById { get; set; }
    public string? ModifiedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}
