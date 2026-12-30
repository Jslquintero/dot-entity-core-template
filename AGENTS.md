# AGENTS.md - Guía para agentes

Esta guía explica cómo trabajar en esta plantilla de API ASP.NET Core. Aplica a todo el repositorio.
Las reglas específicas de cada capa están en los `AGENTS.md` anidados; **son obligatorias** al crear o
modificar archivos en su carpeta.

## Estado real del proyecto

- **Framework:** .NET 10, ASP.NET Core con controladores.
- **Base de datos:** PostgreSQL 16 y EF Core con Identity. No usar tipos de columna de SQL Server.
- **Autenticación:** JWT de corta duración, roles de Identity y revocación mediante `SecurityStamp`.
- **Arquitectura:** controladores → interfaces de servicios → servicios/repositorios → EF Core.
- **Pruebas:** `Template.Api.Tests` con xUnit, pruebas unitarias y de integración con PostgreSQL real.
- **Mapeo:** AutoMapper registrado en `Template.Api/Program.cs` con el perfil
  `Template.Api/Utils/AutoMapping.cs` para entidades → ViewModels; los servicios pueden seguir usando
  proyecciones o mapeo explícito.
- **Secretos:** `.env` y `Template.Api/appsettings.Local.json` son locales, están ignorados por Git y no
  se incluyen en imágenes ni proyectos generados. Nunca commitear secretos.

Comandos de arranque local:

```bash
python3 scripts/setup-dev.py          # crea .env y appsettings.Local.json; no sobrescribe archivos existentes
docker compose up --build -d          # API, PostgreSQL y Mailpit con configuración de desarrollo
python3 scripts/test.py               # pruebas contra un PostgreSQL temporal en Docker
dotnet tool restore                   # restaura la herramienta EF local del repositorio
```

La guía funcional para personas está en `README.md`. Si el código y la documentación difieren, el código,
los DTOs y la configuración de arranque tienen prioridad; actualiza la documentación afectada.

## Documentos obligatorios por capa

Antes de tocar una capa, lee y aplica su documento:

| Capa o tarea | Documento |
| --- | --- |
| Entidades de persistencia e Identity | `Template.Model/Entities/AGENTS.md` |
| ViewModels, requests, responses y queries HTTP | `Template.Api/Models/AGENTS.md` |
| Contratos de servicios | `Template.Services/Interfaces/AGENTS.md` |
| Implementaciones de servicios, correo y configuración | `Template.Services/AGENTS.md` |
| Controladores y endpoints | `Template.Api/Controllers/AGENTS.md` |

Los DTOs compartidos entre servicios viven en `Template.Model/<Dominio>` (hoy `Template.Model/Accounts`).
Los modelos exclusivos de la capa HTTP viven en `Template.Api/Models`.

## Agregar un nuevo controlador o recurso

Sigue este orden. Para cada paso, usa el `AGENTS.md` de la carpeta indicada; no dupliques sus reglas aquí.

1. **Entidad** (`Template.Model/Entities/AGENTS.md`): crea o modifica la entidad en
   `Template.Model/Entities/`, con namespace `Template.Model.Entities`.
2. **DTOs de dominio** (`Template.Services/Interfaces/AGENTS.md` y
   `Template.Api/Models/AGENTS.md`): crea `<Recurso>ViewModel`, `<Recurso>SelectViewModel`,
   `<Recurso>Query` y `<Recurso>Request` en `Template.Model/<Dominio>` si los comparten servicios y API.
   Si el contrato es solo HTTP, usa `Template.Api/Models` y su guía. Reutiliza `PagedResult<T>`.
3. **Interfaz** (`Template.Services/Interfaces/AGENTS.md`): declara
   `IRecursoServices` en `Template.Services/Interfaces/` con CRUD estándar, métodos `Async`,
   `CancellationToken cancellationToken = default` y herencia de `IRepository<TEntity>` si corresponde.
4. **Servicio** (`Template.Services/AGENTS.md`): implementa la interfaz en `Template.Services/`, con
   lógica de negocio, validaciones, transacciones, mapeo de entidades a DTOs, errores mediante
   `AccountException` y logging estructurado sin datos sensibles.
5. **Controlador** (`Template.Api/Controllers/AGENTS.md`): crea
   `Template.Api/Controllers/<RecursoPlural>Controller.cs` con ruta `api/<recurso>`, atributos,
   `[ProducesResponseType]`, comentarios XML en español y CRUD completo: `ListAsync`, `SelectAsync`,
   `GetAsync`, `CreateAsync`, `UpdateAsync` y `DeleteAsync`, salvo controlador especializado justificado.
   El controlador solo orquesta: no accede a `DbContext` ni contiene reglas de negocio.
6. **Registro y persistencia:** registra la interfaz y el servicio como `scoped` en
   `Template.Api/Program.cs`; añade los mapeos de `AutoMapping` en `Template.Api/Utils/AutoMapping.cs`
   si el recurso expone ViewModels. Si hay entidad nueva, regístrala como `DbSet` en
   `Template.Data/ApplicationDbContext`, configura relaciones/índices en `OnModelCreating` y crea la
   migración correspondiente.
7. **Pruebas:** añade pruebas unitarias para reglas de negocio y, si aplica, pruebas de integración con
   PostgreSQL para endpoints, autorización y persistencia. Ejecuta build, pruebas y formato.

