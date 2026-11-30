using ConsultasPlan.Data;
using ConsultasPlan.Models;
using Microsoft.EntityFrameworkCore;

namespace ConsultasPlan.Services;

public sealed class EntregaCorreosService(AppDbContext db, CorreoSalidaOpciones opciones, ITransporteCorreo transporte,
    TimeProvider reloj, ILogger<EntregaCorreosService> logger)
{
    public async Task ProcesarAsync(CancellationToken cancellationToken)
    {
        if (!opciones.Habilitado) return;

        // Solo se consumen mensajes del modo activo para impedir que una prueba pendiente llegue a un afiliado al cambiar de modo.
        var ahora = reloj.GetUtcNow().UtcDateTime;
        var pendientes = await db.CorreosMock.AsNoTracking()
            .Where(c => c.EstadoEnvio == CorreoMock.Pendiente && c.ModoEnvio == opciones.Modo &&
                (c.ReintentarDesdeUtc == null || c.ReintentarDesdeUtc <= ahora))
            .OrderBy(c => c.Id).Take(20).ToListAsync(cancellationToken);

        foreach (var correo in pendientes)
        {
            var fila = db.CorreosMock.Where(c => c.Id == correo.Id && c.EstadoEnvio == CorreoMock.Pendiente &&
                (c.ReintentarDesdeUtc == null || c.ReintentarDesdeUtc <= ahora));
            var destino = opciones.DestinoPara(correo.Destinatario);
            var fechaLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(correo.FechaRegistroUtc, DateTimeKind.Utc), reloj.LocalTimeZone);
            if (correo.Tipo == CorreoMock.Recordatorio && (fechaLocal.Date < reloj.GetLocalNow().Date ||
                !await db.Consultas.AnyAsync(c => c.Id == correo.ConsultaId &&
                    (c.Estado == EstadoConsulta.Pendiente || c.Estado == EstadoConsulta.Confirmado), cancellationToken)))
            {
                // Un recordatorio pierde vigencia si cambia el día o el turno deja de estar activo antes del envío.
                await fila.ExecuteUpdateAsync(s => s.SetProperty(c => c.EstadoEnvio, CorreoMock.Vencido), cancellationToken);
                continue;
            }
            if (destino == null)
            {
                await fila.ExecuteUpdateAsync(s => s.SetProperty(c => c.EstadoEnvio, CorreoMock.Error), cancellationToken);
                continue;
            }

            // Reclama el aviso en SQLite antes de abrir la conexión, sin mantener una transacción durante el envío.
            var reservado = await fila.ExecuteUpdateAsync(s => s.SetProperty(c => c.EstadoEnvio, CorreoMock.Enviando)
                .SetProperty(c => c.DestinatarioEnvio, destino)
                .SetProperty(c => c.IntentosEnvio, c => c.IntentosEnvio + 1), cancellationToken);
            if (reservado == 0) continue;

            var estadoFinal = CorreoMock.Enviado;
            DateTime? reintentar = null;
            try
            {
                await transporte.EnviarAsync(correo, destino, cancellationToken);
            }
            catch (ConexionCorreoNoDisponibleException) when (correo.IntentosEnvio < 2)
            {
                estadoFinal = CorreoMock.Pendiente;
                reintentar = reloj.GetUtcNow().UtcDateTime.AddMinutes(1);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Conserva Enviando si el proceso se detuvo y no pudo saber si SMTP aceptó el aviso.
                throw;
            }
            catch (Exception error)
            {
                estadoFinal = CorreoMock.Error;
                logger.LogWarning("No se pudo entregar el aviso {CorreoId}. Tipo de error: {TipoError}.", correo.Id, error.GetType().Name);
            }

            // Solo se reintentan errores previos a transmitir. Si SMTP pudo haberlo aceptado, no se reenvía automáticamente.
            var fechaEnvio = estadoFinal == CorreoMock.Enviado ? reloj.GetUtcNow().UtcDateTime : (DateTime?)null;
            await db.CorreosMock.Where(c => c.Id == correo.Id && c.EstadoEnvio == CorreoMock.Enviando)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.EstadoEnvio, estadoFinal)
                    .SetProperty(c => c.FechaEnvioUtc, fechaEnvio)
                    .SetProperty(c => c.ReintentarDesdeUtc, reintentar), cancellationToken);
        }
    }
}
