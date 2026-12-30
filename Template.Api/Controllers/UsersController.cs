using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Template.Api.Models;
using Template.Api.Services;
using Template.Model.Accounts;
using Template.Model.Entities;
using Template.Services.Accounts;
using Template.Services.Interfaces;

namespace Template.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public class UsersController(UserManager<User> users, SignInManager<User> signInManager,
    TokenService tokens, IUserAccountService accounts, IPasswordService passwords) : ControllerBase
{
    /// <summary>Autentica a un usuario activo y devuelve un JWT de corta duración.</summary>
    [AllowAnonymous, EnableRateLimiting("login"), HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> LoginAsync(LoginViewModel model)
    {
        var user = await users.FindByEmailAsync(model.Email);
        if (user is null || !user.IsActive || user.TwoFactorEnabled)
            return Unauthorized();
        var result = await signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: true);
        return result.Succeeded ? Ok(await tokens.CreateAsync(user)) : Unauthorized();
    }

    /// <summary>Devuelve el perfil del usuario autenticado.</summary>
    [HttpGet("me")]
    [ProducesResponseType<UserViewModel>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserViewModel>> MeAsync() => Ok(await accounts.GetAsync(CurrentUserId));

    /// <summary>Actualiza el nombre y apellido propios, sin modificar correo ni permisos.</summary>
    [HttpPut("me")]
    [ProducesResponseType<UserViewModel>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserViewModel>> UpdateMeAsync(UpdateProfileRequest request) =>
        Ok(await accounts.UpdateProfileAsync(CurrentUserId, request));

    /// <summary>Revoca todas las sesiones JWT del usuario autenticado.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> LogoutAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
            return Unauthorized();
        AccountException.EnsureSuccess(await users.UpdateSecurityStampAsync(user));
        return NoContent();
    }

    /// <summary>Lista usuarios con búsqueda y paginación. Solo SysAdmin.</summary>
    [Authorize(Roles = SystemRoles.SysAdmin), HttpGet]
    [ProducesResponseType<PagedResult<UserViewModel>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<UserViewModel>>> ListAsync([FromQuery] UserQuery query, CancellationToken cancellationToken) =>
        Ok(await accounts.ListAsync(query, cancellationToken));

    /// <summary>Lista ligera de usuarios para selectores. Solo SysAdmin.</summary>
    [Authorize(Roles = SystemRoles.SysAdmin), HttpGet("select")]
    [ProducesResponseType<IReadOnlyList<UserSelectViewModel>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserSelectViewModel>>> SelectAsync(CancellationToken cancellationToken) =>
        Ok(await accounts.ListSelectAsync(cancellationToken));

    /// <summary>Obtiene un usuario por identificador. Solo SysAdmin.</summary>
    [Authorize(Roles = SystemRoles.SysAdmin), HttpGet("{id}", Name = "GetUserById")]
    [ProducesResponseType<UserViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserViewModel>> GetAsync(string id) => Ok(await accounts.GetAsync(id));

    /// <summary>Crea una cuenta con los roles indicados (por defecto User). Solo SysAdmin.</summary>
    [Authorize(Roles = SystemRoles.SysAdmin), HttpPost]
    [ProducesResponseType<UserViewModel>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserViewModel>> CreateAsync(CreateUserRequest request)
    {
        var user = await accounts.CreateAsync(request);
        return CreatedAtRoute("GetUserById", new { id = user.Id }, user);
    }

    /// <summary>Actualiza el nombre y apellido de una cuenta. Solo SysAdmin.</summary>
    [Authorize(Roles = SystemRoles.SysAdmin), HttpPut("{id}")]
    [ProducesResponseType<UserViewModel>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserViewModel>> UpdateAsync(string id, UpdateProfileRequest request) =>
        Ok(await accounts.UpdateProfileAsync(id, request));

    /// <summary>Reemplaza los roles y revoca las sesiones de la cuenta. Solo SysAdmin.</summary>
    [Authorize(Roles = SystemRoles.SysAdmin), HttpPut("{id}/roles")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetRolesAsync(string id, SetUserRolesRequest request)
    {
        await accounts.SetRolesAsync(id, request.Roles);
        return NoContent();
    }

    /// <summary>Activa o desactiva una cuenta y revoca sus sesiones. Solo SysAdmin.</summary>
    [Authorize(Roles = SystemRoles.SysAdmin), HttpPut("{id}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetStatusAsync(string id, SetUserStatusRequest request)
    {
        await accounts.SetActiveAsync(id, request.IsActive!.Value);
        return NoContent();
    }

    /// <summary>Elimina el bloqueo por intentos fallidos; no reactiva una cuenta deshabilitada.</summary>
    [Authorize(Roles = SystemRoles.SysAdmin), HttpPost("{id}/unlock")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UnlockAsync(string id)
    {
        await accounts.UnlockAsync(id);
        return NoContent();
    }

    /// <summary>Solicita el correo de recuperación para una cuenta. Nunca establece una contraseña genérica.</summary>
    [Authorize(Roles = SystemRoles.SysAdmin), EnableRateLimiting("recovery"), HttpPost("{id}/password-reset")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> RequestResetAsync(string id, CancellationToken cancellationToken)
    {
        var user = await accounts.GetAsync(id);
        await passwords.RequestResetAsync(user.Email, cancellationToken);
        return Accepted();
    }

    /// <summary>Elimina una cuenta y sus datos de Identity. Solo SysAdmin.</summary>
    [Authorize(Roles = SystemRoles.SysAdmin), HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAsync(string id)
    {
        await accounts.DeleteAsync(id);
        return NoContent();
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
