using Crm.Infrastructure;
using Crm.Infrastructure.Data;
using Crm.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Crm.Web.Controllers.Api;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Clinical")]
public class CasesController : ControllerBase
{
    private readonly CrmDbContext _db;

    public CasesController(CrmDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<PagedResult<CaseListItemDto>>> List(
        [FromQuery] int? diseaseProgramId,
        [FromQuery] CaseStatus? status,
        [FromQuery] IntakeReplyStatus? intakeReplyStatus,
        [FromQuery] string? chartNumber,
        [FromQuery] string? patientName,
        [FromQuery] DateTime? admissionDateFrom,
        [FromQuery] DateTime? admissionDateTo,
        [FromQuery] DateTime? outpatientDateFrom,
        [FromQuery] DateTime? outpatientDateTo,
        [FromQuery] bool enrolledOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var q = _db.Cases.AsNoTracking().Include(c => c.DiseaseProgram).AsQueryable();
        if (diseaseProgramId.HasValue) q = q.Where(c => c.DiseaseProgramId == diseaseProgramId);
        if (enrolledOnly)
        {
            // 個案管理：預設僅「收案」；若帶入 status 則依個案狀態篩選（不使用 intakeReplyStatus）
            if (status.HasValue)
                q = q.Where(c => c.Status == status.Value);
            else
                q = q.Where(c => c.Status == CaseStatus.Enrolled);
        }
        else if (intakeReplyStatus.HasValue) q = q.Where(c => c.IntakeReplyStatus == intakeReplyStatus);
        else if (status.HasValue) q = q.Where(c => c.Status == status);
        if (!string.IsNullOrWhiteSpace(chartNumber)) q = q.Where(c => c.ChartNumber != null && c.ChartNumber.Contains(chartNumber));
        if (!string.IsNullOrWhiteSpace(patientName))
        {
            var pn = patientName.Trim();
            q = q.Where(c => c.PatientName != null && c.PatientName.Contains(pn));
        }

        if (admissionDateFrom.HasValue || admissionDateTo.HasValue)
        {
            q = q.Where(c => c.Encounters.Any(e =>
                e.Source == "住院" &&
                (!admissionDateFrom.HasValue || e.VisitedAt >= admissionDateFrom.Value.Date) &&
                (!admissionDateTo.HasValue || e.VisitedAt < admissionDateTo.Value.Date.AddDays(1))));
        }

        if (outpatientDateFrom.HasValue || outpatientDateTo.HasValue)
        {
            q = q.Where(c => c.Encounters.Any(e =>
                e.Source == "門診" &&
                (!outpatientDateFrom.HasValue || e.VisitedAt >= outpatientDateFrom.Value.Date) &&
                (!outpatientDateTo.HasValue || e.VisitedAt < outpatientDateTo.Value.Date.AddDays(1))));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(c => c.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new CaseListItemDto(
                c.Id, c.EnrollmentNumber, c.Status, c.IntakeReplyStatus, c.IntakeReplyNote, c.PatientName, c.ChartNumber,
                c.DiseaseProgram.Name, c.DiseaseProgram.Code, c.FollowUpFlag, c.FollowUpDate,
                c.PatientSnapshotJson, c.CreatedAt, c.CaseManagerName, c.FollowUpNote,
                c.DefaultReportingPhysicianName, c.EnrollingPhysicianName,
                c.EnrolledAt, c.ClosedAt, c.ClosedReasonCode,
                c.Encounters.OrderByDescending(e => e.VisitedAt).Select(e => e.Source).FirstOrDefault(),
                c.Encounters.OrderByDescending(e => e.VisitedAt).Select(e => (DateTime?)e.VisitedAt).FirstOrDefault(),
                c.Encounters.OrderByDescending(e => e.VisitedAt).Select(e => e.DischargeAt).FirstOrDefault(),
                c.Encounters.OrderByDescending(e => e.VisitedAt).Select(e => e.PhysicianName).FirstOrDefault(),
                c.Encounters.OrderByDescending(e => e.VisitedAt).Select(e => e.DiagnosisText).FirstOrDefault(),
                c.Encounters.OrderByDescending(e => e.VisitedAt).Select(e => e.IcdCode).FirstOrDefault()))
            .ToListAsync(ct);

        return Ok(new PagedResult<CaseListItemDto>(items, total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CaseDetailDto>> Get(int id, CancellationToken ct)
    {
        var dto = await MapCaseDetailAsync(id, ct);
        if (dto == null) return NotFound();
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Policy = "CaseStaff")]
    public async Task<ActionResult<CaseDetailDto>> Create([FromBody] CreateCaseBody body, CancellationToken ct)
    {
        if (body.DiseaseProgramId <= 0) return BadRequest("請選擇疾病計畫（DiseaseProgramId）");
        var program = await _db.DiseasePrograms.FirstOrDefaultAsync(x => x.Id == body.DiseaseProgramId, ct);
        if (program == null) return BadRequest("Invalid DiseaseProgramId");

        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var num = $"{DateTime.UtcNow:yyyyMMdd}{await _db.Cases.CountAsync(ct) + 1:D3}";
        var entity = new CrmCase
        {
            DiseaseProgramId = body.DiseaseProgramId,
            EnrollmentNumber = num,
            Status = CaseStatus.PendingIntake,
            IntakeReplyStatus = IntakeReplyStatus.PendingIntake,
            IntakeReplyNote = null,
            PatientName = body.PatientName,
            ChartNumber = body.ChartNumber,
            Phone1 = body.Phone1,
            CreatedById = userId,
            CreatedAt = DateTime.UtcNow
        };
        _db.Cases.Add(entity);
        await _db.SaveChangesAsync(ct);
        var dto = await MapCaseDetailAsync(entity.Id, ct);
        return CreatedAtAction(nameof(Get), new { id = entity.Id }, dto);
    }

    private async Task<CaseDetailDto?> MapCaseDetailAsync(int id, CancellationToken ct)
    {
        var c = await _db.Cases.AsNoTracking()
            .Include(x => x.DiseaseProgram)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c == null) return null;
        return new CaseDetailDto(
            c.Id, c.DiseaseProgramId, c.DiseaseProgram.Name, c.DiseaseProgram.Code,
            c.EnrollmentNumber, c.Status, c.IntakeReplyStatus, c.IntakeReplyNote, c.EnrolledAt, c.ClosedAt, c.ClosedReasonCode, c.RejectReasonsJson,
            c.PatientName, c.ChartNumber, c.IdNumber, c.Phone1, c.Phone2, c.Address,
            c.AssigneeId, c.CaseManagerName, c.EnrollingPhysicianName, c.DefaultReportingPhysicianName,
            c.IndicatorStatistics, c.FollowUpFlag, c.FollowUpDate, c.FollowUpNote, c.OtherNote,
            c.PatientSnapshotJson, c.CreatedAt, c.ModifiedAt);
    }

    [HttpPatch("{id:int}")]
    [Authorize(Policy = "CaseStaff")]
    public async Task<IActionResult> Patch(int id, [FromBody] PatchCaseBody body, CancellationToken ct)
    {
        var c = await _db.Cases.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c == null) return NotFound();
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        if (body.IntakeReplyStatus.HasValue)
        {
            c.IntakeReplyStatus = body.IntakeReplyStatus.Value;
            SyncCaseStatusFromIntakeReply(c);
        }
        else if (body.Status.HasValue)
        {
            c.Status = body.Status.Value;
            SyncIntakeReplyFromCaseStatus(c);
        }

        if (body.IntakeReplyNote != null) c.IntakeReplyNote = body.IntakeReplyNote;

        if (body.EnrolledAt.HasValue) c.EnrolledAt = body.EnrolledAt;
        if (body.ClosedAt.HasValue) c.ClosedAt = body.ClosedAt;
        if (body.ClosedReasonCode != null) c.ClosedReasonCode = body.ClosedReasonCode;
        if (body.RejectReasonsJson != null) c.RejectReasonsJson = body.RejectReasonsJson;
        if (body.PatientName != null) c.PatientName = body.PatientName;
        if (body.ChartNumber != null) c.ChartNumber = body.ChartNumber;
        if (body.IdNumber != null) c.IdNumber = body.IdNumber;
        if (body.Phone1 != null) c.Phone1 = body.Phone1;
        if (body.Phone2 != null) c.Phone2 = body.Phone2;
        if (body.Address != null) c.Address = body.Address;
        if (body.CaseManagerName != null) c.CaseManagerName = body.CaseManagerName;
        if (body.EnrollingPhysicianName != null) c.EnrollingPhysicianName = body.EnrollingPhysicianName;
        if (body.DefaultReportingPhysicianName != null) c.DefaultReportingPhysicianName = body.DefaultReportingPhysicianName;
        if (body.IndicatorStatistics.HasValue) c.IndicatorStatistics = body.IndicatorStatistics.Value;
        if (body.FollowUpFlag.HasValue) c.FollowUpFlag = body.FollowUpFlag.Value;
        if (body.FollowUpDate.HasValue) c.FollowUpDate = body.FollowUpDate;
        if (body.FollowUpNote != null) c.FollowUpNote = body.FollowUpNote;
        if (body.OtherNote != null) c.OtherNote = body.OtherNote;
        if (body.PatientSnapshotJson != null) c.PatientSnapshotJson = body.PatientSnapshotJson;

        c.ModifiedById = userId;
        c.ModifiedAt = DateTime.UtcNow;

        _db.AuditLogs.Add(new AuditLogEntry
        {
            EntityType = nameof(CrmCase),
            EntityId = id.ToString(),
            Action = "Patch",
            Summary = $"Status={c.Status}",
            UserId = userId,
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static void SyncCaseStatusFromIntakeReply(CrmCase c)
    {
        switch (c.IntakeReplyStatus)
        {
            case IntakeReplyStatus.Enrolled:
                c.Status = CaseStatus.Enrolled;
                if (!c.EnrolledAt.HasValue) c.EnrolledAt = DateTime.UtcNow;
                break;
            case IntakeReplyStatus.PendingIntake:
                c.Status = CaseStatus.PendingIntake;
                break;
            case IntakeReplyStatus.NotEligible:
                c.Status = CaseStatus.Rejected;
                break;
            case IntakeReplyStatus.Other:
                c.Status = CaseStatus.PendingIntake;
                break;
        }
    }

    private static void SyncIntakeReplyFromCaseStatus(CrmCase c)
    {
        switch (c.Status)
        {
            case CaseStatus.Enrolled:
                c.IntakeReplyStatus = IntakeReplyStatus.Enrolled;
                break;
            case CaseStatus.PendingIntake:
                c.IntakeReplyStatus = IntakeReplyStatus.PendingIntake;
                break;
            case CaseStatus.Rejected:
                c.IntakeReplyStatus = IntakeReplyStatus.NotEligible;
                break;
            case CaseStatus.Closed:
                c.IntakeReplyStatus = IntakeReplyStatus.Other;
                break;
        }
    }

    public record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);

    public record CaseListItemDto(
        int Id,
        string EnrollmentNumber,
        CaseStatus Status,
        IntakeReplyStatus IntakeReplyStatus,
        string? IntakeReplyNote,
        string? PatientName,
        string? ChartNumber,
        string ProgramName,
        string ProgramCode,
        bool FollowUpFlag,
        DateTime? FollowUpDate,
        string? PatientSnapshotJson,
        DateTime CreatedAt,
        string? CaseManagerName,
        string? FollowUpNote,
        string? DefaultReportingPhysicianName,
        string? EnrollingPhysicianName,
        DateTime? EnrolledAt,
        DateTime? ClosedAt,
        string? ClosedReasonCode,
        string? LatestEncounterSource,
        DateTime? LatestEncounterVisitedAt,
        DateTime? LatestEncounterDischargeAt,
        string? LatestEncounterPhysicianName,
        string? LatestEncounterDiagnosisText,
        string? LatestEncounterIcdCode);

    public record CaseDetailDto(
        int Id,
        int DiseaseProgramId,
        string ProgramName,
        string ProgramCode,
        string EnrollmentNumber,
        CaseStatus Status,
        IntakeReplyStatus IntakeReplyStatus,
        string? IntakeReplyNote,
        DateTime? EnrolledAt,
        DateTime? ClosedAt,
        string? ClosedReasonCode,
        string? RejectReasonsJson,
        string? PatientName,
        string? ChartNumber,
        string? IdNumber,
        string? Phone1,
        string? Phone2,
        string? Address,
        string? AssigneeId,
        string? CaseManagerName,
        string? EnrollingPhysicianName,
        string? DefaultReportingPhysicianName,
        bool IndicatorStatistics,
        bool FollowUpFlag,
        DateTime? FollowUpDate,
        string? FollowUpNote,
        string? OtherNote,
        string? PatientSnapshotJson,
        DateTime CreatedAt,
        DateTime? ModifiedAt);

    public class CreateCaseBody
    {
        public int DiseaseProgramId { get; set; }
        public string? PatientName { get; set; }
        public string? ChartNumber { get; set; }
        public string? Phone1 { get; set; }
    }

    public class PatchCaseBody
    {
        public IntakeReplyStatus? IntakeReplyStatus { get; set; }
        public string? IntakeReplyNote { get; set; }
        public CaseStatus? Status { get; set; }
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
        public string? CaseManagerName { get; set; }
        public string? EnrollingPhysicianName { get; set; }
        public string? DefaultReportingPhysicianName { get; set; }
        public bool? IndicatorStatistics { get; set; }
        public bool? FollowUpFlag { get; set; }
        public DateTime? FollowUpDate { get; set; }
        public string? FollowUpNote { get; set; }
        public string? OtherNote { get; set; }
        public string? PatientSnapshotJson { get; set; }
    }
}
