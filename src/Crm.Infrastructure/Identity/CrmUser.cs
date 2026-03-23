using Microsoft.AspNetCore.Identity;

namespace Crm.Infrastructure.Identity;

public class CrmUser : IdentityUser
{
    public string? DisplayName { get; set; }
}
