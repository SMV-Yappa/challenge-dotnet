using System.Net;
using System.Net.Http.Json;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public sealed class MotivosCancelacionTests : ApiTest
{
    // Cada opción debe sobrevivir al guardado y el reintento debe conservar la elección original.
    [Theory]
    [InlineData(MotivoCancelacion.CancelaPaciente)]
    [InlineData(MotivoCancelacion.CancelaMedico)]
    [InlineData(MotivoCancelacion.Otros)]
    public async Task Cancelacion_persiste_el_motivo_y_no_lo_sobrescribe_en_un_reintento(MotivoCancelacion motivo)
    {
        var consulta = await AgendarTurnoCancelableAsync();
        using var cancelacion = await CancelarAsync(consulta.Id, motivo.ToString());
        Assert.Equal(HttpStatusCode.OK, cancelacion.StatusCode);
        Assert.Equal(motivo, (await ReadAsync<Consulta>(cancelacion)).MotivoCancelacion);

        var otroMotivo = motivo == MotivoCancelacion.Otros ? MotivoCancelacion.CancelaMedico : MotivoCancelacion.Otros;
        using var reintento = await CancelarAsync(consulta.Id, otroMotivo.ToString());
        Assert.Equal(HttpStatusCode.OK, reintento.StatusCode);
        var detalle = await GetAsync<Consulta>($"/consultas/{consulta.Id}");
        Assert.Equal(EstadoConsulta.Cancelado, detalle.Estado);
        Assert.Equal(motivo, detalle.MotivoCancelacion);
        Assert.Equal(consulta.Motivo, detalle.Motivo);
    }

    // Comprueba que la API rechace motivos omitidos o ajenos al catálogo antes de modificar el turno.
    [Theory]
    [InlineData(null)]
    [InlineData(99)]
    public async Task Rechaza_motivos_invalidos_y_conserva_el_turno(object? motivo)
    {
        var consulta = await AgendarTurnoCancelableAsync();
        using var cancelacion = await Client.PostAsJsonAsync($"/consultas/{consulta.Id}/cancelacion", new { motivoCancelacion = motivo });
        await AssertMensajeAsync(cancelacion, HttpStatusCode.BadRequest, "motivo de cancelación válido");

        var detalle = await GetAsync<Consulta>($"/consultas/{consulta.Id}");
        Assert.Equal(EstadoConsulta.Pendiente, detalle.Estado);
        Assert.Null(detalle.MotivoCancelacion);
    }

    // El PUT genérico debe aplicar el mismo requisito para que el historial siempre tenga el motivo.
    [Fact]
    public async Task Cambio_generico_tambien_exige_y_persiste_el_motivo_al_cancelar()
    {
        var consulta = await AgendarTurnoCancelableAsync();
        var ruta = $"/consultas/{consulta.Id}/estado";
        using var incompleto = await Client.PutAsJsonAsync(ruta, new { estado = "Cancelado" });
        await AssertMensajeAsync(incompleto, HttpStatusCode.BadRequest, "motivo de cancelación válido");
        using var completo = await Client.PutAsJsonAsync(ruta, new { estado = "Cancelado", motivoCancelacion = "Otros" });
        Assert.Equal(HttpStatusCode.OK, completo.StatusCode);

        var detalle = await GetAsync<Consulta>($"/consultas/{consulta.Id}");
        Assert.Equal(EstadoConsulta.Cancelado, detalle.Estado);
        Assert.Equal(MotivoCancelacion.Otros, detalle.MotivoCancelacion);
    }

    // La fecha dentro del plazo aísla las pruebas del motivo de la regla de anticipación.
    private async Task<Consulta> AgendarTurnoCancelableAsync()
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        return await CrearConsultaAsync(afiliado.Id, profesional.Id, PrimerBloqueHabilDesde(DateTime.Today.AddDays(3)));
    }
}
