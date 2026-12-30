# Regla de generación de interfaces de servicios

Esta regla aplica a los contratos ubicados en `Template.Services/Interfaces/`. Las convenciones generales del `AGENTS.md` raíz y la regla de `Template.Services/` siguen vigentes.

## Alcance

- Una interfaz por servicio, en su propio archivo `<I...>.cs` dentro de `Template.Services.Interfaces`.
- Las interfaces definen el contrato que consumen controladores, workers y otras capas; no contienen implementación, lógica, atributos ni constantes.
- No referenciar `Template.Api` ni `Template.Api.Models`: los tipos de entrada/salida deben vivir en `Template.Model/<Dominio>`. Los tipos de EF Core solo aparecen como restricción genérica de `IRepository<TEntity>`.

## Naming y casing

- **Archivo e interfaz:** `I<Entidad>Services` para servicios CRUD de entidad (p. ej. `IRoleServices`) o `I<Capacidad>Service` para servicios enfocados (p. ej. `IPasswordService`, `IEmailService`). El archivo se llama igual que la interfaz.
- **Namespace:** file-scoped `Template.Services.Interfaces;`.
- **Métodos:** PascalCase con sufijo `Async` (p. ej. `ListAsync`, `GetAsync`, `CreateAsync`, `DeleteAsync`).
- **Parámetros:** camelCase; `cancellationToken` como último parámetro.
- **DTOs:** `<Entidad>ViewModel`, `<Entidad>SelectViewModel`, `<Entidad>Query`, `Create<Entidad>Request`, `Update<Entidad>Request` según la regla de modelos.
- **CRUD:** heredar de `IRepository<TEntity>` (namespace `Template.Data.Repository`) cuando el servicio exponga operaciones genéricas del repositorio; no redeclarar métodos que ya aporta `IRepository<TEntity>`.

## Imports y estilo por defecto

- **Orden de `using`:** `System.*` primero, luego `Microsoft.*`/terceros, luego `Template.*`.
- **Usings explícitos:** solo los necesarios (`Template.Data.Repository`, `Template.Model.<Dominio>`, `Template.Model.Entities`); eliminar imports sin uso.
- **Namespace file-scoped** y un espacio entre `using`, namespace y tipo.
- **Firmas:** devolver `Task<T>` cuando hay resultado y `Task` cuando no; usar `IReadOnlyList<T>`, `PagedResult<T>` o DTOs concretos.
- **Cancelación:** todos los métodos asíncronos aceptan `CancellationToken cancellationToken = default` como último parámetro.
- **Nulabilidad:** respetar `Nullable` habilitado; no usar `!` en firmas para ocultar opcionalidad.
- **Documentación:** añadir comentario XML en español cuando el contrato o sus reglas no sean evidentes.

## Métodos genéricos esperados

Para un servicio CRUD de recurso, además de lo heredado de `IRepository<TEntity>`, declarar cuando apliquen:

1. `Task<PagedResult<TViewModel>> ListAsync(TQuery query, CancellationToken cancellationToken = default);`
2. `Task<IReadOnlyList<TSelectViewModel>> ListSelectAsync(CancellationToken cancellationToken = default);`
3. `Task<TViewModel> GetAsync(TId id, CancellationToken cancellationToken = default);`
4. `Task<TViewModel> CreateAsync(CreateTRequest request, CancellationToken cancellationToken = default);`
5. `Task<TViewModel> UpdateAsync(TId id, UpdateTRequest request, CancellationToken cancellationToken = default);`
6. `Task DeleteAsync(TId id, CancellationToken cancellationToken = default);`

Reglas de estas firmas:

- Los métodos de lectura/escritura de alto nivel reciben y devuelven DTOs/ViewModels, nunca entidades EF.
- Mantener el nombre `Async` y el `CancellationToken` al final; los métodos que no necesiten cancelación (p. ej. `SeedAsync`) pueden omitirlo solo si no realizan I/O cancelable.
- No declarar parámetros opcionales innecesarios ni sobrecargas ambiguas.
- Si el servicio es de capacidad (no CRUD), exponer solo los métodos cohesivos que necesita su consumidor, con el mismo estilo de naming y cancelación.
- No incluir métodos síncronos si la operación hace I/O; no exponer `DbContext`, `IQueryable` ni tipos de EF en el contrato de servicio (salvo la herencia de `IRepository<TEntity>`).

## Esqueleto de referencia

```csharp
using Template.Data.Repository;
using Template.Model.Accounts;
using Template.Model.Entities;

namespace Template.Services.Interfaces;

public interface IRecursoServices : IRepository<Recurso>
{
    Task<PagedResult<RecursoViewModel>> ListAsync(RecursoQuery query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecursoSelectViewModel>> ListSelectAsync(CancellationToken cancellationToken = default);
    Task<RecursoViewModel> GetAsync(int id, CancellationToken cancellationToken = default);
    Task<RecursoViewModel> CreateAsync(CreateRecursoRequest request, CancellationToken cancellationToken = default);
    Task<RecursoViewModel> UpdateAsync(int id, UpdateRecursoRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
```

Servicio de capacidad:

```csharp
using Template.Model.Accounts;

namespace Template.Services.Interfaces;

public interface IRecursoExportService
{
    Task<byte[]> ExportAsync(RecursoQuery query, CancellationToken cancellationToken = default);
}
```

## Lista de verificación antes de cerrar una interfaz

- Archivo e interfaz en PascalCase con prefijo `I` y namespace file-scoped `Template.Services.Interfaces;`.
- Hereda de `IRepository<TEntity>` solo si corresponde; métodos CRUD estándar respetados.
- Métodos `Async` con `CancellationToken cancellationToken = default` al final.
- DTOs/ViewModels desde `Template.Model.<Dominio>`; sin referencias a `Template.Api`.
- Sin implementación, atributos, constantes ni lógica.
- Compila sin warnings de nulabilidad y sin usings innecesarios.
