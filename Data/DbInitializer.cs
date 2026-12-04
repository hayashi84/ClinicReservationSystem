using System.Globalization;
using ClinicReservationSystem.Infrastructure;
using ClinicReservationSystem.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClinicReservationSystem.Data;

public static class DbInitializer
{
    private static readonly string[] DepartmentNames =
        ["内科", "外科", "小児科", "皮膚科", "眼科", "耳鼻咽喉科", "整形外科"];

    public static async Task InitializeAsync(ClinicDbContext db, IConfiguration config,
        IPasswordHasher<AppUser> hasher, IHostEnvironment environment, ILogger logger)
    {
        foreach (var name in DepartmentNames)
        {
            if (!await db.Departments.AnyAsync(x => x.DepartmentName == name))
                db.Departments.Add(new Department {DepartmentName = name, AvailableTime = "13:00-18:00", IsActive = true});
        }
        await db.SaveChangesAsync();
        var departments = await db.Departments.ToListAsync();
        foreach (var d in departments)
        {
            if (!await db.WaitTimes.AnyAsync(x => x.DepartmentId == d.DepartmentId))
                db.WaitTimes.Add(new WaitTime {DepartmentId = d.DepartmentId,
                    WaitMinutes = 0, UpdatedAt = ClinicClock.Now().AddDays(-1), IsPublished = false});
        }
        var oldRequests = await db.ChangeRequests.Include(x => x.Reservation)
            .Where(x => x.RequestedReservationDateTime == null && x.ChangeContent.StartsWith("予約変更希望日時："))
            .ToListAsync();
        foreach (var req in oldRequests)
        {
            var raw = req.ChangeContent["予約変更希望日時：".Length..];
            if (DateTime.TryParseExact(raw, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var at) && req.Reservation is not null)
            {
                req.RequestedDepartmentId = req.Reservation.DepartmentId;
                req.RequestedReservationDateTime = ClinicClock.Local(at);
            }
        }

        var usersWithoutStamp = await db.Users.Where(x => x.SecurityStamp == "").ToListAsync();
        foreach (var user in usersWithoutStamp) user.SecurityStamp = Guid.NewGuid().ToString("N");

        // There are no passwords, fallback credentials or insecure resets in source control.
        // Local testing: set DemoStaff:Password in User Secrets; only creates the user once.
        if (environment.IsDevelopment())
        {
            var secret = config["DemoStaff:Password"];
            var staff = await db.Users.FirstOrDefaultAsync(x => x.Username == "staff");
            if (staff is not null && staff.Role != Roles.Staff)
                throw new InvalidOperationException("'staff' はスタッフ専用IDです。既存の患者と競合しています。");
            if (staff is null && !string.IsNullOrWhiteSpace(secret))
            {
                staff = new AppUser {Username = "staff", Role = Roles.Staff};
                staff.PasswordHash = hasher.HashPassword(staff, secret);
                db.Users.Add(staff);
            }
            else if (staff is null) logger.LogWarning("ローカルスタッフが未登録です。User Secretsに DemoStaff:Password を設定してください。");
        }
        else
        {
            // Production credentials must be strong and must never match local demo credentials.
            var name = config["BootstrapStaff:Username"]?.Trim().ToLowerInvariant();
            var password = config["BootstrapStaff:Password"];
            if (!string.IsNullOrWhiteSpace(name) && name != "staff" &&
                !string.IsNullOrWhiteSpace(password) && password.Length >= 12 &&
                !await db.Users.AnyAsync(x => x.Username == name))
            {
                var staff = new AppUser {Username = name, Role = Roles.Staff};
                staff.PasswordHash = hasher.HashPassword(staff, password);
                db.Users.Add(staff);
            }
        }
        await db.SaveChangesAsync();
    }
}
