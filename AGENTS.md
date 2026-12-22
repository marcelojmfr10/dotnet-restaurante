# AGENTS.md — RestaurantPOS

Pedidos y mesas de restaurante en .NET 10: API (Clean Architecture) y cliente Blazor WebAssembly.

## Comandos

| Comando | Ejecuta |
|---|---|
| `dotnet build` | Compila la solución |
| `dotnet test` | Todas las pruebas |
| `dotnet run --project src/RestaurantPOS.Api --launch-profile https` | API |
| `dotnet run --project src/RestaurantPOS.Web` | Cliente web |
| `dotnet ef migrations add <Nombre> -p src/RestaurantPOS.Infrastructure -s src/RestaurantPOS.Api` | Nueva migración |
| `dotnet ef database update -p src/RestaurantPOS.Infrastructure -s src/RestaurantPOS.Api` | Aplica migraciones |

## Reglas

- Dependencias: `Api → Infrastructure → Application → Domain`. Domain sin referencias externas. `Web → Application` (reutiliza DTOs, enums, `Roles`, validadores; no duplicar contratos).
- Código en inglés; mensajes al usuario localizados (`es` default, `en`) con `.resx`.
- Secretos solo en user-secrets / variables de entorno. No versionar contraseñas.
- Trabajo por ramas `feat/*` o `docs/*`; el usuario abre los PR. Cada rama con tests en verde.
- `TreatWarningsAsErrors` activo.
- Mensajes localizados: `src/RestaurantPOS.Application/Resources/Messages.resx` (en, neutral) y `Messages.es.resx`. Toda clave nueva va en ambos (hay test de paridad). Lanzar `NotFoundException/ConflictException/ForbiddenException` con la clave; `GlobalExceptionHandler` las convierte en ProblemDetails.
- Validación: `AbstractValidator<T>` en Application; `ValidationFilter` lo aplica a los argumentos de cada acción.
- Auth: Identity + JWT (`Infrastructure/Auth`, `Infrastructure/Identity`). Fallback policy exige autenticación; marcar `[AllowAnonymous]` solo lo público. Roles en `Application/Common/Security/Roles.cs`; usuario actual vía `ICurrentUser`.
- Pruebas de integración usan Testcontainers (Docker requerido). Entorno `Testing` no migra solo; usar `DbInitializer.InitializeAsync`.
- Reglas de negocio en el dominio lanzan `DomainException(messageKey, args)` (→ 409 localizado). Estado de mesa: `Table.Occupy()/Release()` los usan los pedidos; `ChangeStatusManually` es solo para reservar/liberar/fuera de servicio.
- Enums viajan como string en JSON (`JsonStringEnumConverter` global). En pruebas usar las mismas opciones.
- Menú: `GET /api/menu` devuelve la carta para pedidos (categorías activas + platos con `isAvailable`). Un plato referenciado por pedidos no se borra: se marca no disponible. El pedido debe validar `IsAvailable` y que la categoría esté activa.
- Pedidos: agregado `Order` en el dominio (abrir ocupa la mesa; cancelar la libera). Precios con IVA incluido; `Tax:Rate` (0.12) en appsettings. Total = suma de líneas activas; IVA = total·r/(1+r). Mesero solo modifica sus pedidos (Admin cualquiera). Cocina: `/api/kitchen/items` y PATCH de estado (InPreparation/Ready); mesero marca Served.
- Concurrencia optimista en `orders` con `xmin`; no agregar `AddColumn xmin` en migraciones (columna de sistema). Los Guid de `BaseEntity` son `ValueGeneratedNever` (asignados en el constructor).
- Pagos: `POST /api/orders/{id}/payments` (Admin/Cashier). Sin `amount` cobra todo el saldo; permite pagos parciales (dividir cuenta). La propina va aparte y no cuenta para el total. Al cubrir el total el pedido pasa a `Closed` y la mesa a `Available`. No se cobra con platos `Pending`; un pedido con pagos no se cancela. Sin reembolsos por ahora.
- Tiempo real: hub `/hubs/pos`; los servicios avisan con `IRealtimeNotifier` **después** de guardar. Los avisos no llevan datos (el cliente vuelve a pedirlos). Nombres en `Application/Common/Realtime/RealtimeEvents.cs`.
- Cliente: textos en `Web/Resources/UiText*.resx` (toda clave en ambos, hay test de paridad). Colores solo desde `Layout/AppTheme.cs` (naranja protagonista). Pantallas con datos vivos heredan `LiveComponent`. No reintentar POST. Pruebas bUnit heredan `PosTestContext`.
- Cliente: no poner `@using FluentValidation` en `_Imports.razor` (`Severity` choca con MudBlazor); inyectar `FluentValidation.IValidator<T>` con nombre completo. El trimming solo actúa al publicar: probar el build Release si cambian DTOs o validadores.

## Estado del proyecto

Fases 1 y 2 completas y fusionadas en `main` (PR #1–#14).
- Fase 1, backend: dominio + EF Core, localización es/en, auth JWT con roles, mesas y áreas, menú, pedidos con cocina y cobros.
- Fase 2, cliente Blazor WebAssembly: SignalR y CORS, sesión, mesas, pedidos, cocina, caja y administración.

### Decisiones de negocio ya tomadas
- IVA 12 % **incluido** en el precio (`Tax:Rate`). Total = suma de líneas; IVA = total·r/(1+r).
- Pagos parciales permitidos (dividir cuenta). La propina va aparte y no cuenta para el total.
- Cobran Admin y Cashier. Mesero modifica solo sus pedidos. Cocina avanza preparación; mesero marca `Served`.
- Cliente: Blazor WebAssembly standalone + MudBlazor; paleta con el naranja como protagonista. Se confirma antes de cobrar (no hay reembolsos).
- PostgreSQL: base `restaurant_pos` en el contenedor `teslodb`. Secretos solo en user-secrets (`ConnectionStrings:Default`, `Jwt:Key`, `Seed:*`).

### Pendiente / ideas (no hecho)
- Un usuario desactivado conserva su token hasta que expire (480 min); cortar al instante exige consultar la BD por request.
- La API no permite editar usuarios ni restablecer contraseñas.
- Reporte de ventas del día (total, IVA, propinas por método, pedidos cerrados).
- Reembolsos / anulación de pagos, cálculo de vuelto, comprobantes fiscales.
- Cliente MAUI (tablet del mesero); modo offline.
- Moneda: `$` con punto decimal por defecto (`Currency:Symbol` en `Web/wwwroot/appsettings.json`); falta confirmar la moneda real.
- El arranque con HTTPS (`dotnet dev-certs https --trust`) no se ha probado de punta a punta; la verificación fue por HTTP.

### Cómo trabajar
- Una rama `feat/*` o `docs/*` por cambio, con pruebas en verde (`dotnet build` y `dotnet test`; las de integración requieren Docker).
- No cambiar de rama mientras otra sesión está editando: los cambios sin commitear viajan a la otra rama.
