using Microsoft.EntityFrameworkCore;
using Template.Data;

namespace Template.Services.Accounts;

internal static class AccountLocks
{
    // Stable advisory lock shared by all account administration transactions in this database.
    private const long AdministrationLock = 734918206;
    public static Task AcquireAsync(ApplicationDbContext context) =>
        context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({AdministrationLock})");
}
