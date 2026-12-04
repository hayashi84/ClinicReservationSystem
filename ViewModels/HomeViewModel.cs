using ClinicReservationSystem.Models;

namespace ClinicReservationSystem.ViewModels;

public class HomeViewModel
{
    public List<WaitTime> WaitTimes { get; set; } = new();
}
