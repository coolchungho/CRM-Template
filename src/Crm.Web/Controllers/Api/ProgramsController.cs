using Crm.Infrastructure.Data;
using Crm.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Crm.Web.Controllers.Api;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Clinical")]
public class ProgramsController : ControllerBase
{
    private readonly CrmDbContext _db;

    public ProgramsController(CrmDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DiseaseProgramDto>>> GetAll(CancellationToken ct)
    {
        var list = await _db.DiseasePrograms.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new DiseaseProgramDto(
                x.Id, x.Name, x.Code, x.CloseReasonOptionsJson, x.RejectReasonOptionsJson, x.FollowUpMilestonesJson,
                x.Metadata))
            .ToListAsync(ct);
        return Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DiseaseProgramDto>> GetById(int id, CancellationToken ct)
    {
        var x = await _db.DiseasePrograms.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (x == null) return NotFound();
        return Ok(new DiseaseProgramDto(x.Id, x.Name, x.Code, x.CloseReasonOptionsJson, x.RejectReasonOptionsJson, x.FollowUpMilestonesJson, x.Metadata));
    }

    public record DiseaseProgramDto(
        int Id,
        string Name,
        string Code,
        string CloseReasonOptionsJson,
        string RejectReasonOptionsJson,
        string FollowUpMilestonesJson,
        string? Metadata);

    [HttpPut("{id:int}")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateProgramBody body, CancellationToken ct)
    {
        var p = await _db.DiseasePrograms.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p == null) return NotFound();
        if (body.CloseReasonOptionsJson != null) p.CloseReasonOptionsJson = body.CloseReasonOptionsJson;
        if (body.RejectReasonOptionsJson != null) p.RejectReasonOptionsJson = body.RejectReasonOptionsJson;
        if (body.FollowUpMilestonesJson != null) p.FollowUpMilestonesJson = body.FollowUpMilestonesJson;
        if (body.Metadata != null) p.Metadata = body.Metadata;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    public class UpdateProgramBody
    {
        public string? CloseReasonOptionsJson { get; set; }
        public string? RejectReasonOptionsJson { get; set; }
        public string? FollowUpMilestonesJson { get; set; }
        public string? Metadata { get; set; }
    }
}
