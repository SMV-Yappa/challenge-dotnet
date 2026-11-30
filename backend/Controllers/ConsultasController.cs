using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Services;
using System.Globalization;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class ConsultasController : ControllerBase
{
    // Los límites se aplican a la misma especialidad y modalidad en todo el catálogo.
    private const string EspecialidadNutricion = "Nutrición";
    private const int CupoAnualNutricion = 6;
    // La agenda y el alta explican el mismo rechazo para que no haya mensajes contradictorios.
    private const string MensajeCupoMensual = "El afiliado ya tiene un turno presencial de Nutrición en el mes seleccionado.";
    private readonly AppDbContext _context;
    private readonly TimeProvider _reloj;
    private readonly CorreoMockService _correos;
    private readonly EnlacesCancelacion _enlaces;

    // Comparte el reloj y el registro local entre la cancelación desde el sistema y desde un correo.
    public ConsultasController(AppDbContext context, TimeProvider reloj, CorreoMockService correos, EnlacesCancelacion enlaces)
    {
        _context = context;
        _reloj = reloj;
        _correos = correos;
        _enlaces = enlaces;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var consultas = await _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .ToListAsync();
        return Ok(consultas);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var consulta = await _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (consulta == null) return NotFound();
        return Ok(consulta);
    }

    // Devuelve una semana laboral completa para comparar días y horarios sin consultar por cada bloque.
    [HttpGet("disponibilidad")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ObtenerDisponibilidad([FromQuery] int profesionalId, [FromQuery] DateOnly? semana,
        [FromQuery] int? afiliadoId, [FromQuery] ModalidadConsulta? modalidad)
    {
        // Carga el almuerzo y la especialidad juntos para calcular la disponibilidad con el catálogo vigente.
        var profesional = await ProfesionalParaAgendaAsync(profesionalId);
        if (profesional == null) return NotFound(new { mensaje = "Profesional no encontrado." });

        var ahora = _reloj.GetLocalNow().DateTime;
        var hoy = DateOnly.FromDateTime(ahora);
        var primeraSemana = AgendaConsultas.LunesDe(hoy);
        if (!AgendaConsultas.EsHabil(hoy)) primeraSemana = primeraSemana.AddDays(7);

        // Normaliza a lunes y omite semanas anteriores para que el calendario nunca ofrezca fechas pasadas.
        var lunes = semana is DateOnly fecha ? AgendaConsultas.LunesDe(fecha) : primeraSemana;
        if (lunes < primeraSemana) lunes = primeraSemana;

        var viernes = lunes.AddDays(4);
        var fechasOcupadas = await ConsultasQueOcupan(profesionalId, afiliadoId, lunes.ToDateTime(AgendaConsultas.Apertura),
                viernes.ToDateTime(AgendaConsultas.Cierre))
            .Select(c => new { c.FechaHora, c.ProfesionalId, c.AfiliadoId })
            .ToListAsync();

        // Distingue la ocupación del afiliado para explicar por qué un profesional libre no se puede elegir.
        var ocupadosProfesional = fechasOcupadas.Where(c => c.ProfesionalId == profesionalId)
            .Select(c => AgendaConsultas.InicioDeBloque(c.FechaHora)).ToHashSet();
        var ocupadosAfiliado = fechasOcupadas.Where(c => afiliadoId.HasValue && c.AfiliadoId == afiliadoId)
            .Select(c => AgendaConsultas.InicioDeBloque(c.FechaHora)).ToHashSet();
        // Consulta los meses completos: una semana puede cruzar de mes y el turno previo puede estar fuera de esa semana.
        var mesesSinCupo = new HashSet<(int Anio, int Mes)>();
        if (afiliadoId is int afiliado && modalidad == ModalidadConsulta.Presencial && profesional.Especialidad == EspecialidadNutricion)
        {
            var inicioMes = new DateTime(lunes.Year, lunes.Month, 1);
            var fechas = await TurnosNutricionPresencial(afiliado, inicioMes, FinDelMes(viernes.Year, viernes.Month))
                .Select(c => c.FechaHora).ToListAsync();
            mesesSinCupo = fechas.Select(fechaTurno => (fechaTurno.Year, fechaTurno.Month)).ToHashSet();
        }

        var dias = Enumerable.Range(0, 5).Select(lunes.AddDays).Where(dia => dia >= hoy).Select(dia =>
        {
            var sinCupo = mesesSinCupo.Contains((dia.Year, dia.Month));
            return new
            {
                fecha = dia,
                mensajeCupoMensual = sinCupo ? MensajeCupoMensual : null,
                bloques = AgendaConsultas.BloquesDe(dia).Select(inicio =>
                {
                    var ocupadoPorAfiliado = ocupadosAfiliado.Contains(inicio);
                    var ocupado = ocupadosProfesional.Contains(inicio) || ocupadoPorAfiliado;
                    // La etiqueta de almuerzo distingue una pausa recurrente de una consulta agendada.
                    var bloqueadoPorAlmuerzo = AgendaConsultas.EsBloqueDeAlmuerzo(profesional.InicioAlmuerzo, inicio);
                    return new
                    {
                        inicio,
                        hora = inicio.ToString("HH:mm", CultureInfo.InvariantCulture),
                        disponible = !sinCupo && inicio >= ahora && !ocupado && !bloqueadoPorAlmuerzo,
                        ocupado,
                        ocupadoPorAfiliado,
                        bloqueadoPorAlmuerzo
                    };
                }).ToArray()
            };
        }).ToArray();

        return Ok(new
        {
            // Confirma qué filtros se aplicaron para que Vue pueda detectar una API anterior.
            afiliadoId,
            modalidad,
            // Se publica la hora de la agenda para actualizar los bloques hoy sin depender del huso del navegador.
            horaActual = ahora.ToString("yyyy-MM-dd'T'HH:mm:ss.fff", CultureInfo.InvariantCulture),
            semanaAnterior = lunes > primeraSemana ? lunes.AddDays(-7) : (DateOnly?)null,
            semanaSiguiente = lunes.DayNumber <= DateOnly.MaxValue.DayNumber - 7
                ? lunes.AddDays(7)
                : (DateOnly?)null,
            dias
        });
    }

    [HttpPost]
    public async Task<IActionResult> CrearConsulta([FromBody] Consulta consulta)
    {
        // Reserva la escritura antes de leer el bloqueo para que un alta concurrente respete la tercera advertencia.
        await using var transaccion = await _context.Database.BeginTransactionAsync();
        var afiliado = await _context.Afiliados.FindAsync(consulta.AfiliadoId);
        if (afiliado == null)
            return NotFound(new { mensaje = "Afiliado no encontrado." });

        if (afiliado.Bloqueado)
            return BadRequest(new { mensaje = "El afiliado se encuentra bloqueado para agendar consultas." });

        var ahora = _reloj.GetLocalNow();
        if (ReglasBloqueoAfiliado.TieneBloqueoTemporal(afiliado, ahora))
        {
            var hasta = TimeZoneInfo.ConvertTime(afiliado.BloqueadoHastaUtc!.Value, _reloj.LocalTimeZone);
            return BadRequest(new
            {
                mensaje = $"El afiliado está bloqueado para agendar nuevos turnos hasta el {hasta:dd/MM/yyyy 'a las' HH:mm}.",
                bloqueadoHastaUtc = afiliado.BloqueadoHastaUtc
            });
        }
        ReglasBloqueoAfiliado.RestablecerVencido(afiliado, ahora);

        // Lee el almuerzo y la especialidad dentro de la transacción para validar ambos en el alta.
        var profesional = await ProfesionalParaAgendaAsync(consulta.ProfesionalId);
        if (profesional == null)
            return NotFound(new { mensaje = "Profesional no encontrado." });

        // Normaliza los clientes que envían UTC antes de aplicar la misma grilla local que muestra Vue.
        if (consulta.FechaHora.Kind == DateTimeKind.Utc)
            consulta.FechaHora = TimeZoneInfo.ConvertTimeFromUtc(consulta.FechaHora, _reloj.LocalTimeZone);

        // La API protege la grilla aunque se intente agendar sin usar el formulario.
        if (!AgendaConsultas.EsInicioValido(consulta.FechaHora))
            return BadRequest(new { mensaje = "Elegí un bloque de 30 minutos entre las 09:00 y las 18:00, de lunes a viernes." });

        if (consulta.FechaHora < ahora.DateTime)
            return BadRequest(new { mensaje = "El horario seleccionado ya pasó. Elegí otro bloque.", codigo = "bloque_no_disponible" });

        // El mismo código de ocupación hace que el formulario recargue si se configuró un almuerzo después de abrirlo.
        if (AgendaConsultas.EsBloqueDeAlmuerzo(profesional.InicioAlmuerzo, consulta.FechaHora))
            return BadRequest(new { mensaje = "El horario seleccionado coincide con el almuerzo del profesional.", codigo = "bloque_no_disponible" });

        var turnosDelBloque = await ConsultasQueOcupan(consulta.ProfesionalId, afiliado.Id, consulta.FechaHora,
                consulta.FechaHora.Add(AgendaConsultas.Duracion))
            .Select(c => new { c.ProfesionalId, c.AfiliadoId }).ToListAsync();
        if (turnosDelBloque.Any(c => c.ProfesionalId == consulta.ProfesionalId))
            return BadRequest(new { mensaje = "El profesional ya tiene una consulta en ese horario.", codigo = "bloque_no_disponible" });
        if (turnosDelBloque.Any(c => c.AfiliadoId == afiliado.Id))
            return BadRequest(new { mensaje = "El afiliado ya tiene una consulta en ese horario.", codigo = "bloque_no_disponible" });

        // Verifica ambos cupos dentro de la transacción para impedir que dos reservas consuman el último lugar.
        if (consulta.Modalidad == ModalidadConsulta.Presencial && profesional.Especialidad == EspecialidadNutricion)
        {
            if (await MotivoRechazoCupoNutricionAsync(afiliado.Id, consulta.FechaHora) is { } rechazo)
                return BadRequest(new { mensaje = rechazo.Mensaje, codigo = rechazo.Codigo });
        }

        consulta.FechaCreacion = DateTime.UtcNow;
        consulta.Estado = EstadoConsulta.Pendiente;
        // El alta no puede registrar un motivo reservado para una cancelación válida.
        consulta.MotivoCancelacion = null;
        _context.Consultas.Add(consulta);
        await _context.SaveChangesAsync();
        await transaccion.CommitAsync();
        return CreatedAtAction(nameof(GetById), new { id = consulta.Id }, consulta);
    }

    // Excluye las cancelaciones tanto de la ocupación como de los cupos de Nutrición.
    private IQueryable<Consulta> ConsultasNoCanceladas => _context.Consultas.Where(c => c.Estado != EstadoConsulta.Cancelado);

    // Los rangos incluyen el inicio y excluyen el final para que un turno no ocupe dos bloques contiguos.
    private IQueryable<Consulta> ConsultasQueOcupan(int profesionalId, int? afiliadoId, DateTime desde, DateTime hasta) =>
        ConsultasNoCanceladas.Where(c => (c.ProfesionalId == profesionalId || (afiliadoId.HasValue && c.AfiliadoId == afiliadoId)) &&
            c.FechaHora >= desde && c.FechaHora < hasta);

    // Lee la configuración del mismo profesional para que coincidan la agenda y el alta.
    private Task<Profesional?> ProfesionalParaAgendaAsync(int profesionalId) => _context.Profesionales
        .AsNoTracking().SingleOrDefaultAsync(p => p.Id == profesionalId);

    private IQueryable<Consulta> TurnosNutricionPresencial(int afiliadoId, DateTime desde, DateTime hasta) =>
        ConsultasNoCanceladas.Where(c => c.AfiliadoId == afiliadoId && c.FechaHora >= desde && c.FechaHora <= hasta &&
            c.Modalidad == ModalidadConsulta.Presencial && c.Profesional!.Especialidad == EspecialidadNutricion);

    private static DateTime FinDelMes(int anio, int mes) =>
        new DateTime(anio, mes, DateTime.DaysInMonth(anio, mes)).AddTicks(TimeSpan.TicksPerDay - 1);

    // El año se toma del turno solicitado, igual que el mes, para que los cupos no dependan de cuándo se agenda.
    private async Task<(string Mensaje, string Codigo)?> MotivoRechazoCupoNutricionAsync(int afiliadoId, DateTime fechaTurno)
    {
        var anio = fechaTurno.Year;
        var mes = fechaTurno.Month;
        var inicioAnio = new DateTime(anio, 1, 1);
        var inicioMes = new DateTime(anio, mes, 1);
        var finMes = FinDelMes(anio, mes);
        var turnosDelAnio = TurnosNutricionPresencial(afiliadoId, inicioAnio, FinDelMes(anio, 12));

        if (await turnosDelAnio.AnyAsync(c => c.FechaHora >= inicioMes && c.FechaHora <= finMes))
            return (MensajeCupoMensual, "cupo_mensual_nutricion");

        if (await turnosDelAnio.CountAsync() >= CupoAnualNutricion)
            return ($"El afiliado ya alcanzó el límite de {CupoAnualNutricion} turnos presenciales de Nutrición para el año {anio}.",
                "cupo_anual_nutricion");

        return null;
    }

    // La cancelación escribe el estado y recibe el motivo en el cuerpo de una solicitud POST.
    [HttpPost("{id}/cancelacion")]
    public Task<IActionResult> CancelarConsulta(int id, [FromBody] CancelarConsultaRequest request) =>
        CambiarEstado(id, EstadoConsulta.Cancelado, request.MotivoCancelacion);

    // El token se envía en el cuerpo y la vista recibe solo los datos necesarios de ese turno.
    [HttpPost("cancelacion-publica/verificar")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> VerificarEnlaceCancelacion([FromBody] CancelacionPublicaRequest request)
    {
        if (_enlaces.Leer(request.Token) is not { } datos) return EnlaceNoValido();
        var turno = await _context.Consultas.AsNoTracking()
            .Where(c => c.Id == datos.ConsultaId && c.AfiliadoId == datos.AfiliadoId)
            .Select(c => new { c.FechaHora, c.Estado, Profesional = c.Profesional!.NombreCompleto, c.Profesional.Especialidad })
            .SingleOrDefaultAsync();
        if (turno == null) return EnlaceNoValido();

        // Informa la advertencia antes de confirmar sin revelar datos del afiliado en la vista previa.
        var ahora = _reloj.GetLocalNow().DateTime;
        var (resultado, mensaje) = ReglasEstadoConsulta.Evaluar(turno.Estado, EstadoConsulta.Cancelado, turno.FechaHora, ahora);
        var puedeCancelar = resultado == ResultadoTransicion.Permitida;
        return Ok(new { turno.FechaHora, turno.Estado, turno.Profesional, turno.Especialidad,
            puedeCancelar, sumaAdvertencia = puedeCancelar && ReglasEstadoConsulta.EsCancelacionTardia(turno.FechaHora, ahora), mensaje });
    }

    // El enlace permite cancelar como afiliado, pero no registrar una cancelación en nombre del médico.
    [HttpPost("cancelacion-publica")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CancelarDesdeEnlace([FromBody] CancelacionPublicaRequest request)
    {
        if (_enlaces.Leer(request.Token) is not { } datos) return EnlaceNoValido();
        if (request.MotivoCancelacion is not (MotivoCancelacion.CancelaPaciente or MotivoCancelacion.Otros))
            return BadRequest(new { mensaje = "Elegí un motivo de cancelación válido." });

        return await CambiarEstado(datos.ConsultaId, EstadoConsulta.Cancelado, request.MotivoCancelacion, datos.AfiliadoId);
    }

    [HttpPost("{id}/inasistencia")]
    public Task<IActionResult> MarcarInasistencia(int id) => CambiarEstado(id, EstadoConsulta.Inasistencia);

    [HttpPost("{id}/atencion")]
    public Task<IActionResult> RegistrarAtencion(int id) => CambiarEstado(id, EstadoConsulta.Atendido);

    // El cambio genérico aplica el mismo requisito para que también registre el motivo al cancelar.
    [HttpPut("{id}/estado")]
    public Task<IActionResult> ActualizarEstado(int id, [FromBody] ActualizarEstadoRequest request) =>
        CambiarEstado(id, request.Estado, request.MotivoCancelacion);

    // El controlador traduce la decisión del dominio a HTTP y guarda solo una transición autorizada.
    private async Task<IActionResult> CambiarEstado(int id, EstadoConsulta? destino, MotivoCancelacion? motivo = null,
        int? afiliadoEnlace = null)
    {
        // Serializa las cancelaciones con el recordatorio y agrupa el aviso con el cambio de estado.
        var cancelacion = destino == EstadoConsulta.Cancelado;
        await using var transaccion = cancelacion ? await _context.Database.BeginTransactionAsync(HttpContext.RequestAborted) : null;
        var consulta = await _context.Consultas.FindAsync(id);
        var desdeEnlace = afiliadoEnlace.HasValue;
        if (desdeEnlace && consulta?.AfiliadoId != afiliadoEnlace) return EnlaceNoValido();
        if (consulta == null) return NotFound();

        var ahora = _reloj.GetLocalNow();
        var (resultado, mensaje) = ReglasEstadoConsulta.Evaluar(consulta.Estado, destino, consulta.FechaHora, ahora.DateTime);
        switch (resultado)
        {
            case ResultadoTransicion.SinCambio:
                return RespuestaCambio(consulta, desdeEnlace);
            case ResultadoTransicion.Conflicto:
                return Conflict(new { mensaje });
            case ResultadoTransicion.EstadoInvalido:
            case ResultadoTransicion.FueraDePlazo:
                return BadRequest(new { mensaje });
        }

        // Guarda la advertencia con la cancelación para que repetir la solicitud no vuelva a sumar.
        Afiliado? afiliadoAdvertido = null;
        if (destino == EstadoConsulta.Cancelado)
        {
            if (motivo is not MotivoCancelacion motivoElegido || !Enum.IsDefined(motivoElegido))
                return BadRequest(new { mensaje = "Elegí un motivo de cancelación válido." });

            consulta.MotivoCancelacion = motivoElegido;
            if ((desdeEnlace || motivoElegido == MotivoCancelacion.CancelaPaciente) && consulta.AfiliadoId is int afiliadoId &&
                ReglasEstadoConsulta.EsCancelacionTardia(consulta.FechaHora, ahora.DateTime))
            {
                afiliadoAdvertido = await _context.Afiliados.FindAsync(afiliadoId);
                if (afiliadoAdvertido != null)
                    ReglasBloqueoAfiliado.RegistrarAdvertencia(afiliadoAdvertido, ahora, _reloj.LocalTimeZone);
            }
            // El correo usa la advertencia registrada en esta operación para evitar avisos incorrectos o duplicados.
            await _correos.PrepararCancelacionAsync(consulta, desdeEnlace, afiliadoAdvertido != null, HttpContext.RequestAborted);
        }

        consulta.Estado = destino!.Value;
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Un reintento de cancelación puede haber alcanzado ya su objetivo en otra solicitud.
            var actual = await _context.Consultas.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
            if (actual == null) return NotFound();
            if (desdeEnlace && actual.AfiliadoId != afiliadoEnlace) return EnlaceNoValido();
            if (destino == EstadoConsulta.Cancelado && actual.Estado == destino) return RespuestaCambio(actual, desdeEnlace);
            return Conflict(new { mensaje = "La consulta cambió mientras guardabas. Actualizá el detalle y volvé a intentar." });
        }

        if (transaccion != null) await transaccion.CommitAsync(HttpContext.RequestAborted);
        return RespuestaCambio(consulta, desdeEnlace, afiliadoAdvertido);
    }

    // La página pública recibe el resultado del turno y sus consecuencias, sin la entidad del afiliado.
    private IActionResult RespuestaCambio(Consulta consulta, bool desdeEnlace, Afiliado? afiliadoAdvertido = null) =>
        desdeEnlace ? Ok(new
        {
            estado = consulta.Estado,
            advertenciaRegistrada = afiliadoAdvertido != null,
            bloqueadoHastaUtc = afiliadoAdvertido?.BloqueadoHastaUtc
        }) : Ok(consulta);

    private IActionResult EnlaceNoValido() => NotFound(new { mensaje = "El enlace de cancelación no es válido o venció." });
}

public class ActualizarEstadoRequest
{
    // Un DTO sin estado debe rechazarse en vez de tomar Pendiente como valor predeterminado.
    public EstadoConsulta? Estado { get; set; }

    // Permite conservar el motivo también si la cancelación llega por el cambio de estado genérico.
    public MotivoCancelacion? MotivoCancelacion { get; set; }
}

public class CancelarConsultaRequest
{
    // Null indica que todavía falta elegir una opción del catálogo.
    public MotivoCancelacion? MotivoCancelacion { get; set; }
}

public class CancelacionPublicaRequest : CancelarConsultaRequest
{
    // El turno y el afiliado se obtienen del token protegido, nunca de identificadores enviados por la página.
    public string? Token { get; set; }
}
