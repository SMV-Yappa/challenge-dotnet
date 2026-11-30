using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public sealed class TransicionesConsultaTests : ApiTest
{
    // Ambos caminos aceptan la cancelación tardía y cuentan una advertencia si el afiliado cancela.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancelacion_permite_un_turno_a_23_horas_y_media(bool viaCambioGenerico)
    {
        var consulta = await AgendarParaAsync(DateTime.Now.AddHours(23.5));
        var path = $"/consultas/{consulta.Id}";

        // Usa el mismo motivo en ambas rutas para verificar el efecto de la regla compartida.
        using var response = viaCambioGenerico
            ? await Client.PutAsJsonAsync($"{path}/estado", new { estado = "Cancelado", motivoCancelacion = "CancelaPaciente" })
            : await CancelarAsync(consulta.Id);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(EstadoConsulta.Cancelado, (await GetAsync<Consulta>(path)).Estado);
        var afiliado = await GetAsync<Afiliado>($"/afiliados/{consulta.AfiliadoId}");
        Assert.Equal(1, afiliado.AdvertenciasCancelacion);
    }

    // Las fechas opuestas al requisito comprueban que el PUT ya no permite omitir la validación.
    [Theory]
    [InlineData("Confirmado", -2)]
    [InlineData("Atendido", 2)]
    [InlineData("Inasistencia", 2)]
    public async Task Cambio_generico_respeta_la_fecha_del_turno(string estado, int horas)
    {
        var consulta = await AgendarParaAsync(DateTime.Now.AddHours(horas));
        var path = $"/consultas/{consulta.Id}";

        using var response = await Client.PutAsJsonAsync($"{path}/estado", new { estado });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(EstadoConsulta.Pendiente, (await GetAsync<Consulta>(path)).Estado);
    }

    // Un turno cancelado en el pasado comprueba que un reintento funcione aun con el plazo vencido.
    [Fact]
    public async Task Cancelar_de_nuevo_devuelve_el_estado_actual_y_reabrir_devuelve_conflicto()
    {
        var consultas = await GetAsync<List<Consulta>>("/consultas");
        var cancelada = consultas.First(consulta => consulta.Estado == EstadoConsulta.Cancelado && consulta.FechaHora < DateTime.Now);
        var path = $"/consultas/{cancelada.Id}";

        // Reintentar una cancelación histórica no le atribuye un motivo retroactivo.
        using var repetida = await CancelarAsync(cancelada.Id);
        Assert.Equal(HttpStatusCode.OK, repetida.StatusCode);
        Assert.Null((await ReadAsync<Consulta>(repetida)).MotivoCancelacion);
        using var reabrir = await Client.PutAsJsonAsync($"{path}/estado", new { estado = "Confirmado" });
        await AssertMensajeAsync(reabrir, HttpStatusCode.Conflict, "de Cancelado a Confirmado");
        Assert.Equal(EstadoConsulta.Cancelado, (await GetAsync<Consulta>(path)).Estado);
    }

    // Usa las acciones reales para comprobar que cancelar no sobrescriba los resultados registrados.
    [Theory]
    [InlineData("atencion", EstadoConsulta.Atendido)]
    [InlineData("inasistencia", EstadoConsulta.Inasistencia)]
    public async Task Cancelar_un_turno_con_resultado_devuelve_conflicto(string accion, EstadoConsulta estadoFinal)
    {
        var fechaHora = estadoFinal == EstadoConsulta.Atendido ? DateTime.Today : DateTime.Today.AddDays(-1);
        var consulta = await AgendarParaAsync(fechaHora);
        var path = $"/consultas/{consulta.Id}";
        using var resultado = await Client.PostAsync($"{path}/{accion}", null);
        Assert.Equal(HttpStatusCode.OK, resultado.StatusCode);

        // El motivo no habilita una cancelación desde otro estado final.
        using var cancelacion = await CancelarAsync(consulta.Id);
        await AssertMensajeAsync(cancelacion, HttpStatusCode.Conflict, $"de {estadoFinal} a Cancelado");
        Assert.Equal(estadoFinal, (await GetAsync<Consulta>(path)).Estado);
    }

    // Verifica el JSON que consume Vue y comprueba que la API también impida retroceder.
    [Fact]
    public async Task Confirmar_reduce_los_destinos_y_bloquea_volver_a_pendiente()
    {
        var consulta = await AgendarParaAsync(DateTime.Today.AddDays(3));
        var path = $"/consultas/{consulta.Id}";
        var pendiente = await GetAsync<JsonObject>(path);
        Assert.Equal(new[] { "Confirmado", "Cancelado", "Atendido", "Inasistencia" }, LeerDestinos(pendiente));

        using var confirmar = await Client.PutAsJsonAsync($"{path}/estado", new { estado = "Confirmado" });
        Assert.Equal(HttpStatusCode.OK, confirmar.StatusCode);
        var confirmada = await ReadAsync<JsonObject>(confirmar);
        Assert.Equal(new[] { "Cancelado", "Atendido", "Inasistencia" }, LeerDestinos(confirmada));

        using var retroceso = await Client.PutAsJsonAsync($"{path}/estado", new { estado = "Pendiente" });
        await AssertMensajeAsync(retroceso, HttpStatusCode.Conflict, "de Confirmado a Pendiente");
    }

    // Un número fuera del enum puede deserializarse, así que la API debe rechazarlo explícitamente.
    [Fact]
    public async Task Cambio_generico_rechaza_un_estado_ausente_o_numerico_desconocido()
    {
        var consulta = await AgendarParaAsync(DateTime.Today.AddDays(2));
        var path = $"/consultas/{consulta.Id}";
        using var ausente = await Client.PutAsJsonAsync($"{path}/estado", new { });
        using var invalido = await Client.PutAsJsonAsync($"{path}/estado", new { estado = 99 });
        await AssertMensajeAsync(ausente, HttpStatusCode.BadRequest, "estado válido");
        await AssertMensajeAsync(invalido, HttpStatusCode.BadRequest, "estado válido");
        Assert.Equal(EstadoConsulta.Pendiente, (await GetAsync<Consulta>(path)).Estado);
    }

    // Prepara turnos existentes incluso fuera de grilla para aislar las pruebas de las transiciones.
    private async Task<Consulta> AgendarParaAsync(DateTime fechaHora)
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        return await InsertarConsultaExistenteAsync(afiliado.Id, profesional.Id, fechaHora);
    }

    private static string[] LeerDestinos(JsonObject consulta) =>
        Assert.IsType<JsonArray>(consulta["estadosDisponibles"]).Select(nodo => nodo!.GetValue<string>()).ToArray();
}
