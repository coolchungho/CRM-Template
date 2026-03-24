using Crm.Infrastructure;
using Crm.Infrastructure.Data;
using Crm.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Crm.Web.Controllers.Api;

[ApiController]
[Route("api/cases/{caseId:int}/[controller]")]
[Authorize(Policy = "Clinical")]
public class VisitsController : ControllerBase
{
    private readonly CrmDbContext _db;

    public VisitsController(CrmDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<VisitDto>>> List(int caseId, CancellationToken ct)
    {
        if (!await _db.Cases.AnyAsync(c => c.Id == caseId, ct)) return NotFound();
        var list = await _db.VisitRecords.AsNoTracking()
            .Where(v => v.CrmCaseId == caseId)
            .OrderByDescending(v => v.VisitDate)
            .Select(v => new VisitDto(
                v.Id, v.VisitDate, v.VisitMode, v.Phase, v.ScheduleNextFollowUp, v.NextFollowUpAt,
                v.IntervieweesJson, v.PrimaryCaregiver, v.AssessmentPayloadJson, v.CreatedAt))
            .ToListAsync(ct);
        return Ok(list);
    }

    [HttpPost]
    [Authorize(Policy = "CaseStaff")]
    public async Task<ActionResult<VisitDto>> Create(int caseId, [FromBody] CreateVisitBody body, CancellationToken ct)
    {
        if (!await _db.Cases.AnyAsync(c => c.Id == caseId, ct)) return NotFound();
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var v = new VisitRecord
        {
            CrmCaseId = caseId,
            VisitDate = body.VisitDate,
            VisitMode = body.VisitMode,
            Phase = body.Phase,
            ScheduleNextFollowUp = body.ScheduleNextFollowUp,
            NextFollowUpAt = body.NextFollowUpAt,
            IntervieweesJson = body.IntervieweesJson,
            PrimaryCaregiver = body.PrimaryCaregiver,
            AssessmentPayloadJson = body.AssessmentPayloadJson,
            CreatedById = userId,
            CreatedAt = DateTime.UtcNow
        };
        _db.VisitRecords.Add(v);
        await _db.SaveChangesAsync(ct);
        return Ok(new VisitDto(v.Id, v.VisitDate, v.VisitMode, v.Phase, v.ScheduleNextFollowUp, v.NextFollowUpAt,
            v.IntervieweesJson, v.PrimaryCaregiver, v.AssessmentPayloadJson, v.CreatedAt));
    }

    [HttpGet("{visitId:int}")]
    public async Task<ActionResult<VisitDto>> Get(int caseId, int visitId, CancellationToken ct)
    {
        var v = await _db.VisitRecords.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == visitId && x.CrmCaseId == caseId, ct);
        if (v == null) return NotFound();
        return Ok(new VisitDto(v.Id, v.VisitDate, v.VisitMode, v.Phase, v.ScheduleNextFollowUp, v.NextFollowUpAt,
            v.IntervieweesJson, v.PrimaryCaregiver, v.AssessmentPayloadJson, v.CreatedAt));
    }

    [HttpPatch("{visitId:int}")]
    [Authorize(Policy = "CaseStaff")]
    public async Task<IActionResult> Patch(int caseId, int visitId, [FromBody] CreateVisitBody body, CancellationToken ct)
    {
        var v = await _db.VisitRecords.FirstOrDefaultAsync(x => x.Id == visitId && x.CrmCaseId == caseId, ct);
        if (v == null) return NotFound();
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        v.VisitDate = body.VisitDate;
        v.VisitMode = body.VisitMode;
        v.Phase = body.Phase;
        v.ScheduleNextFollowUp = body.ScheduleNextFollowUp;
        v.NextFollowUpAt = body.NextFollowUpAt;
        v.IntervieweesJson = body.IntervieweesJson;
        v.PrimaryCaregiver = body.PrimaryCaregiver;
        v.AssessmentPayloadJson = body.AssessmentPayloadJson;
        v.ModifiedById = userId;
        v.ModifiedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    public record VisitDto(
        int Id,
        DateTime VisitDate,
        VisitMode VisitMode,
        VisitPhase Phase,
        bool ScheduleNextFollowUp,
        DateTime? NextFollowUpAt,
        string? IntervieweesJson,
        string? PrimaryCaregiver,
        string? AssessmentPayloadJson,
        DateTime CreatedAt);

    public class CreateVisitBody
    {
        public DateTime VisitDate { get; set; }
        public VisitMode VisitMode { get; set; }
        public VisitPhase Phase { get; set; }
        public bool ScheduleNextFollowUp { get; set; }
        public DateTime? NextFollowUpAt { get; set; }
        public string? IntervieweesJson { get; set; }
        public string? PrimaryCaregiver { get; set; }
        public string? AssessmentPayloadJson { get; set; }
    }
}
