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
