using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Api.Pages;

[Authorize]
public class DashboardModel : PageModel
{
    public string UserId { get; private set; } = "";
    public string Email { get; private set; } = "";

    public void OnGet()
    {
        UserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        Email = User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name ?? "";

        // load this user's data here, filtered by UserId
    }
}