Checklist mínimo al cerrar:

- Archivo y clase siguen el naming del `AGENTS.md` de su carpeta.
- Sin lógica de negocio ni `DbContext` en controladores; sin referencias a `Template.Api` en servicios.
- Métodos asíncronos con `Async` y `CancellationToken` propagado; sin `.Result` ni `.Wait()`.
- Errores de negocio con `AccountException`/`AccountError`; el middleware produce `ProblemDetails`.
- Sin contraseñas, hashes, tokens ni secretos en respuestas o logs.
- Migración creada si cambió el modelo y pruebas actualizadas.

## Convenciones generales

- Nulabilidad habilitada; no ocultar problemas con `!` salvo casos ya usados en el código.
- Namespaces file-scoped en archivos nuevos; un espacio después de `using` y antes del namespace.
- Imports explícitos y ordenados: `System.*`, luego `Microsoft.*`/terceros, luego `Template.*`.
- Inyección de dependencias por constructor; registrar implementaciones en `Program.cs`.
- Usar `async`/`await` en toda la cadena; no `.Result` ni `.Wait()`.
- Código sin comentarios salvo XML de documentación pública solicitado por las guías de capa.
- Mensajes de usuario y documentación de API en español; nombres de código en inglés/PascalCase.
- No añadir paquetes sin comprobar los existentes ni usar paquetes eliminados de la plantilla
  (generación de PDF, SQL Server).

## Base de datos y EF Core

- `ApplicationDbContext` usa PostgreSQL y `IdentityDbContext<User, Role, string>`.
- Las cuentas, contraseñas, roles y sellos de seguridad se administran con `UserManager`, `RoleManager` y
  `SignInManager`, no con actualizaciones directas del repositorio genérico.
- El repositorio genérico guarda cambios al escribir y propaga errores de base de datos.
- Para varias escrituras relacionadas, abre una transacción explícita y confirma al final.
- Usa `AsNoTracking()` o `TableNoTracking` para lecturas, `Include` con criterio y paginación con
  `Skip`/`Take` (`PagedResult<T>`).
- En `Development` las migraciones se aplican al arrancar. Fuera de `Development`, las migraciones
  automáticas y el seed están deshabilitados por defecto; no asumas que se ejecutarán solos.
- Cambios de esquema requieren migración:
  `dotnet ef migrations add Nombre --project Template.Data --startup-project Template.Api`.
- La fábrica de tiempo de diseño no lee secretos locales; para EF usa
  `ConnectionStrings__DefaultConnection` en el entorno.

## Seguridad y API

- Swagger solo está disponible en `Development`.
- `[Authorize]` por defecto; `[AllowAnonymous]` solo en endpoints públicos justificados.
- Los roles base son `SysAdmin`, `Admin` y `User`; los endpoints administrativos actuales requieren
  `SysAdmin` (`[Authorize(Roles = SystemRoles.SysAdmin)]`).
- Aplicar rate limiting a login y operaciones de contraseña con las políticas existentes (`login`,
  `password`, `recovery`).
- Revocar sesiones actualizando el security stamp cuando cambien contraseña, roles o estado de la cuenta.
- No devolver contraseñas, hashes, tokens internos ni detalles técnicos de base de datos.
- No exponer `DbContext`, entidades EF ni `IQueryable` en contratos HTTP.
- Cambios en CORS, JWT, HTTPS, proxy o recuperación de contraseña deben documentarse en `README.md`.

## Comandos

```bash
dotnet build
dotnet format --verify-no-changes
dotnet test --filter 'Category!=Integration'
python3 scripts/test.py
dotnet list package --vulnerable --include-transitive

# Migraciones
dotnet ef migrations add Nombre --project Template.Data --startup-project Template.Api
dotnet ef migrations has-pending-model-changes --project Template.Data --startup-project Template.Api
dotnet ef database update --project Template.Data --startup-project Template.Api
```

`scripts/test.py` crea un contenedor PostgreSQL temporal, ejecuta las pruebas y lo elimina. Para
pruebas de integración directas con `dotnet test`, configura `TEST_POSTGRES_CONNECTION` con una cuenta con
permiso `CREATEDB`. Las pruebas de integración usan la categoría `Integration`; no las marques como
unitarias si requieren PostgreSQL.

## Pruebas

- Framework: xUnit. No añadir Moq ni otras librerías de mocking sin necesidad; seguir el patrón de los
  tests existentes.
- Nombres descriptivos tipo `Metodo_Escenario_ResultadoEsperado`.
- Las pruebas de integración deben cubrir autorización, validación, ausencia de secretos en respuestas y
  persistencia real cuando el cambio afecte esos comportamientos.
- Las pruebas de integración requieren PostgreSQL; no las ejecutes contra una base de datos existente.

## Revisión antes de entregar

- [ ] Se consultó y respetó el `AGENTS.md` de cada capa modificada.
- [ ] `dotnet build` compila sin warnings de nulabilidad.
- [ ] Pruebas unitarias y relevantes de integración pasan.
- [ ] `dotnet format --verify-no-changes` pasa.
- [ ] Sin secretos, contraseñas ni datos sensibles en código, logs o respuestas.
- [ ] Documentación (`README.md` o `AGENTS.md`) actualizada si cambió el comportamiento o las reglas.
- [ ] Migración creada si cambió el modelo de datos.
