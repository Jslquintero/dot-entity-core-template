# Regla de generación de modelos de API

Esta regla aplica a los ViewModels y DTOs HTTP ubicados en `Template.Api/Models/`. Las convenciones generales del `AGENTS.md` raíz siguen vigentes; este documento las concreta para los modelos expuestos por la API.

## Alcance

- `Template.Api/Models/` contiene ViewModels, requests y responses propios de la capa HTTP (p. ej. `LoginViewModel`, `LoginResponse`).
- Los DTOs de dominio/aplicación compartidos entre servicios viven en `Template.Model/<Dominio>` (p. ej. `Template.Model.Accounts`). No duplicar un DTO en `Template.Api/Models` si ya existe en `Template.Model`.
- Un ViewModel nunca expone entidades de EF Core, `DbContext`, atributos de base de datos ni lógica de acceso a datos.
- El mapeo entidad → ViewModel se registra en `Template.Api/Utils/AutoMapping.cs` (perfil de AutoMapper).
- Los modelos son contratos públicos de la API: no incluir contraseñas, hashes, tokens internos ni campos de auditoría sensibles.

## Naming y casing

- **Archivo y clase:** `<Entidad>ViewModel` en PascalCase; el archivo se llama igual que la clase (`<Entidad>ViewModel.cs`).
- **Requests:** `<Accion><Entidad>Request` o `<Entidad>ViewModel` si se reutiliza entrada/salida; **responses** compuestas: `<Accion>Response` (p. ej. `LoginResponse`).
- **Filtros/paginación:** `<Entidad>Query` en PascalCase, con propiedades de filtro explícitas y, si aplica, `Page`/`PageSize`.
- **Selectores:** `<Entidad>SelectViewModel` para listas ligeras de selección.
- **Namespace:** file-scoped `Template.Api.Models;`.
- **Un tipo público por archivo:** evitar varios ViewModels en un mismo `.cs`; los auxiliares pequeños y muy relacionados pueden compartir archivo solo si no hay ambigüedad.
- **Propiedades:** PascalCase; relaciones anidadas con el nombre de la entidad (`Cliente`, `Pedido`), claves foráneas como `<Relacion>Id`.
- **Campos privados:** no suelen ser necesarios; si aparecen, `_camelCase`.
- **Booleanos:** nombrar en positivo (`IsActive`, `Bonificado`, `GenerarReciboCobroPendiente`), evitando dobles negaciones.
- **Colecciones:** `IReadOnlyList<T>` o `List<T>` en la propiedad, inicializadas vacías cuando corresponda; no exponer `IEnumerable` mutable sin intención.

## Imports y estilo por defecto

- **Orden de `using`:** `System.*` primero, luego `Microsoft.*`/terceros, luego `Template.*`.
- **Usings explícitos:** solo los necesarios; eliminar imports sin uso (no copiar usings de Entity Framework, `NotMapped`, `Linq`, `Text` o `Threading.Tasks` si no se usan).
- **Namespace file-scoped** y un espacio entre `using`, namespace y tipo.
- **Tipo:** preferir `public sealed record` con propiedades `{ get; init; }`. Usar `required` en propiedades obligatorias y `?` en opcionales.
- **Anotaciones:** validar en los modelos de entrada con `System.ComponentModel.DataAnnotations` (`[Required]`, `[StringLength]`, `[Range]`, `[EmailAddress]`, `[MaxLength]`, etc.).
- **Tipos:** `decimal`/`decimal?` para importes, `DateTime?` para fechas opcionales, `int`/`Guid`/`string` según el identificador real de la entidad.
- **Documentación:** añadir comentario XML en español en el tipo cuando el contrato o sus reglas no sean evidentes.
- **Sin lógica:** no incluir constructores con lógica de negocio, servicios, acceso a datos ni validaciones complejas; solo propiedades, anotaciones y, si aplica, cálculos derivados simples.

## Regions

Usar regions solo para organizar modelos con muchas propiedades; en modelos pequeños pueden omitirse. Cuando se usen, respetar este orden y nombres:

```csharp
#region Propiedades
// Campos escalares del contrato: ids, fechas, importes, textos, estado, etc.
#endregion

#region Calculados
// Solo si es necesaria: propiedades derivadas de solo lectura.
#endregion

#region Relaciones
// Solo si es necesaria: ViewModels anidados y colecciones relacionadas.
#endregion
```

