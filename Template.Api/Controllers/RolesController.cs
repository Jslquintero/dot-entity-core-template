using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Template.Model.Accounts;
using Template.Model.Entities;
using Template.Services.Interfaces;

namespace Template.Api.Controllers;

[ApiController, Authorize(Roles = SystemRoles.SysAdmin), Route("api/roles")]
public class RolesController(IRoleServices roles) : ControllerBase
{
    /// <summary>Lista los roles disponibles ordenados por nombre.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<RoleViewModel>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RoleViewModel>>> ListAsync(CancellationToken cancellationToken) =>
        Ok(await roles.ListRolesAsync(cancellationToken));

    /// <summary>Obtiene un rol por identificador. Solo SysAdmin.</summary>
    [HttpGet("{id}", Name = "GetRoleById")]
    [ProducesResponseType<RoleViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoleViewModel>> GetAsync(string id, CancellationToken cancellationToken) =>
        Ok(await roles.GetRoleAsync(id, cancellationToken));

    /// <summary>Crea un rol personalizado. Solo SysAdmin.</summary>
    [HttpPost]
    [ProducesResponseType<RoleViewModel>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoleViewModel>> CreateAsync(RoleRequest request, CancellationToken cancellationToken)
    {
        var role = await roles.CreateRoleAsync(request, cancellationToken);
        return CreatedAtRoute("GetRoleById", new { id = role.Id }, role);
    }

    /// <summary>Renombra un rol personalizado. Solo SysAdmin.</summary>
    [HttpPut("{id}")]
    [ProducesResponseType<RoleViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoleViewModel>> UpdateAsync(string id, RoleRequest request, CancellationToken cancellationToken) =>
        Ok(await roles.UpdateRoleAsync(id, request, cancellationToken));

    /// <summary>Elimina un rol personalizado sin usuarios asignados. Solo SysAdmin.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteAsync(string id, CancellationToken cancellationToken)
    {
        await roles.DeleteRoleAsync(id, cancellationToken);
        return NoContent();
    }
}
