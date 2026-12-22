# RestaurantPOS

Backend para toma de pedidos y control de mesas de un restaurante.

## Stack

- .NET 10, ASP.NET Core Web API (controllers)
- EF Core + PostgreSQL
- ASP.NET Core Identity + JWT
- xUnit

## Estructura

| Proyecto | Responsabilidad |
|---|---|
| `src/RestaurantPOS.Domain` | Entidades, enums y reglas de negocio. Sin dependencias |
| `src/RestaurantPOS.Application` | Casos de uso, DTOs, validadores, interfaces |
| `src/RestaurantPOS.Infrastructure` | EF Core, Identity, JWT, migraciones |
| `src/RestaurantPOS.Api` | Controllers, middleware, localización, `Program.cs` |
| `tests/*` | Pruebas de dominio, aplicación e integración |

Dependencias: `Api → Infrastructure → Application → Domain`.

## Comandos

```bash
dotnet build
dotnet test
dotnet run --project src/RestaurantPOS.Api
```

## Base de datos

PostgreSQL en el contenedor `teslodb`, base `restaurant_pos`. La contraseña va en user-secrets, no en el repo:

```bash
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=restaurant_pos;Username=postgres;Password=<password>" --project src/RestaurantPOS.Api
```

## Autenticación

JWT (Bearer) con ASP.NET Core Identity. Roles: `Admin`, `Waiter`, `Kitchen`, `Cashier`. Solo un `Admin` crea usuarios (`POST /api/users`). Todo endpoint exige token salvo `GET /api/health` y `POST /api/auth/login`.

Secretos requeridos en desarrollo (user-secrets, nunca en el repo):

```bash
dotnet user-secrets set "Jwt:Key" "<mínimo 32 caracteres aleatorios>" --project src/RestaurantPOS.Api
dotnet user-secrets set "Seed:AdminEmail" "admin@tudominio.com" --project src/RestaurantPOS.Api
dotnet user-secrets set "Seed:AdminPassword" "<mín. 8, mayúscula, minúscula y número>" --project src/RestaurantPOS.Api
```

En `Development` la API, al iniciar, aplica migraciones, crea los roles y el admin inicial (si no existe ningún Admin). En producción usar `dotnet ef database update` y variables de entorno (`Jwt__Key`, `Seed__AdminEmail`, `Seed__AdminPassword`).

Documentación interactiva (solo Development): `/scalar/v1`.

## Pruebas

`dotnet test`. Las de integración levantan un PostgreSQL real con Testcontainers: requieren Docker en ejecución.

## Idioma

Código en inglés. Mensajes al usuario en `es` (default) o `en` vía header `Accept-Language`.


## Tiempo real y CORS

Hub SignalR en `/hubs/pos` (requiere JWT). Solo avisa (`OrderChanged`, `TablesChanged`, `MenuChanged`, `ItemReady`); los datos se piden por la API.

Orígenes web permitidos: `Cors:AllowedOrigins` (en producción, `Cors__AllowedOrigins__0`).
