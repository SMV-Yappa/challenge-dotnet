using System.Net;
using System.Net.Http.Json;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public sealed class ConsultasTests : ApiTest
{
    [Fact]
    public async Task Alta_asigna_pendiente_y_lecturas_incluyen_afiliado_y_profesional()
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        // El alta se comprueba con un bloque que el profesional puede ofrecer.
        var fecha = PrimerBloqueHabilDesde(DateTime.Today.AddDays(2));
        var antesDelAlta = DateTime.UtcNow;
        using var response = await AgendarAsync(afiliado.Id, profesional.Id, fecha, "Virtual");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var creada = await ReadAsync<Consulta>(response);
        Assert.InRange(creada.FechaCreacion, antesDelAlta, DateTime.UtcNow);
        Assert.Equal(EstadoConsulta.Pendiente, creada.Estado);
        var location = response.Headers.Location;
        Assert.NotNull(location);
        Assert.Equal($"/consultas/{creada.Id}", new Uri(Client.BaseAddress!, location).AbsolutePath.ToLowerInvariant());
        var detalle = await GetAsync<Consulta>($"/consultas/{creada.Id}");
        var listado = await GetAsync<List<Consulta>>("/consultas");
        var resumida = Assert.Single(listado, consulta => consulta.Id == creada.Id);
        foreach (var consulta in new[] { detalle, resumida })
        {
            Assert.Equal(afiliado.NombreCompleto, consulta.Afiliado?.NombreCompleto);
            Assert.Equal(profesional.NombreCompleto, consulta.Profesional?.NombreCompleto);
            Assert.Equal(fecha, consulta.FechaHora);
            Assert.Equal(ModalidadConsulta.Virtual, consulta.Modalidad);
            Assert.Equal("Control de prueba", consulta.Motivo);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(int.MaxValue)]
    public async Task Alta_rechaza_afiliado_ausente_o_inexistente(int? afiliadoId)
    {
        var profesional = await ProfesionalClinicoAsync();
        using var response = await AgendarAsync(afiliadoId, profesional.Id, DateTime.Today.AddDays(2));
        await AssertMensajeAsync(response, HttpStatusCode.NotFound, "Afiliado no encontrado");
    }

    [Fact]
    public async Task Alta_rechaza_afiliado_bloqueado()
    {
        var afiliado = await CrearAfiliadoAsync(bloqueado: true);
        var profesional = await ProfesionalClinicoAsync();
        using var response = await AgendarAsync(afiliado.Id, profesional.Id, DateTime.Today.AddDays(2));
        await AssertMensajeAsync(response, HttpStatusCode.BadRequest, "afiliado se encuentra bloqueado");
    }

    [Fact]
    public async Task Alta_rechaza_profesional_inexistente()
    {
        var afiliado = await CrearAfiliadoAsync();
        using var response = await AgendarAsync(afiliado.Id, int.MaxValue, DateTime.Today.AddDays(2));
        await AssertMensajeAsync(response, HttpStatusCode.NotFound, "Profesional no encontrado");
    }

    [Fact]
    public async Task Alta_rechaza_el_mismo_horario_del_profesional_y_lo_libera_al_cancelar()
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        // Usa un bloque hábil y suficientemente lejano para comprobar que cancelar lo libera.
        var fecha = PrimerBloqueHabilDesde(DateTime.Today.AddDays(3));
        var consulta = await CrearConsultaAsync(afiliado.Id, profesional.Id, fecha);

        using var repetida = await AgendarAsync(afiliado.Id, profesional.Id, fecha);
        await AssertMensajeAsync(repetida, HttpStatusCode.BadRequest, "ya tiene una consulta en ese horario");

        // Usa un motivo válido para verificar la liberación del horario tras la cancelación.
        using var cancelacion = await CancelarAsync(consulta.Id);
        Assert.Equal(HttpStatusCode.OK, cancelacion.StatusCode);
        var cancelada = await GetAsync<Consulta>($"/consultas/{consulta.Id}");
        Assert.Equal(EstadoConsulta.Cancelado, cancelada.Estado);
        var nueva = await CrearConsultaAsync(afiliado.Id, profesional.Id, fecha);
        Assert.NotEqual(consulta.Id, nueva.Id);
    }

    [Fact]
    public async Task Cancelacion_rechaza_un_turno_que_ya_empezo_y_conserva_su_estado()
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        // Simula un turno pasado para comprobar que permitir cancelaciones tardías no permite cancelar el historial.
        var consulta = await InsertarConsultaExistenteAsync(afiliado.Id, profesional.Id, DateTime.Now.AddHours(-2));

        // El motivo válido permite comprobar que el rechazo se debe al inicio del turno.
        using var response = await CancelarAsync(consulta.Id);
        await AssertMensajeAsync(response, HttpStatusCode.BadRequest, "antes de la hora del turno");
        var detalle = await GetAsync<Consulta>($"/consultas/{consulta.Id}");
        Assert.Equal(EstadoConsulta.Pendiente, detalle.Estado);
    }

    [Theory]
    [InlineData(-1, HttpStatusCode.OK, EstadoConsulta.Inasistencia)]
    [InlineData(1, HttpStatusCode.BadRequest, EstadoConsulta.Pendiente)]
    public async Task Inasistencia_solo_se_registra_para_turnos_pasados(
        int dias, HttpStatusCode status, EstadoConsulta estado)
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        // Los turnos pasados se preparan directamente porque ya no se pueden dar de alta.
        var consulta = await InsertarConsultaExistenteAsync(afiliado.Id, profesional.Id, DateTime.Today.AddDays(dias));

        using var response = await Client.PostAsync($"/consultas/{consulta.Id}/inasistencia", null);
        Assert.Equal(status, response.StatusCode);
        var detalle = await GetAsync<Consulta>($"/consultas/{consulta.Id}");
        Assert.Equal(estado, detalle.Estado);
    }

    [Theory]
    [InlineData(0, HttpStatusCode.OK, EstadoConsulta.Atendido)]
    [InlineData(-1, HttpStatusCode.BadRequest, EstadoConsulta.Pendiente)]
    public async Task Atencion_valida_el_anio_del_turno(int diferenciaAnio, HttpStatusCode status, EstadoConsulta estado)
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        var fecha = new DateTime(DateTime.Now.Year + diferenciaAnio, 1, 1);
        // Un turno histórico permite probar el registro de atención sin depender del calendario de alta.
        var consulta = await InsertarConsultaExistenteAsync(afiliado.Id, profesional.Id, fecha);

        using var response = await Client.PostAsync($"/consultas/{consulta.Id}/atencion", null);
        Assert.Equal(status, response.StatusCode);
        var detalle = await GetAsync<Consulta>($"/consultas/{consulta.Id}");
        Assert.Equal(estado, detalle.Estado);
    }

    [Fact]
    public async Task Actualizacion_de_estado_persiste_la_confirmacion()
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        // Usa un turno hábil futuro para verificar la confirmación del estado.
        var consulta = await CrearConsultaAsync(afiliado.Id, profesional.Id, PrimerBloqueHabilDesde(DateTime.Today.AddDays(2)));

        using var response = await Client.PutAsJsonAsync($"/consultas/{consulta.Id}/estado", new { estado = "Confirmado" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detalle = await GetAsync<Consulta>($"/consultas/{consulta.Id}");
        Assert.Equal(EstadoConsulta.Confirmado, detalle.Estado);
    }

    [Fact]
    public async Task Api_rechaza_valores_de_texto_ajenos_a_modalidad_y_estado()
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        // Aísla el rechazo de los enums usando un horario de agenda válido.
        var fecha = PrimerBloqueHabilDesde(DateTime.Today.AddDays(2));
        var consulta = await CrearConsultaAsync(afiliado.Id, profesional.Id, fecha);

        using var alta = await AgendarAsync(afiliado.Id, profesional.Id, fecha.AddHours(1), "Descartada");
        using var estado = await Client.PutAsJsonAsync($"/consultas/{consulta.Id}/estado", new { estado = "Descartada" });
        Assert.Equal(HttpStatusCode.BadRequest, alta.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, estado.StatusCode);
        var detalle = await GetAsync<Consulta>($"/consultas/{consulta.Id}");
        Assert.Equal(EstadoConsulta.Pendiente, detalle.Estado);
    }

    [Fact]
    public async Task Lectura_y_acciones_devuelven_404_si_el_turno_no_existe()
    {
        const int id = int.MaxValue;
        using var lectura = await Client.GetAsync($"/consultas/{id}");
        // El POST con un motivo válido también mantiene el 404 para una consulta inexistente.
        using var cancelacion = await CancelarAsync(id);
        using var inasistencia = await Client.PostAsync($"/consultas/{id}/inasistencia", null);
        using var atencion = await Client.PostAsync($"/consultas/{id}/atencion", null);
        using var estado = await Client.PutAsJsonAsync($"/consultas/{id}/estado", new { estado = "Confirmado" });

        Assert.All(new[] { lectura, cancelacion, inasistencia, atencion, estado },
            response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
    }
}
