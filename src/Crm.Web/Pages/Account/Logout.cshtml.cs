using Crm.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Crm.Web.Pages.Account;

public class LogoutModel : PageModel
{
    private readonly SignInManager<CrmUser> _signInManager;

    public LogoutModel(SignInManager<CrmUser> signInManager) => _signInManager = signInManager;

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        await _signInManager.SignOutAsync();
        return RedirectToPage("/Account/Login");
    }
}
