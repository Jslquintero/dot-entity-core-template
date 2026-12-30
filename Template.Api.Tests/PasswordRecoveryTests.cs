using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Template.Data;
using Template.Model.Entities;
using Xunit;

namespace Template.Api.Tests;

[Trait("Category", "Integration")]
public class PasswordRecoveryTests
{
    [Fact]
    public async Task Reset_ValidEmailedToken_ChangesPasswordRevokesSessionsAndRejectsReuse()
    {
        await using var app = await TestApplication.StartAsync();
        await app.LoginAsync();
        var user = await app.CreateUserAsync();
        var session = await app.LoginAsync(user.Email, TestApplication.UserPassword);
        app.Client.DefaultRequestHeaders.Authorization = null;
        var known = await app.Client.PostAsJsonAsync("/api/passwords/forgot", new { email = user.Email });
        var unknown = await app.Client.PostAsJsonAsync("/api/passwords/forgot", new { email = "unknown@example.test" });
        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(known.StatusCode, unknown.StatusCode);
        Assert.Equal(await known.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
        using (var scope = app.Services.CreateScope())
        {
            var deliveries = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().PasswordResetDeliveries.ToListAsync();
            Assert.Equal(2, deliveries.Count);
            Assert.All(deliveries, delivery => Assert.DoesNotContain("@", delivery.ProtectedEmail));
        }
        await app.DispatchAsync();
        await app.DispatchAsync();
        var mail = Assert.Single(app.Email.Messages);
        Assert.Equal(user.Email, mail.Recipient);
        var link = WebUtility.HtmlDecode(Regex.Match(mail.Body, "href='([^']+)'").Groups[1].Value);
        Assert.StartsWith("https://frontend.example.test/reset-password?", link);
        var query = QueryHelpers.ParseQuery(new Uri(link).Query);
        var token = query["token"].ToString();
        var payload = new { email = user.Email, token, newPassword = "Updated-Password123!", confirmPassword = "Updated-Password123!" };
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.PostAsJsonAsync("/api/passwords/reset",
            new { email = "unknown@example.test", token, payload.newPassword, payload.confirmPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.PostAsJsonAsync("/api/passwords/reset",
            new { email = user.Email, token = "%%%", payload.newPassword, payload.confirmPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await app.Client.PostAsJsonAsync("/api/passwords/reset", payload)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.PostAsJsonAsync("/api/passwords/reset", payload)).StatusCode);
        app.UseToken(session.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client.GetAsync("/api/users/me")).StatusCode);
        app.Client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client.PostAsJsonAsync("/api/users/login", new { email = user.Email, password = TestApplication.UserPassword })).StatusCode);
        await app.LoginAsync(user.Email, payload.newPassword);
    }

    [Fact]
    public async Task ChangePassword_AuthenticatedUser_RequiresCurrentPasswordAndRevokesSession()
    {
        await using var app = await TestApplication.StartAsync();
        var payload = new { currentPassword = TestApplication.AdminPassword, newPassword = "Changed-Password123!", confirmPassword = "Changed-Password123!" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client.PostAsJsonAsync("/api/passwords/change", payload)).StatusCode);
        var admin = await app.LoginAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.PostAsJsonAsync("/api/passwords/change", new { currentPassword = "wrong", payload.newPassword, payload.confirmPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.PostAsJsonAsync("/api/passwords/change", new { payload.currentPassword, payload.newPassword, confirmPassword = "different" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await app.Client.PostAsJsonAsync("/api/passwords/change", payload)).StatusCode);
        app.UseToken(admin.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client.GetAsync("/api/users/me")).StatusCode);
        await app.LoginAsync(TestApplication.AdminEmail, payload.newPassword);
    }

    [Fact]
    public async Task Reset_ExpiredTokenOrDisabledAccount_IsRejected()
    {
        await using var app = await TestApplication.StartAsync();
        string token;
        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = (await users.FindByEmailAsync(TestApplication.AdminEmail))!;
            var options = scope.ServiceProvider.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value;
            options.TokenLifespan = TimeSpan.FromSeconds(-1);
            token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GeneratePasswordResetTokenAsync(user)));
        }
        var payload = new { email = TestApplication.AdminEmail, token, newPassword = "Updated-Password123!", confirmPassword = "Updated-Password123!" };
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.PostAsJsonAsync("/api/passwords/reset", payload)).StatusCode);
        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = (await users.FindByEmailAsync(TestApplication.AdminEmail))!;
            user.IsActive = false;
            Assert.True((await users.UpdateAsync(user)).Succeeded);
        }
        Assert.Equal(HttpStatusCode.Accepted, (await app.Client.PostAsJsonAsync("/api/passwords/forgot", new { email = TestApplication.AdminEmail })).StatusCode);
        await app.DispatchAsync();
        Assert.Empty(app.Email.Messages);
    }

    [Fact]
    public async Task Recovery_SmtpFailure_RetriesDurablyAndLimitsPublicRequests()
    {
        await using var app = await TestApplication.StartAsync();
        app.Email.FailDelivery = true;
        for (var attempt = 0; attempt < 5; attempt++)
            Assert.Equal(HttpStatusCode.Accepted, (await app.Client.PostAsJsonAsync("/api/passwords/forgot", new { email = TestApplication.AdminEmail })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await app.Client.PostAsJsonAsync("/api/passwords/forgot", new { email = TestApplication.AdminEmail })).StatusCode);
        await app.DispatchAsync();
        using (var scope = app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var failed = await context.PasswordResetDeliveries.SingleAsync(delivery => delivery.Attempts == 1);
            Assert.True(failed.NextAttemptAt > DateTime.UtcNow);
            // Keep just the failed delivery and make it eligible for retry.
            await context.PasswordResetDeliveries.Where(delivery => delivery.Id != failed.Id).ExecuteDeleteAsync();
            failed.NextAttemptAt = DateTime.UtcNow.AddSeconds(-1);
            await context.SaveChangesAsync();
        }
        app.Email.FailDelivery = false;
        await app.DispatchAsync();
        Assert.Single(app.Email.Messages);
        using var finalScope = app.Services.CreateScope();
        Assert.Empty(await finalScope.ServiceProvider.GetRequiredService<ApplicationDbContext>().PasswordResetDeliveries.ToListAsync());
    }
}
