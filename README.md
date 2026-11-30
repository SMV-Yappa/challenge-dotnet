# Consultas de Afiliados

Sistema de gestión de consultas médicas para los afiliados de un plan de salud. Permite registrar afiliados, asignar consultas con profesionales de distintas especialidades y hacer seguimiento del estado de cada consulta.

## Requisitos

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [Node.js 18+](https://nodejs.org/)

---

## Backend

Para trabajar con recarga automática en desarrollo, ejecutá lo siguiente desde la raíz del proyecto. Si ya está corriendo con `dotnet run`, detenelo una vez con `Ctrl+C` antes de iniciar este modo.

```powershell
cd backend
dotnet watch --non-interactive run
```

Al guardar un cambio compatible, .NET lo aplica al proceso en ejecución. Si el cambio requiere reiniciar el proceso, `dotnet watch` lo hace automáticamente. En la misma terminal, `Ctrl+R` fuerza la recompilación y el reinicio. [Documentación de `dotnet watch`](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-watch)

El servidor levanta en **http://localhost:5000**.

La base de datos SQLite (`consultas.db`) se crea automáticamente en la primera ejecución junto con los datos iniciales.

**Swagger:** http://localhost:5000/swagger

### Notificaciones por correo

Con el backend en modo desarrollo, abrí la [bandeja local de notificaciones](http://localhost:5000/notificaciones-mock) para consultar el estado y el destino de cada aviso. Los mensajes y sus enlaces quedan en SQLite. El backend revisa al iniciar y cada minuto los turnos del día siguiente y registra cada recordatorio una sola vez.

Usá `backend/.env` para activar SMTP. `backend/.env.example` incluye las variables sin credenciales. El archivo local `.env` está excluido de Git.

- `CORREO_MODO=testing` dirige todos los avisos nuevos a `CORREO_DESTINO_TESTING` y agrega `[TESTING]` al asunto.
- `CORREO_MODO=produccion` dirige los avisos nuevos al correo registrado de cada afiliado.
- Configurá `SMTP_HOST`, `SMTP_PORT`, `SMTP_SEGURIDAD` (`starttls` o `ssl`), `SMTP_REMITENTE` y, si el proveedor lo requiere, `SMTP_USUARIO` y `SMTP_PASSWORD`. Hasta que SMTP esté configurado, los avisos se mantienen en la bandeja como simulados.

Los avisos históricos simulados no se reenvían al activar SMTP. Los avisos pendientes conservan el modo con el que fueron encolados. Para que el cambio de `.env` se lea, reiniciá el backend con `Ctrl+R` si usás `dotnet watch`.

Los enlaces abren el frontend en `CORREO_URL_FRONTEND`, que por defecto es `http://localhost:5173`. Si los destinatarios van a abrirlos fuera del equipo de desarrollo, configurá una dirección accesible para el frontend y `VITE_API_URL` con la dirección accesible del backend. El afiliado puede cancelar antes de la hora del turno. Si cancela con menos de 24 horas de anticipación, suma una advertencia. Tres advertencias bloquean nuevas reservas durante un mes calendario.

---

## Frontend

```bash
cd frontend
npm install
npm run dev
```

El cliente levanta en **http://localhost:5173**.

---

## Estructura del proyecto

```
/
├── backend/     # API REST (.NET 8 · EF Core · SQLite)
└── frontend/    # SPA (Vue 3 · Vite)
```
