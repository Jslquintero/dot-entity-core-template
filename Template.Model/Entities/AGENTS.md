# Regla de generación de entidades

Esta regla aplica a las entidades de persistencia ubicadas en `Template.Model/Entities/`. Las convenciones generales del `AGENTS.md` raíz siguen vigentes.

## Alcance

- `Template.Model/Entities/` contiene entidades de EF Core, entidades de Identity y constantes de dominio persistente (p. ej. `SystemRoles`).
- No colocar aquí DTOs, ViewModels, queries ni requests: esos viven en `Template.Model/<Dominio>` o en `Template.Api/Models` según corresponda.
- Las entidades no contienen lógica de negocio, llamadas a servicios, acceso a datos ni validaciones complejas; solo propiedades, anotaciones y cálculos triviales de solo lectura.
- Toda entidad persistente debe estar registrada como `DbSet<T>` en `Template.Data/ApplicationDbContext` y configurada (relaciones, índices, restricciones) en `OnModelCreating` cuando no baste con convenciones o anotaciones.

## Naming y casing

- **Archivo y clase:** singular en PascalCase y ambos con el mismo nombre (`Recurso.cs` → `Recurso`).
- **Namespace:** file-scoped `Template.Model.Entities;`.
- **Propiedades:** PascalCase; auto-properties `{ get; set; }` salvo que se requiera otra cosa.
- **Claves foráneas:** `<Relacion>Id` (p. ej. `ClienteId`, `EmpresaId`).
- **Relaciones anidadas:** `<Relacion>` en PascalCase y nullable cuando sea opcional (`Cliente?`); colecciones inversas en plural (`Detalles`) inicializadas con `= [];`.
- **Booleanos:** nombres en positivo (`IsActive`, `Bonificado`), sin dobles negaciones.
- **Fechas:** `DateTime`/`DateTime?` en UTC para marcas de tiempo; fechas de auditoría `FechaAlta`, `FechaModificacion` si la entidad las maneja.
- **Identificadores:** `int`/`Guid` para entidades propias; `string` cuando herede de Identity. `Guid` con valor por defecto `Guid.NewGuid()` cuando la clave se genere en aplicación.
- **Constantes de dominio:** clase estática `internal`/`public static` con `public const string` y colección `All` en `IReadOnlyList<string>`; no son entidades de tabla.

## Imports y anotaciones por defecto

- **Orden de `using`:** `System.*` primero, luego `Microsoft.*`/terceros, luego `Template.*`.
- **Usings explícitos:** solo los necesarios; eliminar imports sin uso (no arrastrar `Linq`, `Text`, `Threading.Tasks` ni `Metadata.Internal` si no se usan).
- **Anotaciones de EF/validación:** `System.ComponentModel.DataAnnotations` (`[Required]`, `[MaxLength]`, `[StringLength]`, `[Range]`, `[Key]`) y `System.ComponentModel.DataAnnotations.Schema` (`[Table]`, `[Column]`, `[NotMapped]`) solo cuando aporten información real.
- **Proveedor:** PostgreSQL 16. No usar tipos de columna de SQL Server; si se necesita configuración específica, usar Fluent API en `ApplicationDbContext` con tipos de PostgreSQL.
- **Strings:** no nulos con valor por defecto `= string.Empty;`; usar `string?` solo cuando el campo sea realmente opcional.
- **Nulabilidad:** respetar `Nullable` habilitado; no usar `!` para ocultar propiedades no inicializadas.
- **Identity:** las entidades `User : IdentityUser` y `Role : IdentityRole` se mapean a `AspNetUsers` y `AspNetRoles` con `[Table(...)]`; no redefinir propiedades que ya aporta Identity.
- **Seguridad:** nunca almacenar contraseñas, tokens de recuperación en claro ni secretos; usar hashes o valores protegidos (p. ej. `ProtectedEmail`) cuando aplique.

## Regions

Usar regions solo para organizar entidades con varias secciones; en entidades pequeñas pueden omitirse. Cuando se usen, respetar este orden y nombres:

```csharp
#region Properties
// Campos persistidos: claves, textos, estados, fechas, importes.
#endregion

#region NotMappeds
// Solo si es necesaria: propiedades calculadas o transitorias con [NotMapped].
#endregion

#region Relationships
// Solo si es necesaria: navegaciones y colecciones inversas.
#endregion
```

- `#region Properties`: agrupa las columnas persistentes.
- `#region NotMappeds`: **solo existe si es necesaria**. Propiedades de solo lectura seguras ante nulos, sin acceso a base de datos ni servicios.
- `#region Relationships`: **solo existe si es necesaria**. Navegaciones del modelo y colecciones inversas; nunca incluir lógica de carga.
- No crear regions vacías; si no hay propiedades calculadas o relaciones, omitirlas.

## Patrones genéricos esperados

- **Constructor:** EF Core requiere un constructor sin parámetros; no añadir lógica de negocio en él. Inicializar strings y colecciones con valores por defecto (`string.Empty`, `= []`).
- **Identidad:** heredar de `IdentityUser`/`IdentityRole` solo cuando la entidad sea de Identity; el resto de entidades no heredan de Identity.
- **Propiedades calculadas:** usar `[NotMapped]` solo para valores derivados de propiedades existentes (p. ej. `FullName`); deben tolerar nulos y no lanzar excepciones.
- **Relaciones:** declarar FK explícita y navegación; configurar borrado, índices y nombres de columna en `ApplicationDbContext` o con anotaciones. No usar carga diferida ni atributos de serialización.
- **Herencia:** mantener la jerarquía simple; usar `sealed` para entidades hoja que no hereden ni requieran proxies de EF, y `class` normal cuando extiendan Identity o se espere herencia.
- **Migraciones:** tras crear o modificar una entidad ejecutar `dotnet ef migrations add <Nombre> --project Template.Data --startup-project Template.Api`; no editar migraciones a mano salvo corrección justificada.

## Esqueleto de referencia

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Template.Model.Entities;

[Table("Recursos")]
public sealed class Recurso
{
    #region Properties
    public int Id { get; set; }
    [MaxLength(250)]
    public string Nombre { get; set; } = string.Empty;
    public decimal Importe { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime FechaAlta { get; set; } = DateTime.UtcNow;
    public DateTime? FechaModificacion { get; set; }
    public int? ClienteId { get; set; }
    #endregion

    #region NotMappeds
    [NotMapped]
    public string NombreMostrado => Nombre.Trim();
    #endregion

    #region Relationships
    public Cliente? Cliente { get; set; }
    public ICollection<RecursoDetalle> Detalles { get; set; } = [];
    #endregion
}
```

## Lista de verificación antes de cerrar una entidad

- Archivo/clase singular en PascalCase y namespace file-scoped `Template.Model.Entities;`.
- `DbSet` registrado y configuración EF añadida cuando corresponda.
- Tipos PostgreSQL; sin tipos específicos de SQL Server.
- Strings y colecciones inicializados; nulabilidad correcta sin `!`.
- Sin lógica de negocio, servicios, secretos ni tokens en claro.
- Regions `NotMappeds` y `Relationships` solo si son necesarias.
- Compila sin warnings de nulabilidad.
