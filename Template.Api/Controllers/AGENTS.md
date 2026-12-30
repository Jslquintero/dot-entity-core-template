# Regla de generación de controladores

Esta regla aplica a todos los controladores ubicados en `Template.Api/Controllers/`. Las convenciones generales del repositorio definidas en el `AGENTS.md` raíz siguen vigentes; este documento las concreta para la capa de API.

## Alcance

- Todo controlador de recurso/entidad debe exponer el conjunto completo de acciones CRUD descrito abajo.
- Los controladores especializados (autenticación, contraseñas, procesos) pueden omitir acciones que no apliquen, pero mantienen naming, imports, atributos, respuestas documentadas y seguridad.
- La lógica de negocio, transacciones y acceso a datos viven siempre en `Template.Services`; el controlador solo orquesta.

## Naming y casing

- **Archivo y clase:** `<RecursoPlural>Controller` en PascalCase (p. ej. `RecursosController`). El archivo debe llamarse igual que la clase: `<RecursoPlural>Controller.cs`.
- **Namespace:** file-scoped `Template.Api.Controllers;`.
- **Rutas:** `api/<recurso>` en minúsculas y plural (p. ej. `api/recursos`). Los segmentos de acción van en minúsculas y los parámetros de ruta como `{id}` (p. ej. `api/recursos/{id}`, `api/recursos/{id}/estado`).
- **Rutas con nombre:** usar `Name = "Get<Entidad>ById"` en el `GET` por identificador para poder devolver `CreatedAtRoute` desde la creación.
- **Métodos públicos:** PascalCase y sufijo `Async` (p. ej. `ListAsync`, `GetAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`, `SelectAsync`).
- **Parámetros y variables locales:** camelCase.
- **Campos privados:** `_camelCase` con prefijo de guion bajo.
- **DTOs:** `<Entidad>ViewModel` para salida, `<Entidad>SelectViewModel` para selectores, `<Entidad>Query` para filtros/paginación, `<Entidad>Request` o `Create/Update<Entidad>Request` para entrada.
- **Servicios:** interfaz `I<Recurso>Services` en `Template.Services.Interfaces`; implementación en `Template.Services`. El controlador depende solo de la interfaz.
- **Inyección de dependencias:** constructor primario cuando el controlador sea simple, inyectando servicios por interfaz (p. ej. `IRecursoServices`) y, si aplica, `ILogger<T>` o servicios de Identity (`UserManager<User>`, `SignInManager<User>`).
- **Identificadores:** respetar el tipo real de la entidad (`string` para Identity, `int`/`Guid` para el resto); no convertir a `int` de forma implícita.
- **Usuario actual:** si se requiere, usar `User.FindFirstValue(ClaimTypes.NameIdentifier)!` (y una propiedad privada `CurrentUserId` cuando se repita).

## Imports y atributos por defecto

- **Orden de `using`:** `System.*` primero, luego terceros/Microsoft, luego proyectos (`Template.Api.Models`, `Template.Model.*`, `Template.Services.Interfaces`).
- **Usings explícitos:** declarar solo los necesarios; eliminar imports sin uso.
- **Usings frecuentes:** `System.Security.Claims`, `Microsoft.AspNetCore.Authorization`, `Microsoft.AspNetCore.Mvc`, `Microsoft.AspNetCore.RateLimiting`, `Microsoft.AspNetCore.Identity` (si se usa Identity), y los namespaces del modelo, DTOs y servicios.
- **Atributos base:**
  - `[ApiController]`
  - `[Route("api/<recurso>")]`
  - `[Authorize]` a nivel de controlador cuando todos los endpoints requieren sesión.
- **Excepciones de autorización:** `[AllowAnonymous]` solo en endpoints públicos (login, recuperación de contraseña). La autorización por rol se declara con `[Authorize(Roles = SystemRoles.X)]` a nivel de acción o controlador.
- **Respuestas documentadas:** cada acción debe declarar `[ProducesResponseType<T>(StatusCodes.Status200OK)]`, `[ProducesResponseType(StatusCodes.Status201Created)]`, `[ProducesResponseType(StatusCodes.Status204NoContent)]`, `[ProducesResponseType(StatusCodes.Status400BadRequest)]`, `[ProducesResponseType(StatusCodes.Status404NotFound)]`, `[ProducesResponseType(StatusCodes.Status409Conflict)]`, etc., según corresponda.
- **Rate limiting:** aplicar `[EnableRateLimiting("...")]` en endpoints sensibles (login, recuperación/cambio de contraseña).
- **Documentación:** cada acción debe incluir comentario XML en español describiendo qué hace y, si aplica, restricciones de rol o comportamiento.
- **Seguridad:** las respuestas nunca incluyen contraseñas, hashes ni tokens internos sensibles.

## DTOs, validación y errores

- Los DTOs viven en `Template.Model/<Dominio>` (p. ej. `Template.Model.Accounts`), salvo DTOs específicos de la capa HTTP que ya estén en `Template.Api/Models`.
- Usar `sealed record` con propiedades `{ get; init; }`, `required` para obligatorias y anotaciones de `System.ComponentModel.DataAnnotations` (`[Required]`, `[StringLength]`, `[Range]`, `[EmailAddress]`, etc.).
- Reutilizar `PagedResult<T>` (hoy en `Template.Model.Accounts`) para listados paginados; no duplicarlo.
- El proyecto no usa AutoMapper: los servicios devuelven directamente `ViewModel`/DTOs o mapean entidad→DTO dentro del servicio. No añadir AutoMapper salvo petición explícita.
- Los errores de negocio se lanzan desde los servicios con `AccountException` (`Template.Services.Accounts`) y `AccountError`; el middleware `AccountExceptionHandler` los transforma en `ProblemDetails`: `NotFound` → 404, `Conflict` → 409, `Validation` → 400.
- Los controladores no capturan excepciones de negocio ni devuelven `BadRequest(ex.Message)`; dejan propagar la excepción. Para operaciones de Identity, usar `AccountException.EnsureSuccess(result)`.
- Loguear con logging estructurado solo cuando el controlador realmente capture una excepción técnica.