- `#region Propiedades`: obligatoria cuando se usan regions; agrupa los campos que viajan en el contrato.
- `#region Calculados`: **solo existe si es necesaria**. Incluye propiedades calculadas de solo lectura (p. ej. `EstadoString`), sin acceso a base de datos, servicios ni estado externo; deben tolerar valores nulos y no lanzar excepciones.
- `#region Relaciones`: **solo existe si es necesaria**. Contiene ViewModels anidados (`OtraEntidadViewModel?`) y colecciones (`IReadOnlyList<OtraEntidadViewModel>?`); nunca entidades de EF Core.
- No crear regions vacías ni con una sola región trivial si el archivo es corto.

## Patrones genéricos esperados

- **ViewModel de entidad:** debe incluir al menos `Id`; incluir claves foráneas (`<Relacion>Id`), fechas de auditoría (`FechaAlta`, `FechaModificacion`) y campos de estado si el recurso los maneja.
- **Query de listado:** incluir los filtros necesarios (`Id`, rango de fechas `FechaDesde`/`FechaHasta`, textos, estados, claves foráneas) y, si el endpoint es paginado, `Page`/`PageSize` con `[Range]`. No exponer `Include` de EF Core; los filtros de relaciones se declaran explícitamente.
- **SelectViewModel:** solo `Id` y los campos mínimos para mostrar/etiquetar la opción (p. ej. `Id`, `Nombre` o `Email`/`Name`).
- **Request de creación/actualización:** propiedades obligatorias con `required` y anotaciones; sin `Id` en creación; sin campos que el cliente no deba controlar (auditoría, empresa, estado interno) salvo que la regla de negocio lo permita explícitamente.
- **Archivos:** usar `IFormFile?` solo en modelos de entrada que reciban archivos; no incluirlo en responses JSON.
- **Herencia:** evitar jerarquías de herencia entre ViewModels salvo que aporten reutilización clara; preferir composición con ViewModels de relaciones.

## Esqueleto de referencia

Sustituir `Recurso` por el nombre real de la entidad. Omitir `Calculados` y `Relaciones` si el modelo no las necesita.

`RecursoViewModel.cs`:

```csharp
namespace Template.Api.Models;

public sealed record RecursoViewModel
{
    #region Propiedades
    public int Id { get; init; }
    public string? Nombre { get; init; }
    public decimal? Importe { get; init; }
    public int? Estado { get; init; }
    public DateTime? FechaAlta { get; init; }
    public DateTime? FechaModificacion { get; init; }
    public int? ClienteId { get; init; }
    #endregion

    #region Calculados
    public string EstadoTexto => Estado switch
    {
        1 => "Pendiente",
        2 => "Confirmado",
        3 => "Cancelado",
        _ => string.Empty
    };
    #endregion

    #region Relaciones
    public ClienteViewModel? Cliente { get; init; }
    public IReadOnlyList<RecursoDetalleViewModel>? Detalles { get; init; }
    #endregion
}
```

`RecursoQuery.cs`:

```csharp
using System.ComponentModel.DataAnnotations;

namespace Template.Api.Models;

public sealed record RecursoQuery
{
    public int? Id { get; init; }
    public string? Nombre { get; init; }
    public int? Estado { get; init; }
    public int? ClienteId { get; init; }
    public DateTime? FechaDesde { get; init; }
    public DateTime? FechaHasta { get; init; }
    [Range(1, 1000000)]
    public int Page { get; init; } = 1;
    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}
```

`CreateRecursoRequest.cs`:

```csharp
using System.ComponentModel.DataAnnotations;

namespace Template.Api.Models;

public sealed record CreateRecursoRequest
{
    [Required, StringLength(250)]
    public required string Nombre { get; init; }
    [Range(0, 999999999)]
    public decimal? Importe { get; init; }
    public int? ClienteId { get; init; }
}
```

## Lista de verificación antes de cerrar un modelo

- Archivo/clase en PascalCase y namespace file-scoped `Template.Api.Models;`.
- `sealed record` con `init`, `required` y `?` correctos según obligatoriedad.
- Anotaciones de validación en modelos de entrada; sin usings innecesarios.
- Sin entidades EF Core, `DbContext`, atributos de base de datos ni secretos.
- `#region Calculados` y `#region Relaciones` solo si son necesarias; sin regions vacías.
- Propiedades calculadas de solo lectura, seguras ante nulos y sin acceso a datos.
- Compila sin warnings de nulabilidad.
