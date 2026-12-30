using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Template.Model.Accounts;
using Template.Model.Entities;
using Template.Services.Interfaces;
using Xunit;

namespace Template.Api.Tests;

[Trait("Category", "Integration")]
public class AccountManagementTests
{
    [Fact]
    public async Task Administration_ValidRequests_ManagesAccountsAndRevokesSessions()
    {
        await using var app = await TestApplication.StartAsync();
        var admin = await app.LoginAsync();
        var user = await app.CreateUserAsync();
        var second = await app.CreateUserAsync("second@example.test");
        var roles = await app.Client.GetFromJsonAsync<List<RoleViewModel>>("/api/roles");
        Assert.Equal(new[] { "Admin", "SysAdmin", "User" }, roles!.Select(role => role.Name));
        var options = (await app.Client.GetFromJsonAsync<List<UserSelectViewModel>>("/api/users/select"))!;
        Assert.Contains(options, option => option.Id == user.Id);
        var withRole = await app.Client.PostAsJsonAsync("/api/users", new
        {
            email = "admin-role@example.test",
            password = TestApplication.UserPassword,
            name = "Rol",
            lastName = "Asignado",
            roles = new[] { "Admin" }
        });
        Assert.Equal(HttpStatusCode.Created, withRole.StatusCode);
        Assert.Contains("Admin", (await withRole.Content.ReadFromJsonAsync<UserViewModel>())!.Roles);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.PostAsJsonAsync("/api/users", new
        {
            email = "bad-role@example.test",
            password = TestApplication.UserPassword,
            name = "Rol",
            lastName = "Invalido",
            roles = new[] { "Missing" }
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.GetAsync("/api/users?pageSize=1000")).StatusCode);
        var page = (await app.Client.GetFromJsonAsync<PagedResult<UserViewModel>>("/api/users?page=1&pageSize=1&search=user@"))!;
        Assert.Equal(1, page.Total);
        Assert.Single(page.Items);
        Assert.DoesNotContain("passwordHash", await app.Client.GetStringAsync("/api/users"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.NotFound, (await app.Client.GetAsync("/api/users/missing")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.PutAsJsonAsync($"/api/users/{user.Id}/roles", new { roles = new[] { "Missing" } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.PutAsJsonAsync($"/api/users/{user.Id}/status", new { })).StatusCode);
        var session = await app.LoginAsync(user.Email, TestApplication.UserPassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Client.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Client.GetAsync("/api/users/select")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Client.GetAsync("/api/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Client.DeleteAsync($"/api/users/{second.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Client.PutAsJsonAsync($"/api/users/{user.Id}/roles", new { roles = new[] { "SysAdmin" } })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await app.Client.PutAsJsonAsync("/api/users/me", new { name = "Nuevo", lastName = "Nombre" })).StatusCode);
        app.UseToken(admin.Token);
        Assert.Equal(HttpStatusCode.NoContent, (await app.Client.PutAsJsonAsync($"/api/users/{user.Id}/roles", new { roles = new[] { "Admin" } })).StatusCode);
        app.UseToken(session.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client.GetAsync("/api/users/me")).StatusCode);
        session = await app.LoginAsync(user.Email, TestApplication.UserPassword);
        Assert.Contains("Admin", session.User.Roles);
        app.UseToken(admin.Token);
        Assert.Equal(HttpStatusCode.NoContent, (await app.Client.PutAsJsonAsync($"/api/users/{user.Id}/status", new { isActive = false })).StatusCode);
        app.UseToken(session.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client.GetAsync("/api/users/me")).StatusCode);
        app.UseToken(admin.Token);
        Assert.Equal(HttpStatusCode.NoContent, (await app.Client.PostAsync($"/api/users/{user.Id}/unlock", null)).StatusCode);
        Assert.False((await app.Client.GetFromJsonAsync<UserViewModel>($"/api/users/{user.Id}"))!.IsActive);
        Assert.Equal(HttpStatusCode.NoContent, (await app.Client.PutAsJsonAsync($"/api/users/{user.Id}/status", new { isActive = true })).StatusCode);
        session = await app.LoginAsync(user.Email, TestApplication.UserPassword);
        app.UseToken(admin.Token);
        Assert.Equal(HttpStatusCode.NoContent, (await app.Client.DeleteAsync($"/api/users/{user.Id}")).StatusCode);
        app.UseToken(session.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client.GetAsync("/api/users/me")).StatusCode);
    }

    [Fact]
    public async Task Administration_LastActiveAdministrator_CannotRemoveAccess()
    {
        await using var app = await TestApplication.StartAsync();
        var admin = await app.LoginAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await app.Client.DeleteAsync($"/api/users/{admin.User.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await app.Client.PutAsJsonAsync($"/api/users/{admin.User.Id}/status", new { isActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await app.Client.PutAsJsonAsync($"/api/users/{admin.User.Id}/roles", new { roles = new[] { "User" } })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await app.Client.GetAsync("/api/users/me")).StatusCode);
    }

    [Fact]
    public async Task Seed_ExistingAccount_DoesNotResetPasswordReactivateOrPromote()
    {
        await using var app = await TestApplication.StartAsync();
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = (await users.FindByEmailAsync(TestApplication.AdminEmail))!;
        Assert.True((await users.ChangePasswordAsync(user, TestApplication.AdminPassword, "Changed-Password123!")).Succeeded);
        Assert.True((await users.RemoveFromRoleAsync(user, "SysAdmin")).Succeeded);
        user.IsActive = false;
        Assert.True((await users.UpdateAsync(user)).Succeeded);
        await scope.ServiceProvider.GetRequiredService<IIdentitySeeder>().SeedAsync();
        Assert.True(await users.CheckPasswordAsync(user, "Changed-Password123!"));
        Assert.False(await users.IsInRoleAsync(user, "SysAdmin"));
        Assert.False(user.IsActive);
    }
}
