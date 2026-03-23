using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Crm.Web.Pages.Cases;

[Authorize(Policy = "Clinical")]
public class IndexModel : PageModel
{
    public void OnGet() { }
}
