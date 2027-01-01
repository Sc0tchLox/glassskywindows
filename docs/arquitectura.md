# Decisiones técnicas

- .NET 10 LTS y WPF: ventanas transparentes y sin borde más sencillas que en WinUI 3.
- WinForms solo para el icono de la bandeja (NotifyIcon).
- `GlassSky.Core` y `GlassSky.Data` no dependen de Windows y tienen pruebas.
- Ajustes en SQLite: `%LOCALAPPDATA%\GlassSky`. Registros con Serilog, 7 días.
- Arranque con Windows en la clave `Run` del usuario, sin permisos de administrador.
- Cada módulo implementa `IModule`; un fallo se registra y no detiene a los demás.

## Fase 3

- Fondo: ventana WPF tras los iconos (Progman en 24H2+, WorkerW antes). Es comportamiento no documentado de Explorer.
- El vídeo usa MediaElement en el mismo proceso, no un proceso aparte con libmpv como se planeó. Se revisará si el consumo o los códecs dan problemas.
- La barra de tareas se restaura al salir, en el siguiente arranque y mediante un proceso vigilante.
- El dock aparece en la pantalla principal; el fondo, en todas.
