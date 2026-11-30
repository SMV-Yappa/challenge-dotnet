using System.Net;
using System.Net.Http.Json;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public sealed class AgendaConsultasTests : ApiTest
{
    // Un lunes a media mañana permite verificar días hábiles, grilla y vencimiento con el mismo reloj.
    private static readonly DateTime Lunes = new(2030, 1, 7);

    public AgendaConsultasTests() : base(new RelojFijo(Lunes.AddHours(10).AddMinutes(15))) { }

    [Fact]
    public async Task Muestra_lunes_a_viernes_y_grisa_los_bloques_que_ya_pasaron()
    {
        var profesional = await ProfesionalSinTurnosInicialesAsync();
        var agenda = await GetAsync<SemanaAgenda>($"/consultas/disponibilidad?profesionalId={profesional.Id}&semana=2030-01-01");

        Assert.Equal(Enumerable.Range(0, 5).Select(dia => DateOnly.FromDateTime(Lunes.AddDays(dia))),
            agenda.Dias.Select(dia => dia.Fecha));
        Assert.Null(agenda.SemanaAnterior);
        Assert.Equal(DateOnly.FromDateTime(Lunes.AddDays(7)), agenda.SemanaSiguiente);
        var bloques = agenda.Dias[0].Bloques;
        Assert.Equal(18, bloques.Length);
        Assert.Equal("09:00", bloques[0].Hora);
        Assert.Equal("17:30", bloques[^1].Hora);
        Assert.All(bloques.Take(3), bloque => Assert.False(bloque.Disponible));
        Assert.True(bloques[3].Disponible);
    }

    // Un turno existente a mitad de bloque lo ocupa y una cancelación deja libre el bloque contiguo.
    [Fact]
    public async Task Solo_ocupan_bloques_los_turnos_vigentes_del_profesional()
    {
        var profesional = await ProfesionalSinTurnosInicialesAsync();
        var otros = await GetAsync<List<Profesional>>("/profesionales");
        var otroProfesional = otros.First(item => item.Id != profesional.Id);
        var afiliado = await CrearAfiliadoAsync();
        var baseHora = Lunes.AddDays(1).AddHours(9);
        await InsertarConsultaExistenteAsync(afiliado.Id, profesional.Id, baseHora.AddMinutes(10));
        await InsertarConsultaExistenteAsync(afiliado.Id, profesional.Id, baseHora.AddMinutes(30), EstadoConsulta.Cancelado);
        await InsertarConsultaExistenteAsync(afiliado.Id, otroProfesional.Id, baseHora.AddHours(1));

        var agenda = await GetAsync<SemanaAgenda>($"/consultas/disponibilidad?profesionalId={profesional.Id}");
        Assert.True(agenda.Dias[1].Bloques[0].Ocupado);
        Assert.False(agenda.Dias[1].Bloques[0].Disponible);
        Assert.True(agenda.Dias[1].Bloques[1].Disponible);
        Assert.True(agenda.Dias[1].Bloques[2].Disponible);

        using var ocupada = await AgendarAsync(afiliado.Id, profesional.Id, baseHora);
        await AssertMensajeAsync(ocupada, HttpStatusCode.BadRequest, "ya tiene una consulta en ese horario");
        using var libre = await AgendarAsync(afiliado.Id, profesional.Id, baseHora.AddMinutes(30));
        Assert.Equal(HttpStatusCode.Created, libre.StatusCode);
    }

    // Aísla la agenda del afiliado usando un profesional libre y registrando sus turnos con otro.
    [Fact]
    public async Task Agenda_y_alta_impiden_dos_turnos_simultaneos_del_mismo_afiliado()
    {
        var profesional = await ProfesionalSinTurnosInicialesAsync();
        var otroProfesional = await ProfesionalClinicoAsync();
        var afiliado = await CrearAfiliadoAsync();
        var baseHora = Lunes.AddDays(1).AddHours(9);
        await InsertarConsultaExistenteAsync(afiliado.Id, otroProfesional.Id, baseHora.AddMinutes(10),
            modalidad: ModalidadConsulta.Virtual);
        await InsertarConsultaExistenteAsync(afiliado.Id, otroProfesional.Id, baseHora.AddMinutes(30), EstadoConsulta.Cancelado);

        var url = $"/consultas/disponibilidad?profesionalId={profesional.Id}";
        var agendaSinAfiliado = await GetAsync<SemanaAgenda>(url);
        Assert.True(agendaSinAfiliado.Dias[1].Bloques[0].Disponible);
        var agenda = await GetAsync<SemanaAgenda>($"{url}&afiliadoId={afiliado.Id}");
        // Vue necesita confirmar que la API aplicó el filtro antes de permitir seleccionar un bloque.
        Assert.Null(agendaSinAfiliado.AfiliadoId);
        Assert.Equal(afiliado.Id, agenda.AfiliadoId);
        Assert.True(agenda.Dias[1].Bloques[0].OcupadoPorAfiliado);
        Assert.False(agenda.Dias[1].Bloques[0].Disponible);
        Assert.False(agenda.Dias[1].Bloques[1].OcupadoPorAfiliado);
        Assert.True(agenda.Dias[1].Bloques[1].Disponible);

        using var ocupada = await AgendarAsync(afiliado.Id, profesional.Id, baseHora);
        await AssertMensajeAsync(ocupada, HttpStatusCode.BadRequest, "El afiliado ya tiene una consulta en ese horario");
        using var libre = await AgendarAsync(afiliado.Id, profesional.Id, baseHora.AddMinutes(30));
        Assert.Equal(HttpStatusCode.Created, libre.StatusCode);
    }

    // Una semana entre dos meses comprueba que el cupo se aplique por día y se libere al cancelar el turno previo.
    [Fact]
    public async Task Agenda_marca_sin_cupo_solo_el_mes_con_nutricion_presencial_vigente()
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesionales = await GetAsync<List<Profesional>>("/profesionales");
        var nutricionistas = profesionales.Where(p => p.Especialidad == "Nutrición").ToArray();
        var turnoPrevio = await InsertarConsultaExistenteAsync(afiliado.Id, nutricionistas[0].Id,
            new DateTime(2030, 1, 15, 10, 0, 0));

        var url = $"/consultas/disponibilidad?profesionalId={nutricionistas[1].Id}&afiliadoId={afiliado.Id}&semana=2030-01-28";
        var presencial = await GetAsync<SemanaAgenda>($"{url}&modalidad=Presencial");
        Assert.Equal(ModalidadConsulta.Presencial, presencial.Modalidad);
        var enero = presencial.Dias.Where(dia => dia.Fecha.Month == 1).ToArray();
        Assert.NotEmpty(enero);
        Assert.All(enero, dia =>
        {
            Assert.NotNull(dia.MensajeCupoMensual);
            Assert.All(dia.Bloques, bloque => Assert.False(bloque.Disponible));
        });
        Assert.Null(Assert.Single(presencial.Dias, dia => dia.Fecha.Month == 2).MensajeCupoMensual);

        var virtualAgenda = await GetAsync<SemanaAgenda>($"{url}&modalidad=Virtual");
        Assert.All(virtualAgenda.Dias, dia => Assert.Null(dia.MensajeCupoMensual));
        using var cancelacion = await CancelarAsync(turnoPrevio.Id, "CancelaMedico");
        Assert.Equal(HttpStatusCode.OK, cancelacion.StatusCode);
        var liberada = await GetAsync<SemanaAgenda>($"{url}&modalidad=Presencial");
        Assert.All(liberada.Dias, dia => Assert.Null(dia.MensajeCupoMensual));
        Assert.Contains(liberada.Dias.First().Bloques, bloque => bloque.Disponible);
    }

    // Verifica que el almuerzo sea recurrente, afecte solo al profesional elegido y preserve los turnos previos.
    [Fact]
    public async Task Almuerzo_bloquea_dos_horarios_y_se_puede_quitar()
    {
        var profesional = await ProfesionalSinTurnosInicialesAsync();
        var otroProfesional = await ProfesionalClinicoAsync();
        var afiliado = await CrearAfiliadoAsync();
        var mediodia = Lunes.AddHours(12);
        var turnoPrevio = await InsertarConsultaExistenteAsync(afiliado.Id, profesional.Id, mediodia);
        var urlAlmuerzo = $"/profesionales/{profesional.Id}/almuerzo";
        var urlAgenda = $"/consultas/disponibilidad?profesionalId={profesional.Id}";

        using var configurado = await Client.PutAsJsonAsync(urlAlmuerzo, new { inicioAlmuerzo = new TimeOnly(12, 0) });
        Assert.Equal(HttpStatusCode.OK, configurado.StatusCode);
        var profesionales = await GetAsync<List<Profesional>>("/profesionales");
        Assert.Equal((TimeOnly?)new TimeOnly(12, 0), profesionales.Single(p => p.Id == profesional.Id).InicioAlmuerzo);
        var agenda = await GetAsync<SemanaAgenda>(urlAgenda);
        Assert.All(agenda.Dias, dia =>
        {
            Assert.Equal(new[] { "12:00", "12:30" }, dia.Bloques.Where(b => b.BloqueadoPorAlmuerzo).Select(b => b.Hora));
            Assert.All(dia.Bloques.Where(b => b.BloqueadoPorAlmuerzo), b => Assert.False(b.Disponible));
            Assert.True(dia.Bloques.Single(b => b.Hora == "13:00").Disponible);
        });
        var turno = await GetAsync<Consulta>($"/consultas/{turnoPrevio.Id}");
        Assert.Equal(mediodia, turno.FechaHora);
        Assert.Equal(EstadoConsulta.Pendiente, turno.Estado);

        var otraAgenda = await GetAsync<SemanaAgenda>($"/consultas/disponibilidad?profesionalId={otroProfesional.Id}");
        Assert.All(otraAgenda.Dias, dia => Assert.DoesNotContain(dia.Bloques, b => b.BloqueadoPorAlmuerzo));

        using var rechazado = await AgendarAsync(afiliado.Id, profesional.Id, mediodia.AddDays(1).AddMinutes(30));
        await AssertMensajeAsync(rechazado, HttpStatusCode.BadRequest, "almuerzo del profesional");

        using var quitado = await Client.PutAsJsonAsync(urlAlmuerzo, new { inicioAlmuerzo = (TimeOnly?)null });
        Assert.Equal(HttpStatusCode.OK, quitado.StatusCode);
        using var liberado = await AgendarAsync(afiliado.Id, profesional.Id, mediodia.AddDays(1).AddMinutes(30));
        Assert.Equal(HttpStatusCode.Created, liberado.StatusCode);
    }

    // La API rechaza el inicio fuera de grilla o cuando la hora completa de almuerzo excede la jornada.
    [Theory]
    [InlineData(8, 30)]
    [InlineData(12, 15)]
    [InlineData(17, 30)]
    public async Task No_guarda_un_inicio_de_almuerzo_invalido(int hora, int minutos)
    {
        var profesional = await ProfesionalSinTurnosInicialesAsync();
        using var respuesta = await Client.PutAsJsonAsync($"/profesionales/{profesional.Id}/almuerzo",
            new { inicioAlmuerzo = new TimeOnly(hora, minutos) });
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // Valida el POST por separado para que una solicitud directa no evite las restricciones de la agenda.
    [Theory]
    [InlineData(-3, 12, 0)]
    [InlineData(0, 10, 0)]
    [InlineData(1, 8, 30)]
    [InlineData(1, 9, 15)]
    [InlineData(1, 18, 0)]
    [InlineData(5, 12, 0)]
    [InlineData(6, 12, 0)]
    public async Task Alta_rechaza_bloques_vencidos_o_fuera_de_grilla(int dias, int hora, int minutos)
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalSinTurnosInicialesAsync();
        using var response = await AgendarAsync(afiliado.Id, profesional.Id, Lunes.AddDays(dias).AddHours(hora).AddMinutes(minutos));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // Pediatría no tiene citas en el seeder para que la hora real al cargar los datos no altere la prueba.
    private async Task<Profesional> ProfesionalSinTurnosInicialesAsync()
    {
        var profesionales = await GetAsync<List<Profesional>>("/profesionales");
        return Assert.Single(profesionales, profesional => profesional.Especialidad == "Pediatría");
    }

    // Incluye el afiliado y la modalidad para detectar respuestas que no aplicaron los filtros de Vue.
    public sealed record SemanaAgenda(DateOnly? SemanaAnterior, DateOnly? SemanaSiguiente, DiaAgenda[] Dias, int? AfiliadoId,
        ModalidadConsulta? Modalidad);
    public sealed record DiaAgenda(DateOnly Fecha, BloqueAgenda[] Bloques, string? MensajeCupoMensual);
    // Distingue los bloques de almuerzo de los que ya tienen una consulta.
    public sealed record BloqueAgenda(string Hora, bool Disponible, bool Ocupado, bool OcupadoPorAfiliado, bool BloqueadoPorAlmuerzo);

    private sealed class RelojFijo(DateTime fechaHora) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => new(fechaHora, TimeSpan.Zero);
    }
}
