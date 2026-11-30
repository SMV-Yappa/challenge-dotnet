using System.Globalization;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using Microsoft.EntityFrameworkCore;

namespace ConsultasPlan.Services;

public sealed class CorreoMockService(AppDbContext db, TimeProvider reloj, EnlacesCancelacion enlaces, CorreoSalidaOpciones salida)
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");

    // La ventana del día siguiente deja margen para cancelar sin advertencia si el afiliado responde a tiempo.
    public async Task GenerarRecordatoriosAsync(CancellationToken cancellationToken = default)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(cancellationToken);
        var manana = reloj.GetLocalNow().Date.AddDays(1);
        var fin = manana.AddDays(1);
        var turnos = await ConDestinatario(db.Consultas.Where(c =>
                c.FechaHora >= manana && c.FechaHora < fin &&
                (c.Estado == EstadoConsulta.Pendiente || c.Estado == EstadoConsulta.Confirmado) &&
                !db.CorreosMock.Any(m => m.ConsultaId == c.Id && m.Tipo == CorreoMock.Recordatorio)))
            .ToListAsync(cancellationToken);

        foreach (var turno in turnos)
        {
            var cuerpo = $"Hola, {turno.NombreAfiliado}.\n\nTe recordamos que mañana tenés un turno.\n\n" +
                $"{Detalles(turno)}\n\nPodés cancelar desde el enlace antes de la hora del turno. " +
                "Si cancelás con menos de 24 horas de anticipación, se suma una advertencia. Tres advertencias bloquean nuevas reservas por un mes.";
            var enlace = enlaces.ParaTurno(turno.Id, turno.AfiliadoId, turno.FechaHora);
            Registrar(turno, CorreoMock.Recordatorio, "Recordatorio de turno para mañana", cuerpo, enlace);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
    }

    // Deja el aviso en el contexto del cambio de estado para que ambos datos se confirmen juntos.
    public async Task PrepararCancelacionAsync(Consulta consulta, bool desdeEnlace, bool advertenciaRegistrada,
        CancellationToken cancellationToken)
    {
        var turno = await ConDestinatario(db.Consultas.Where(c => c.Id == consulta.Id)).SingleOrDefaultAsync(cancellationToken);
        if (turno is null) return;

        // El aviso identifica el turno y solo agrega el texto que corresponde al motivo o a la advertencia registrada.
        var tipo = desdeEnlace || consulta.MotivoCancelacion == MotivoCancelacion.CancelaPaciente
            ? CorreoMock.CancelacionAfiliado
            : CorreoMock.CancelacionGeneral;
        var asunto = "Confirmación de cancelación del turno";
        var cuerpo = $"Hola, {turno.NombreAfiliado}.\n\nSu turno con {turno.Profesional} para el " +
            $"{Formatear(turno.FechaHora)} ha sido cancelado.\nEspecialidad: {turno.Especialidad}";

        if (consulta.MotivoCancelacion == MotivoCancelacion.CancelaMedico)
        {
            tipo = CorreoMock.CancelacionMedico;
            asunto = "Su profesional canceló el turno";
            cuerpo += "\n\nLa cancelación fue solicitada por el profesional. Le pedimos disculpas por las molestias ocasionadas.";
        }
        else if (advertenciaRegistrada)
        {
            asunto = "Cancelación del turno y advertencia";
            cuerpo += "\n\nLe notificamos que se registró una advertencia. Ante múltiples cancelaciones con menos de 24 horas de aviso, " +
                "se puede limitar la posibilidad de reservar nuevos turnos.";
        }

        Registrar(turno, tipo, asunto, cuerpo);
    }

    // En testing también se puede probar con afiliados sin correo porque se usa la casilla configurada.
    private IQueryable<DatosTurno> ConDestinatario(IQueryable<Consulta> consultas)
    {
        var redirige = salida.Modo == CorreoSalidaOpciones.Testing && salida.Habilitado;
        return consultas.Where(c => c.Afiliado != null && (redirige || c.Afiliado.Email.Trim() != ""))
        .Select(c => new DatosTurno(c.Id, c.Afiliado!.Id, c.Afiliado.Email, c.Afiliado.NombreCompleto,
            c.Profesional!.NombreCompleto, c.Profesional.Especialidad, c.FechaHora, c.Motivo));
    }

    // La consulta guarda solo el aviso. El proceso de entrega usa el modo registrado al generar cada correo.
    private void Registrar(DatosTurno turno, string tipo, string asunto, string cuerpo, string? enlace = null)
    {
        var enviar = salida.DestinoPara(turno.Email) != null;
        db.CorreosMock.Add(new CorreoMock
        {
            ConsultaId = turno.Id, Tipo = tipo, Destinatario = turno.Email, Asunto = asunto,
            Cuerpo = cuerpo, Enlace = enlace, FechaRegistroUtc = reloj.GetUtcNow().UtcDateTime,
            ModoEnvio = enviar ? salida.Modo : null, EstadoEnvio = enviar ? CorreoMock.Pendiente : CorreoMock.Simulado
        });
    }

    private static string Detalles(DatosTurno turno) =>
        $"Especialidad: {turno.Especialidad}\nProfesional: {turno.Profesional}\nFecha y hora: {Formatear(turno.FechaHora)}\n" +
        $"Motivo: {(string.IsNullOrWhiteSpace(turno.Motivo) ? "Sin especificar" : turno.Motivo)}";

    private static string Formatear(DateTime fecha) => fecha.ToString("dd/MM/yyyy 'a las' HH:mm", Cultura);

    private sealed record DatosTurno(int Id, int AfiliadoId, string Email, string NombreAfiliado,
        string Profesional, string Especialidad, DateTime FechaHora, string Motivo);
}
