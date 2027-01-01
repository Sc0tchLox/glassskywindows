# Decisiones técnicas

- .NET 10 LTS y WPF: ventanas transparentes y sin borde más sencillas que en WinUI 3.
- WinForms solo para el icono de la bandeja (NotifyIcon).
- `GlassSky.Core` y `GlassSky.Data` no dependen de Windows y tienen pruebas.
- Ajustes en SQLite: `%LOCALAPPDATA%\GlassSky`. Registros con Serilog, 7 días.
- Arranque con Windows en la clave `Run` del usuario, sin permisos de administrador.
- Cada módulo implementa `IModule`; un fallo se registra y no detiene a los demás.
