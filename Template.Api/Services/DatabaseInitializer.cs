using Microsoft.EntityFrameworkCore;
using Template.Data;
using Template.Services.Interfaces;

namespace Template.Api.Services;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (configuration.GetValue<bool>("Database:ApplyMigrations"))
            await context.Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<IIdentitySeeder>().SeedAsync();
    }
}
