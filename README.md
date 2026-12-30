# Plantilla de API con ASP.NET Core

Base para crear APIs con **.NET 10** y **PostgreSQL 16**. Incluye Entity Framework Core, Identity,
autenticación JWT, autorización por roles, recuperación de contraseña, Swagger, Serilog y health checks.

## Inicio rápido

Requisitos: Docker con Compose y Python 3. Para ejecutar la API con el SDK también necesitas .NET 10.

```bash
python3 scripts/setup-dev.py
docker compose up --build -d
```

| Servicio | URL |
| --- | --- |
| Swagger | http://localhost:5249/swagger |
| Estado de la API y la base de datos | http://localhost:5249/healthz |
| Correo de desarrollo (Mailpit) | http://localhost:8025 |

El administrador inicial es `admin@example.test`. Su contraseña aleatoria está en `.env`, en
`ADMIN_PASSWORD`. El script de configuración no sobrescribe archivos existentes: si ya existen `.env` o
`appsettings.Local.json`, no modifica nada.

Compose usa configuración de desarrollo: publica en localhost, aplica migraciones, crea el administrador
y envía los correos a Mailpit. Los datos persisten en el volumen `postgres_data`. Para detener los
servicios usa `docker compose down`; para borrar también la base de datos añade `-v`.

Si algún puerto está ocupado, cambia `POSTGRES_PORT` o `API_PORT` en `.env`.

## Ejecutar con el SDK

Después de ejecutar `scripts/setup-dev.py`:

```bash
docker compose up -d postgres mailpit
dotnet tool restore
dotnet restore
dotnet run --project Template.Api --launch-profile http
```

- API local: http://localhost:5250
- Con perfil `https`: https://localhost:7218 y http://localhost:5250
- Puede ejecutarse a la vez que la API de Compose (`http://localhost:5249`).

`appsettings.Local.json` solo se carga en `Development`. Este archivo y `.env` están excluidos de Git,
Docker y los proyectos generados. Las variables de entorno tienen prioridad sobre la configuración local.
Compose lee `.env`; `dotnet run` no lo carga automáticamente.

No uses el perfil `Container (Dockerfile)` del IDE para desarrollo: para Docker utiliza siempre Compose.

## Autenticación y usuarios

### Endpoints de sesión y perfil

| Endpoint | Acceso | Qué hace |
| --- | --- | --- |
| `POST /api/users/login` | Anónimo | Recibe correo y contraseña; devuelve JWT y perfil |
| `GET /api/users/me` | Usuario autenticado | Devuelve el perfil actual |
| `PUT /api/users/me` | Usuario autenticado | Actualiza nombre y apellido |
| `POST /api/users/logout` | Usuario autenticado | Revoca todas las sesiones actuales |

Ejemplo de inicio de sesión:

```json
{ "email": "admin@example.test", "password": "tu-contraseña-generada" }
```

La respuesta contiene `token`, `tokenExpirationDate` y `user`. Envía el token con
`Authorization: Bearer <token>` o usa el botón **Authorize** de Swagger.

### Administración de usuarios

Requieren el rol `SysAdmin`:

| Endpoint | Qué hace |
| --- | --- |
| `GET /api/users` | Lista paginada con búsqueda (`page`, `pageSize`, `search`) |
| `GET /api/users/select` | Lista ligera para selectores |
| `GET /api/users/{id}` | Obtiene un usuario |
| `POST /api/users` | Crea una cuenta |
| `PUT /api/users/{id}` | Actualiza nombre y apellido |
| `PUT /api/users/{id}/roles` | Reemplaza los roles del usuario |
| `PUT /api/users/{id}/status` | Activa o desactiva la cuenta |
| `POST /api/users/{id}/unlock` | Elimina el bloqueo por intentos fallidos |
| `POST /api/users/{id}/password-reset` | Solicita el correo de recuperación |
| `DELETE /api/users/{id}` | Elimina la cuenta |

Ejemplo para crear un usuario:

```json
{
  "email": "persona@example.com",
  "password": "Una-contraseña-unica-y-segura-A1!",
  "name": "Nombre",
  "lastName": "Apellido",
  "roles": ["User"]
}
```

`roles` es opcional; si se omite, la cuenta recibe el rol `User`.

### Reglas de seguridad

- Las contraseñas requieren al menos 12 caracteres, mayúscula, minúscula, dígito y carácter no alfanumérico.
- Cinco intentos fallidos bloquean la cuenta durante 15 minutos.
- El login está limitado a 10 solicitudes por minuto y dirección IP.
- Los JWT duran 15 minutos por defecto y validan emisor, audiencia, firma y expiración.
- Cada solicitud autenticada comprueba en PostgreSQL que el usuario siga activo y que su
  `SecurityStamp` sea el mismo. Cerrar sesión, cambiar la contraseña, cambiar roles o desactivar una
  cuenta invalida los tokens anteriores.
- Las respuestas nunca incluyen contraseñas ni hashes.

No se incluye registro público, refresh tokens ni inicio de sesión con doble factor. Las cuentas con
doble factor habilitado no pueden usar el login que solo acepta contraseña.

## Recuperación y cambio de contraseña

| Endpoint | Acceso | Qué hace |
| --- | --- | --- |
| `POST /api/passwords/forgot` | Anónimo | Solicita recuperación sin revelar si el correo existe |
| `POST /api/passwords/reset` | Anónimo | Restablece la contraseña con el token temporal |
| `POST /api/passwords/change` | Usuario autenticado | Cambia la contraseña verificando la actual |

