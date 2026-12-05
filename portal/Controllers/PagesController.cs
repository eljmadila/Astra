using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AspnetCoreMvcFull.Controllers;

[Authorize]
public class PagesController : Controller
{
    public IActionResult AccountSettings() => View();

    public IActionResult AccountSettingsNotifications() => View();

    [AllowAnonymous]
    public IActionResult MiscError() => View();

    [AllowAnonymous]
    public IActionResult MiscUnderMaintenance() => View();
}
