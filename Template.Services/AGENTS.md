# Regla de generación de servicios

Esta regla aplica a las implementaciones ubicadas en `Template.Services/` (incluidos `Accounts/`, `Email/`, `Configuration/`). Los contratos en `Template.Services/Interfaces/` siguen su propia regla. Las convenciones generales del `AGENTS.md` raíz siguen vigentes.

## Alcance

- Los servicios contienen la lógica de negocio, validaciones, transacciones y orquestación de persistencia; los controladores solo los invocan.
- Dependencias permitidas: `Template.Data`, `Template.Model`, `Template.Common`, `Microsoft.AspNetCore.*`, `Microsoft.EntityFrameworkCore`, `Microsoft.Extensions.*`. **`Template.Services` nunca referencia `Template.Api`**; no usar `Template.Api.Models` en servicios ni interfaces.
- Los DTOs de entrada/salida de servicios viven en `Template.Model/<Dominio>` (p. ej. `Template.Model.Accounts`).
- No acceder a `HttpContext`, `ClaimsPrincipal` ni a detalles HTTP desde los servicios; recibir identificadores/parámetros explícitos.

## Naming y casing

- **Archivo y clase:** `<Entidad>Services` para servicios CRUD de entidad (p. ej. `RoleServices`) o `<Capacidad>Service` para servicios enfocados (p. ej. `PasswordService`, `SmtpEmailService`). El archivo se llama igual que la clase.
- **Interfaz:** `I<Entidad>Services` / `I<Capacidad>Service` en `Template.Services.Interfaces`; la implementación declara `: I<...>`.
- **Namespace:** file-scoped; `Template.Services` para servicios raíz o `Template.Services.<Dominio>` según la carpeta (`Accounts`, `Email`).
- **Métodos:** PascalCase con sufijo `Async`; parámetros y variables locales camelCase.
- **Campos privados:** si se declaran explícitamente, `_camelCase`; preferir parámetros del constructor primario.
- **Constantes:** PascalCase (`DeliveryProtectionPurpose`, `AdministrationLock`).
- **DTOs y helpers privados:** `Map`/`MapAsync` para entidad→DTO; `FindAsync`/`Resolve...` para búsquedas y normalización.

## Imports y estilo por defecto

- **Orden de `using`:** `System.*` primero, luego `Microsoft.*`/terceros, luego `Template.*`.
- **Usings explícitos:** solo los necesarios; eliminar imports sin uso.
- **Inyección de dependencias:** constructor primario con `ApplicationDbContext`, `UserManager<T>`, `RoleManager<T>`, `ILogger<T>`, `IOptions<T>`, `IDataProtectionProvider` u otras interfaces; registrar la implementación como `scoped` en `Program.cs` (los workers/background pueden tener su registro propio).
- **Mapeo:** los servicios mapean entidad→DTO con proyecciones LINQ o métodos `Map`/`MapAsync` privados; AutoMapper se reserva para la capa API (`Template.Api/Utils/AutoMapping.cs`). Los servicios devuelven DTOs/ViewModels, nunca entidades EF, a los controladores.
- **Async:** usar `async`/`await` en toda la cadena, aceptar `CancellationToken cancellationToken = default` como último parámetro en métodos públicos y propagarlo a consultas/escrituras. Nunca usar `.Result` ni `.Wait()`.
- **Consultas:** usar `AsNoTracking()`/`TableNoTracking` para lecturas y proyecciones; evitar N+1; paginar con `Skip`/`Take` y devolver `PagedResult<T>` cuando aplique.
- **Escrituras:** usar el `Repository<T>` base (`InsertAsync`, `UpdateAsync`, `DeleteAsync`) o `ApplicationDbContext`; para operaciones de varios pasos abrir transacción explícita con `await using var transaction = await Context.Database.BeginTransactionAsync(cancellationToken)` y hacer `CommitAsync(cancellationToken)`.
- **Concurrencia:** las invariantes de administración de cuentas usan `AccountLocks.AcquireAsync(Context)` dentro de la transacción; mantener ese patrón para operaciones que deban serializarse.
- **Configuración:** opciones tipadas en `Template.Services/Configuration` (`IOptions<T>`), con anotaciones de validación; no hardcodear URLs, credenciales ni puertos.
- **Errores de negocio:** lanzar `AccountException` (`Template.Services.Accounts`) con `AccountError.Validation`, `AccountError.NotFound` o `AccountError.Conflict` y mensajes en español; el middleware de la API los convierte a `ProblemDetails`. Para `IdentityResult` usar `AccountException.EnsureSuccess(result)`. Envolver `DbUpdateException` como `AccountError.Conflict` cuando corresponda.
- **No capturar en el servicio** excepciones de negocio para devolver códigos; solo capturar errores técnicos que se traduzcan a un error de dominio o para logging/reintento justificado.
- **Logging:** estructurado (`logger.LogInformation("Created role {RoleId} with name {RoleName}.", role.Id, role.Name)`); registrar cambios de estado relevantes. Nunca loguear contraseñas, tokens, cuerpos de correo, direcciones de correo ni secretos; en errores de entrega loguear solo el tipo de excepción si el mensaje puede filtrar datos.
- **Seguridad:** no devolver contraseñas/hashes; revocar sesiones actualizando el security stamp cuando cambien credenciales, roles o estado; no confiar en datos de autorización enviados por el cliente.
- **Sin lógica HTTP:** no construir `IActionResult`, no leer `Request`/`Response`, no usar `HttpContext`; eso pertenece al controlador.