## Métodos genéricos obligatorios (convención REST)

Todo controlador de recurso debe exponer, como mínimo, el siguiente conjunto de acciones, adaptando el tipo de identificador y las reglas de negocio/permisos del recurso:

1. **`ListAsync`** — `GET` sobre la colección (`[HttpGet]`). Recibe query de filtros/paginación (`<Entidad>Query`) y `CancellationToken`. Devuelve `ActionResult<PagedResult<...>>` o `ActionResult<IReadOnlyList<...>>` con `Ok(...)`.
2. **`SelectAsync`** — `GET` en subruta `select` (`[HttpGet("select")]`). Devuelve una lista ligera para selectores (`Ok(...)`) y acepta `CancellationToken`.
3. **`GetAsync`** — `GET {id}` (`[HttpGet("{id}", Name = "Get<Entidad>ById")]`). Recibe el identificador, acepta `CancellationToken` y documenta `200` y `404`; devuelve `Ok(...)`.
4. **`CreateAsync`** — `POST` (`[HttpPost]`). Recibe el DTO de entrada validado, acepta `CancellationToken`, documenta `201` y errores de validación/conflicto, y devuelve `CreatedAtRoute("Get<Entidad>ById", new { id = entity.Id }, entity)`.
5. **`UpdateAsync`** — `PUT {id}` (`[HttpPut("{id}")]`). Recibe identificador y DTO de actualización, acepta `CancellationToken`, documenta `200`, `400`, `404` y `409` según aplique; devuelve `Ok(...)`.
6. **`DeleteAsync`** — `DELETE {id}` (`[HttpDelete("{id}")]`). Recibe el identificador, acepta `CancellationToken` y devuelve `NoContent()` documentando `204`, `404` y `409` si corresponde.

Requisitos transversales de estas acciones:

- Devolver tipos concretos: `ActionResult<T>` cuando se retorna contenido y `IActionResult` cuando no (p. ej. `DeleteAsync`).
- Delegar toda la lógica y validación de negocio a los servicios; el controlador no consulta el `DbContext` directamente.
- Usar `async`/`await` en toda la cadena y aceptar `CancellationToken` en las operaciones asíncronas.
- Mantener las acciones pequeñas y expresivas; usar cuerpos de expresión (`=>`) cuando la acción sea una sola llamada a servicio.

## Esqueleto de referencia

Sustituir `Recurso`/`Recursos` por el nombre real de la entidad y su dominio. Los namespaces de DTOs y servicios se ajustan al dominio correspondiente.

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Template.Model.Accounts;
using Template.Model.Entities;
using Template.Model.Recursos;
using Template.Services.Interfaces;

namespace Template.Api.Controllers;

[ApiController]
[Route("api/recursos")]
[Authorize]
public class RecursosController(IRecursoServices recursos) : ControllerBase
{
    /// <summary>Lista recursos con filtros y paginación.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<RecursoViewModel>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<RecursoViewModel>>> ListAsync(
        [FromQuery] RecursoQuery query, CancellationToken cancellationToken) =>
        Ok(await recursos.ListAsync(query, cancellationToken));

    /// <summary>Lista ligera de recursos para selectores.</summary>
    [HttpGet("select")]
    [ProducesResponseType<IReadOnlyList<RecursoSelectViewModel>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RecursoSelectViewModel>>> SelectAsync(
        CancellationToken cancellationToken) =>
        Ok(await recursos.ListSelectAsync(cancellationToken));

    /// <summary>Obtiene un recurso por identificador.</summary>
    [HttpGet("{id}", Name = "GetRecursoById")]
    [ProducesResponseType<RecursoViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecursoViewModel>> GetAsync(int id, CancellationToken cancellationToken) =>
        Ok(await recursos.GetAsync(id, cancellationToken));

    /// <summary>Crea un recurso.</summary>
    [HttpPost]
    [ProducesResponseType<RecursoViewModel>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RecursoViewModel>> CreateAsync(
        CreateRecursoRequest request, CancellationToken cancellationToken)
    {
        var recurso = await recursos.CreateAsync(request, cancellationToken);
        return CreatedAtRoute("GetRecursoById", new { id = recurso.Id }, recurso);
    }

    /// <summary>Actualiza un recurso.</summary>
    [HttpPut("{id}")]
    [ProducesResponseType<RecursoViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecursoViewModel>> UpdateAsync(
        int id, UpdateRecursoRequest request, CancellationToken cancellationToken) =>
        Ok(await recursos.UpdateAsync(id, request, cancellationToken));

    /// <summary>Elimina un recurso.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        await recursos.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
```

## Lista de verificación antes de cerrar un controlador

- Archivo/clase en PascalCase con sufijo `Controller` y namespace file-scoped.
- Ruta en minúsculas/plural y ruta con nombre `Get<Entidad>ById`.
- `[ApiController]`, `[Route]`, `[Authorize]` y `[ProducesResponseType]` correctos.
- CRUD completo (`ListAsync`, `SelectAsync`, `GetAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`), salvo controlador especializado justificado.
- Métodos con sufijo `Async`, `CancellationToken` y `ActionResult<T>`/`IActionResult` adecuados.
- Servicios usados por interfaz, sin lógica de negocio ni `DbContext` en el controlador.
- Errores de negocio vía `AccountException`/middleware, sin filtrar contraseñas, hashes ni mensajes internos.
- Compila sin warnings de nulabilidad y sin usings innecesarios.
