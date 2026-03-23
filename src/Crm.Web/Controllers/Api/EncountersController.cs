using Crm.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Crm.Web.Controllers.Api;

[ApiController]
[Route("api/cases/{caseId:int}/[controller]")]
[Authorize(Policy = "Clinical")]
public class EncountersController : ControllerBase
{
    private readonly CrmDbContext _db;

    public EncountersController(CrmDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EncounterDto>>> List(int caseId, CancellationToken ct)
    {
        if (!await _db.Cases.AnyAsync(c => c.Id == caseId, ct)) return NotFound();
        var list = await _db.EncounterReferences.AsNoTracking()
            .Where(e => e.CrmCaseId == caseId)
            .OrderByDescending(e => e.VisitedAt)
            .Select(e => new EncounterDto(e.Id, e.Source, e.VisitedAt, e.Department, e.DischargeAt, e.PhysicianName, e.DiagnosisText, e.IcdCode))
            .ToListAsync(ct);
        return Ok(list);
    }

    public record EncounterDto(
        int Id,
        string Source,
        DateTime VisitedAt,
        string? Department,
        DateTime? DischargeAt,
        string? PhysicianName,
        string? DiagnosisText,
        string? IcdCode);
}
