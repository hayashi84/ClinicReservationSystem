using Microsoft.EntityFrameworkCore;
using ClinicReservationSystem.Data;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;

namespace ClinicReservationSystem.Infrastructure;

// PostgreSQL transaction-scoped advisory locks. Every create/change/cancel follows
// the same lock order: patient first, target slot second, preventing race conditions.
public static class DatabaseLocks
{
    public static Task PatientAsync(ClinicDbContext db, int patientId, CancellationToken ct) =>
        LockAsync(db, -1, patientId, ct);
    // A date-wide lock serializes reservations against closures and staff timetable changes.
    public static Task DayAsync(ClinicDbContext db, DateTime day, CancellationToken ct) =>
        LockAsync(db, -2, checked((int)(day.Date - new DateTime(2020, 1, 1)).TotalDays), ct);
    public static Task SlotAsync(ClinicDbContext db, int departmentId, DateTime at, CancellationToken ct) =>
        LockAsync(db, departmentId, BookingRules.LockSlotKey(at), ct);

    private static async Task LockAsync(ClinicDbContext db, int first, int second, CancellationToken ct)
    {
        var tx = db.Database.CurrentTransaction ??
                 throw new InvalidOperationException("Transaction is required before advisory locking.");
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = tx.GetDbTransaction();
        command.CommandText = "SELECT pg_advisory_xact_lock(@first, @second)";
        command.Parameters.Add(new NpgsqlParameter("first", NpgsqlDbType.Integer) { Value = first });
        command.Parameters.Add(new NpgsqlParameter("second", NpgsqlDbType.Integer) { Value = second });
        await command.ExecuteScalarAsync(ct);
    }
}
