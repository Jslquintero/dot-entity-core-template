using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Template.Model.Entities;

namespace Template.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<User, Role, string>(options)
{
    public DbSet<PasswordResetDelivery> PasswordResetDeliveries => Set<PasswordResetDelivery>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<PasswordResetDelivery>().HasIndex(delivery => delivery.NextAttemptAt);
    }
}
