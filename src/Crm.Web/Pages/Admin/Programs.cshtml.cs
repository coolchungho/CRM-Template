using Crm.Infrastructure.Data;
using Crm.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Crm.Web.Pages.Admin;

[Authorize(Roles = "Admin")]
public class ProgramsModel : PageModel
{
    private readonly CrmDbContext _db;

    public ProgramsModel(CrmDbContext db) => _db = db;

    public IList<DiseaseProgram> Programs { get; set; } = new List<DiseaseProgram>();

    [BindProperty(SupportsGet = true)]
    public int? EditId { get; set; }

    [BindProperty]
    public string? CloseReasonOptionsJson { get; set; }

    [BindProperty]
    public string? RejectReasonOptionsJson { get; set; }

    [BindProperty]
    public string? FollowUpMilestonesJson { get; set; }

    public async Task OnGetAsync()
    {
        Programs = await _db.DiseasePrograms.OrderBy(x => x.Name).ToListAsync();
        if (EditId.HasValue)
        {
            var p = Programs.FirstOrDefault(x => x.Id == EditId);
            if (p != null)
            {
                CloseReasonOptionsJson = p.CloseReasonOptionsJson;
                RejectReasonOptionsJson = p.RejectReasonOptionsJson;
                FollowUpMilestonesJson = p.FollowUpMilestonesJson;
            }
        }
    }

    public async Task<IActionResult> OnPostSaveAsync()
    {
        if (!EditId.HasValue) return Page();
        var p = await _db.DiseasePrograms.FirstOrDefaultAsync(x => x.Id == EditId);
        if (p == null) return NotFound();
        if (CloseReasonOptionsJson != null) p.CloseReasonOptionsJson = CloseReasonOptionsJson;
        if (RejectReasonOptionsJson != null) p.RejectReasonOptionsJson = RejectReasonOptionsJson;
        if (FollowUpMilestonesJson != null) p.FollowUpMilestonesJson = FollowUpMilestonesJson;
        await _db.SaveChangesAsync();
        return RedirectToPage(new { editId = (int?)null });
    }
}
