# AGENTS.md — RestaurantPOS

Backend .NET 10 para pedidos y mesas de restaurante. Clean Architecture.

## Comandos

| Comando | Ejecuta |
|---|---|
| `dotnet build` | Compila la solución |
| `dotnet test` | Todas las pruebas |
| `dotnet run --project src/RestaurantPOS.Api` | API |
| `dotnet ef migrations add <Nombre> -p src/RestaurantPOS.Infrastructure -s src/RestaurantPOS.Api` | Nueva migración |
| `dotnet ef database update -p src/RestaurantPOS.Infrastructure -s src/RestaurantPOS.Api` | Aplica migraciones |

## Reglas

- Dependencias: `Api → Infrastructure → Application → Domain`. Domain sin referencias externas.
- Código en inglés; mensajes al usuario localizados (`es` default, `en`) con `.resx`.
- Secretos solo en user-secrets / variables de entorno. No versionar contraseñas.
- Trabajo por ramas `feat/*`; el usuario abre los PR. Cada rama con tests en verde.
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
