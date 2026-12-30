using System.Net;
using System.Net.Http.Json;
using Template.Model.Accounts;
using Xunit;

namespace Template.Api.Tests;

[Trait("Category", "Integration")]
public class RoleManagementTests
{
    [Fact]
    public async Task Roles_ValidCrud_ManagesCustomRolesAndRevokesMemberSessions()
    {
        await using var app = await TestApplication.StartAsync();
        var admin = await app.LoginAsync();

        var seeded = (await app.Client.GetFromJsonAsync<List<RoleViewModel>>("/api/roles"))!;
        Assert.Equal(new[] { "Admin", "SysAdmin", "User" }, seeded.Select(role => role.Name));
        var sysAdminRole = seeded.Single(role => role.Name == "SysAdmin");

        var user = await app.CreateUserAsync();
        var adminToken = admin.Token;
        var userSession = await app.LoginAsync(user.Email, TestApplication.UserPassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Client.GetAsync("/api/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await app.Client.PostAsJsonAsync("/api/roles", new { name = "Blocked" })).StatusCode);
        app.UseToken(adminToken);

        var created = await app.Client.PostAsJsonAsync("/api/roles", new { name = " Editor " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var role = (await created.Content.ReadFromJsonAsync<RoleViewModel>())!;
        Assert.Equal("Editor", role.Name);
        Assert.Equal(HttpStatusCode.OK, (await app.Client.GetAsync($"/api/roles/{role.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await app.Client.GetAsync("/api/roles/missing")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await app.Client.PostAsJsonAsync("/api/roles", new { name = "editor" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await app.Client.PostAsJsonAsync("/api/roles", new { name = "sysadmin" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await app.Client.PostAsJsonAsync("/api/roles", new { name = "x" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent,
            (await app.Client.PutAsJsonAsync($"/api/users/{user.Id}/roles", new { roles = new[] { "Editor" } })).StatusCode);
        userSession = await app.LoginAsync(user.Email, TestApplication.UserPassword);
        Assert.Contains("Editor", userSession.User.Roles);
        app.UseToken(adminToken);

        var updated = await app.Client.PutAsJsonAsync($"/api/roles/{role.Id}", new { name = "Author" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var renamed = (await updated.Content.ReadFromJsonAsync<RoleViewModel>())!;
        Assert.Equal("Author", renamed.Name);
        app.UseToken(userSession.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client.GetAsync("/api/users/me")).StatusCode);
        userSession = await app.LoginAsync(user.Email, TestApplication.UserPassword);
        Assert.Contains("Author", userSession.User.Roles);
        Assert.DoesNotContain("Editor", userSession.User.Roles);
        app.UseToken(adminToken);

        Assert.Equal(HttpStatusCode.Conflict, (await app.Client.DeleteAsync($"/api/roles/{role.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await app.Client.PutAsJsonAsync($"/api/users/{user.Id}/roles", new { roles = new[] { "User" } })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await app.Client.DeleteAsync($"/api/roles/{role.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await app.Client.GetAsync($"/api/roles/{role.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.Conflict,
            (await app.Client.PutAsJsonAsync($"/api/roles/{sysAdminRole.Id}", new { name = "SysAdmin" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await app.Client.PutAsJsonAsync($"/api/roles/{sysAdminRole.Id}", new { name = "Root" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await app.Client.DeleteAsync($"/api/roles/{sysAdminRole.Id}")).StatusCode);
    }

    [Fact]
    public async Task Seed_BaseRoles_AreCreatedAndAdminReceivesSysAdmin()
    {
        await using var app = await TestApplication.StartAsync();
        var admin = await app.LoginAsync();
        Assert.Contains("SysAdmin", admin.User.Roles);
        var roles = (await app.Client.GetFromJsonAsync<List<RoleViewModel>>("/api/roles"))!;
        Assert.Equal(new[] { "Admin", "SysAdmin", "User" }, roles.Select(role => role.Name));
    }
}
