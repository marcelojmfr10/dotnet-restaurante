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

## Idioma

Código en inglés. Mensajes al usuario en `es` (default) o `en` vía header `Accept-Language`.
