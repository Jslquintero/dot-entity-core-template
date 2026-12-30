using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Template.Model.Accounts;
using Template.Services.Interfaces;

namespace Template.Api.Controllers;

[ApiController, Authorize(Roles = "SysAdmin"), Route("api/roles")]
public class RolesController(IRoleServices roles) : ControllerBase
{
    /// <summary>Lista los roles disponibles para asignarlos a usuarios.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<RoleViewModel>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RoleViewModel>>> ListAsync(CancellationToken cancellationToken) =>
        Ok(await roles.ListRolesAsync(cancellationToken));
}
