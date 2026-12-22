# RestaurantPOS

Toma de pedidos y control de mesas de un restaurante: API y cliente web.

## Stack

- .NET 10, ASP.NET Core Web API (controllers)
- EF Core + PostgreSQL
- ASP.NET Core Identity + JWT
- Cliente: Blazor WebAssembly + MudBlazor + SignalR
- xUnit (bUnit para la interfaz)

## Estructura

| Proyecto | Responsabilidad |
|---|---|
| `src/RestaurantPOS.Domain` | Entidades, enums y reglas de negocio. Sin dependencias |
| `src/RestaurantPOS.Application` | Casos de uso, DTOs, validadores, interfaces |
| `src/RestaurantPOS.Infrastructure` | EF Core, Identity, JWT, migraciones |
| `src/RestaurantPOS.Api` | Controllers, middleware, localización, `Program.cs` |
| `src/RestaurantPOS.Web` | Cliente Blazor WebAssembly. Referencia solo `Application` |
| `tests/*` | Pruebas de dominio, aplicación e integración |

Dependencias: `Api → Infrastructure → Application → Domain` y `Web → Application`.

## Comandos

```bash
dotnet build
dotnet test
dotnet run --project src/RestaurantPOS.Api --launch-profile https   # API en https://localhost:7206
dotnet run --project src/RestaurantPOS.Web                           # web en https://localhost:7100
```

El cliente lee la URL de la API y el símbolo de moneda en `src/RestaurantPOS.Web/wwwroot/appsettings.json`. La primera vez, confiar el certificado de desarrollo: `dotnet dev-certs https --trust`.

## Pantallas

| Ruta | Roles | Qué hace |
|---|---|---|
| `/tables` | Admin, Waiter, Cashier | Mesas por área y estado; abrir o ver pedido; reservar, liberar, fuera de servicio |
| `/orders/{id}` | Admin, Waiter | Agregar y quitar platos, notas, enviar a cocina, servir, cancelar |
| `/kitchen` | Admin, Kitchen | Platos enviados, en preparación y listos, con tiempo de espera |
| `/kitchen/availability` | Admin, Kitchen | Marcar platos agotados |
| `/cashier` | Admin, Cashier | Cobro total o parcial, propina e historial de pagos |
| `/admin/menu`, `/admin/tables`, `/admin/users` | Admin | Carta, áreas y mesas, usuarios |

El mesero recibe un aviso cuando un plato suyo está listo. Interfaz en `es`/`en` (selector en la barra superior). La sesión dura lo que la pestaña.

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

`dotnet test`. Las del cliente usan bUnit, sin navegador. Las de integración levantan un PostgreSQL real con Testcontainers: requieren Docker en ejecución.

## Idioma

Código en inglés. Mensajes al usuario en `es` (default) o `en` vía header `Accept-Language`.

## Tiempo real y CORS

Hub SignalR en `/hubs/pos` (requiere JWT). Solo avisa (`OrderChanged`, `TablesChanged`, `MenuChanged`, `ItemReady`); los datos se piden por la API.

Orígenes web permitidos: `Cors:AllowedOrigins` (en producción, `Cors__AllowedOrigins__0`).

## Publicar el cliente web

`dotnet publish src/RestaurantPOS.Web -c Release` genera archivos estáticos (`wwwroot`). El servidor debe devolver `index.html` para las rutas que no son archivos (fallback SPA) y servir `.wasm` como `application/wasm`. Ajustar `appsettings.json` del cliente y `Cors__AllowedOrigins__0` en la API.