En desarrollo, la recuperación está habilitada y los correos llegan a Mailpit (`http://localhost:8025`).
El enlace del correo usa `PasswordRecovery:ResetUrl` y el token `TokenLifetimeMinutes` (30 minutos por
defecto). Al restablecer o cambiar la contraseña se revocan todas las sesiones del usuario.

## Roles

Requieren el rol `SysAdmin`:

| Endpoint | Qué hace |
| --- | --- |
| `GET /api/roles` | Lista roles ordenados por nombre |
| `GET /api/roles/{id}` | Obtiene un rol |
| `POST /api/roles` | Crea un rol personalizado |
| `PUT /api/roles/{id}` | Renombra un rol personalizado |
| `DELETE /api/roles/{id}` | Elimina un rol personalizado |

Roles iniciales: `SysAdmin`, `Admin` y `User`. Los roles base no se pueden renombrar ni eliminar. Un rol
con usuarios asignados no se puede eliminar. El último `SysAdmin` activo no se puede eliminar, desactivar
ni perder ese rol. Renombrar un rol revoca las sesiones de sus miembros para actualizar sus permisos.

Al inicializar, se crea el administrador solo si su correo no existe; nunca restablece contraseñas ni
eleva permisos de cuentas existentes.

## Base de datos y migraciones

El contexto usa `IdentityDbContext<User, Role, string>` con la migración inicial incluida.

```bash
dotnet tool restore
dotnet ef migrations add TuCambio --project Template.Data --startup-project Template.Api
dotnet ef migrations has-pending-model-changes --project Template.Data --startup-project Template.Api
```

Para herramientas EF que se conectan a la base de datos, define
`ConnectionStrings__DefaultConnection` en el entorno:

```bash
dotnet ef database update --project Template.Data --startup-project Template.Api
dotnet ef migrations script --idempotent --project Template.Data --startup-project Template.Api --output migration.sql
```

En `Development` las migraciones se aplican al arrancar. Fuera de `Development`, la aplicación automática
y la carga inicial están deshabilitadas por defecto; aplica las migraciones revisadas en el despliegue.
Para crear el administrador en el primer despliegue, habilita `Seed__Enabled=true` y configura
`Seed__AdminEmail` y `Seed__AdminPassword`; después desactívalo.

## Pruebas y calidad

```bash
# Pruebas unitarias y de integración contra un PostgreSQL temporal en Docker
python3 scripts/test.py

# Solo pruebas unitarias, sin Docker ni PostgreSQL
dotnet test --filter 'Category!=Integration'

dotnet build
dotnet format --verify-no-changes
dotnet list package --vulnerable --include-transitive
```

Las pruebas de integración cubren migraciones, inicialización, login, bloqueo de cuentas, límites de
solicitudes, autorización por roles, usuarios, roles, recuperación y cambio de contraseña, revocación de
sesiones y errores de persistencia.

Para usar tu propio servidor de pruebas, define `TEST_POSTGRES_CONNECTION` con una cuenta que tenga
permiso `CREATEDB` y ejecuta `dotnet test`. Cada ejecución crea y elimina una base de datos única.

## Configuración y despliegue

Variables mínimas fuera de desarrollo:

| Variable | Uso |
| --- | --- |
| `ConnectionStrings__DefaultConnection` | Cadena de conexión a PostgreSQL |
| `Jwt__Key` | Clave aleatoria de al menos 32 bytes UTF-8 |
| `Jwt__Issuer`, `Jwt__Audience` | Identificadores de la API y sus clientes |
| `Cors__AllowedOrigins__0` | Origen permitido del frontend (índices siguientes para más orígenes) |

Notas de producción:

- Swagger solo se expone en `Development`.
- Configura HTTPS en la infraestructura. `HttpsRedirection:Enabled` está activo fuera de `Development`.
- Si hay proxy inverso, configura encabezados reenviados de proxies confiables y HTTPS en el proxy.
  Configura los proxies confiables antes de depender de los límites por IP.
- Para recuperación de contraseña, habilita `PasswordRecovery__Enabled=true`, configura
  `PasswordRecovery__ResetUrl` con una URL HTTPS confiable, `Email__*` con TLS y
  `DataProtection__KeysPath` persistente.
- Usa una cuenta de base de datos con permisos adecuados, respaldos y un procedimiento de restauración
  probado.
- Hangfire es opcional (`Hangfire__Enabled=true`) y solo se permite en `Development`. Usa memoria y un
  panel de acceso local; en producción requiere almacenamiento persistente y autorización.

El Dockerfile usa .NET 10 y ejecuta con un usuario sin privilegios de root. Compose está pensado para
desarrollo local, no es una configuración completa de producción.

## Crear un proyecto desde la plantilla

```bash
dotnet new install .
dotnet new repoapi -n MiEmpresaApi -o ../MiEmpresaApi
cd ../MiEmpresaApi
python3 scripts/setup-dev.py
docker compose up --build -d
```

El proyecto generado reemplaza `Template` en nombres de proyectos y espacios de nombres. Ejecuta
`scripts/setup-dev.py` en cada proyecto generado para crear credenciales independientes.

## Estructura

- `Template.Api`: controladores, middleware, configuración de arranque, JWT e inicialización.
- `Template.Data`: contexto EF para PostgreSQL, migraciones y repositorio genérico.
- `Template.Model`: entidades de Identity y DTOs de cuentas.
- `Template.Services`: servicios de negocio, correo, configuración y contratos.
- `Template.Common`: espacio para código compartido.
- `Template.Api.Tests`: pruebas unitarias y de integración con PostgreSQL.
- `Template.Web`: proyecto web opcional de ejemplo, aún sin frontend implementado.

Las guías para agentes y colaboradores están en `AGENTS.md` y en los `AGENTS.md` de cada carpeta de
arquitectura.