## Regions

En servicios con varias secciones pueden usarse regions (`#region ...`) solo si mejoran la lectura; en servicios pequeños omitirlas. Cuando se usen, agrupar por responsabilidad (p. ej. operaciones públicas y helpers privados) y no crear regions vacías.

## Esqueleto de referencia

Servicio CRUD con `Repository<T>`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Template.Data;
using Template.Data.Repository;
using Template.Model.Accounts;
using Template.Model.Entities;
using Template.Services.Accounts;
using Template.Services.Interfaces;

namespace Template.Services;

public sealed class RecursoServices(ApplicationDbContext context, ILogger<RecursoServices> logger)
    : Repository<Recurso>(context), IRecursoServices
{
    public async Task<PagedResult<RecursoViewModel>> ListAsync(RecursoQuery query,
        CancellationToken cancellationToken = default)
    {
        var source = TableNoTracking.OrderBy(recurso => recurso.Id);
        var total = await source.CountAsync(cancellationToken);
        var items = await source.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(recurso => new RecursoViewModel(recurso.Id, recurso.Nombre))
            .ToListAsync(cancellationToken);
        return new(items, total, query.Page, query.PageSize);
    }

    public async Task<RecursoViewModel> GetAsync(int id, CancellationToken cancellationToken = default) =>
        Map(await FindAsync(id, cancellationToken));

    public async Task<RecursoViewModel> CreateAsync(CreateRecursoRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);
        var entity = new Recurso { Nombre = NormalizeName(request.Nombre) };
        await InsertAsync(entity);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Created recurso {RecursoId}.", entity.Id);
        return Map(entity);
    }

    private async Task<Recurso> FindAsync(int id, CancellationToken cancellationToken) =>
        await TableNoTracking.FirstOrDefaultAsync(recurso => recurso.Id == id, cancellationToken)
        ?? throw new AccountException(AccountError.NotFound, "Recurso no encontrado.");

    private static string NormalizeName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is < 2 or > 250)
            throw new AccountException(AccountError.Validation, "El nombre debe tener entre 2 y 250 caracteres.");
        return trimmed;
    }

    private static RecursoViewModel Map(Recurso recurso) => new(recurso.Id, recurso.Nombre);
}
```

## Lista de verificación antes de cerrar un servicio

- Archivo/clase con el nombre y namespace correctos; implementa su interfaz.
- Sin referencias a `Template.Api` ni a `HttpContext`; DTOs desde `Template.Model`.
- Métodos `Async` con `CancellationToken` propagado; sin `.Result`/`.Wait()`.
- Lecturas con `AsNoTracking`/`TableNoTracking`; escrituras transaccionales cuando hay varios pasos.
- Errores de negocio vía `AccountException`; sin lógica de autorización basada en datos del cliente.
- Sin AutoMapper; mapeo explícito y retorno de DTOs/ViewModels.
- Logging estructurado sin PII, tokens, contraseñas ni secretos.
- Compila sin warnings de nulabilidad y sin usings innecesarios.
