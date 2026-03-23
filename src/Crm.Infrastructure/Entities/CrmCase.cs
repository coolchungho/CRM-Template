using Crm.Infrastructure;

namespace Crm.Infrastructure.Entities;

public class CrmCase
{
    public int Id { get; set; }
    public int DiseaseProgramId { get; set; }
    public DiseaseProgram DiseaseProgram { get; set; } = null!;

    public string EnrollmentNumber { get; set; } = "";
    public CaseStatus Status { get; set; }

    /// <summary>回覆狀態（追蹤紀錄篩選與顯示）</summary>
    public IntakeReplyStatus IntakeReplyStatus { get; set; } = IntakeReplyStatus.PendingIntake;

    /// <summary>回覆狀態備註</summary>
    public string? IntakeReplyNote { get; set; }

    public DateTime? EnrolledAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? ClosedReasonCode { get; set; }
    public string? RejectReasonsJson { get; set; }

    public string? PatientName { get; set; }
    public string? ChartNumber { get; set; }
    public string? IdNumber { get; set; }
    public string? Phone1 { get; set; }
    public string? Phone2 { get; set; }
    public string? Address { get; set; }

    public string? AssigneeId { get; set; }
    public string? CaseManagerName { get; set; }
    public string? EnrollingPhysicianName { get; set; }
    public string? DefaultReportingPhysicianName { get; set; }

    public bool IndicatorStatistics { get; set; }
    public bool FollowUpFlag { get; set; }
    public DateTime? FollowUpDate { get; set; }
    public string? FollowUpNote { get; set; }
    public string? OtherNote { get; set; }

    /// <summary>Cached EMR snapshot JSON</summary>
    public string? PatientSnapshotJson { get; set; }

    public string? CreatedById { get; set; }
    public string? ModifiedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }

    public ICollection<VisitRecord> Visits { get; set; } = new List<VisitRecord>();
    public ICollection<EncounterReference> Encounters { get; set; } = new List<EncounterReference>();
}
