using ClinicReservationSystem.Data;
using ClinicReservationSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace ClinicReservationSystem.Services;

public class WaitTimeService(ClinicDbContext db)
{
    public Task<List<WaitTime>> GetCurrentAsync(CancellationToken cancellationToken = default) =>
        db.WaitTimes
          .AsNoTracking()
          .Include(x => x.Department)
          .OrderBy(x => x.DepartmentId)
          .ToListAsync(cancellationToken);
}
