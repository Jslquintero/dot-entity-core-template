using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Template.Data;
using Template.Model.Entities;
using Template.Services.Accounts;
using Template.Services.Configuration;
using Template.Services.Interfaces;

namespace Template.Services.Email;

public sealed class PasswordResetDispatcher(ApplicationDbContext context, UserManager<User> users,
    IDataProtectionProvider protection, IOptions<PasswordRecoveryOptions> options,
    IEmailService email, ILogger<PasswordResetDispatcher> logger)
{
    public async Task<bool> DispatchOneAsync(CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Row locking supports multiple worker instances without simultaneous delivery of the same request.
        var rows = await context.PasswordResetDeliveries.FromSqlRaw("""
            SELECT * FROM "PasswordResetDeliveries"
            WHERE "NextAttemptAt" <= now()
            ORDER BY "NextAttemptAt" LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);
        var delivery = rows.SingleOrDefault();
        if (delivery is null)
            return false;
        try
        {
            if (delivery.CreatedAt.AddHours(1) > DateTime.UtcNow)
            {
                var address = protection.CreateProtector(PasswordService.DeliveryProtectionPurpose).Unprotect(delivery.ProtectedEmail);
                var user = await users.FindByEmailAsync(address);
                if (user is { IsActive: true })
                {
                    var token = await users.GeneratePasswordResetTokenAsync(user);
                    var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
                    var link = QueryHelpers.AddQueryString(options.Value.ResetUrl,
                        new Dictionary<string, string?> { ["email"] = user.Email, ["token"] = encoded });
                    var body = $"<p>Se solicitó restablecer tu contraseña.</p><p><a href='{HtmlEncoder.Default.Encode(link)}'>Restablecer contraseña</a></p>" +
                        $"<p>El enlace vence en {options.Value.TokenLifetimeMinutes} minutos. Si no lo solicitaste, ignora este mensaje.</p>";
                    await email.SendAsync(user.Email!, "Restablecer contraseña", body, cancellationToken);
                }
            }
            context.PasswordResetDeliveries.Remove(delivery);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            delivery.Attempts++;
            // Log neither email addresses, reset tokens, message bodies nor SMTP exception messages.
            logger.LogWarning("Recovery delivery {DeliveryId} failed on attempt {Attempt}: {ErrorType}.",
                delivery.Id, delivery.Attempts, exception.GetType().Name);
            if (delivery.Attempts >= 5 || delivery.CreatedAt.AddHours(1) <= DateTime.UtcNow)
                context.PasswordResetDeliveries.Remove(delivery);
            else
                delivery.NextAttemptAt = DateTime.UtcNow.AddSeconds(30 * delivery.Attempts);
        }
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
