using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Template.Model.Accounts;
using Template.Services.Interfaces;

namespace Template.Api.Controllers;

[ApiController]
[Route("api/passwords")]
public class PasswordsController(IPasswordService passwords) : ControllerBase
{
    /// <summary>Solicita recuperación sin revelar si el correo pertenece a una cuenta.</summary>
    [AllowAnonymous, EnableRateLimiting("recovery"), HttpPost("forgot")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ForgotAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await passwords.RequestResetAsync(request.Email, cancellationToken);
        return Accepted(new { message = "Si la cuenta está activa, recibirás instrucciones para restablecer la contraseña." });
    }

    /// <summary>Restablece la contraseña con un token temporal. No inicia sesión automáticamente.</summary>
    [AllowAnonymous, EnableRateLimiting("password"), HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetAsync(ResetPasswordRequest request)
    {
        await passwords.ResetAsync(request);
        return NoContent();
    }

    /// <summary>Cambia la contraseña propia, verificando la actual, y revoca todas las sesiones.</summary>
    [Authorize, EnableRateLimiting("password"), HttpPost("change")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangeAsync(ChangePasswordRequest request)
    {
        await passwords.ChangeAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, request);
        return NoContent();
    }
}
