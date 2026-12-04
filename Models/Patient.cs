namespace ClinicReservationSystem.Models;

public class Patient
{
    public int PatientId { get; set; }
    public string Name { get; set; } = "";
    public string Contact { get; set; } = "";
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
}
