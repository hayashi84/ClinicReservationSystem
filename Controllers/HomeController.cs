using ClinicReservationSystem.Models;
using ClinicReservationSystem.Services;
using ClinicReservationSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicReservationSystem.Controllers;

[Authorize(Roles = Roles.Patient)]
public class HomeController(WaitTimeService waitTimeService) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(new HomeViewModel
    {
        WaitTimes = await waitTimeService.GetCurrentAsync(ct)
    });

    [AllowAnonymous]
    public IActionResult Error() => View();
}
