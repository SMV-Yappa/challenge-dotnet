using System.Net;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public sealed class CupoAnualTests : ApiTest
{
    // Reserva seis meses de un año futuro, prueba el rechazo específico y verifica que otro año tenga su propio cupo.
    [Fact]
    public async Task El_limite_rechaza_la_septima_del_mismo_anio_y_permite_reservar_en_el_siguiente()
    {
        var afiliado = await CrearAfiliadoAsync();
        var nutricionistas = await NutricionistasAsync();
        var primerTurno = new DateTime(DateTime.Today.Year + 1, 1, 3);
        var turnos = new List<Consulta>();
        for (var mes = 0; mes < 6; mes++)
        {
            turnos.Add(await CrearConsultaAsync(afiliado.Id, nutricionistas[0].Id,
                PrimerBloqueHabilDesde(primerTurno.AddMonths(mes))));
        }

        var fechaLibre = PrimerBloqueHabilDesde(primerTurno.AddMonths(6));
        using var septima = await AgendarAsync(afiliado.Id, nutricionistas[1].Id, fechaLibre);
        await AssertMensajeAsync(septima, HttpStatusCode.BadRequest, $"límite de 6 turnos presenciales de Nutrición para el año {primerTurno.Year}");

        using var otroAnio = await AgendarAsync(afiliado.Id, nutricionistas[1].Id, PrimerBloqueHabilDesde(primerTurno.AddYears(1)));
        Assert.Equal(HttpStatusCode.Created, otroAnio.StatusCode);

        // Cancelar uno de los seis turnos devuelve un lugar al mismo año.
        using var cancelada = await CancelarAsync(turnos[0].Id, "CancelaMedico");
        Assert.Equal(HttpStatusCode.OK, cancelada.StatusCode);
        using var reemplazo = await AgendarAsync(afiliado.Id, nutricionistas[1].Id, fechaLibre);
        Assert.Equal(HttpStatusCode.Created, reemplazo.StatusCode);
    }

    // El historial mixto deja un lugar: varios estados cuentan, mientras los turnos fuera de la política se excluyen.
    [Fact]
    public async Task El_cupo_anual_excluye_cancelados_virtuales_otras_especialidades_y_otro_anio()
    {
        var afiliado = await CrearAfiliadoAsync();
        var nutricionistas = await NutricionistasAsync();
        var clinico = await ProfesionalClinicoAsync();
        var inicio = new DateTime(DateTime.Today.Year + 1, 1, 3, 10, 0, 0);
        EstadoConsulta[] estados = [EstadoConsulta.Pendiente, EstadoConsulta.Confirmado, EstadoConsulta.Atendido,
            EstadoConsulta.Inasistencia, EstadoConsulta.Pendiente];
        for (var mes = 0; mes < estados.Length; mes++)
        {
            await InsertarConsultaExistenteAsync(afiliado.Id, nutricionistas[mes % 2].Id, inicio.AddMonths(mes), estados[mes]);
        }
        await InsertarConsultaExistenteAsync(afiliado.Id, nutricionistas[0].Id, inicio.AddMonths(5), EstadoConsulta.Cancelado);
        await InsertarConsultaExistenteAsync(afiliado.Id, nutricionistas[0].Id, inicio.AddMonths(6), modalidad: ModalidadConsulta.Virtual);
        await InsertarConsultaExistenteAsync(afiliado.Id, clinico.Id, inicio.AddMonths(7));
        await InsertarConsultaExistenteAsync(afiliado.Id, nutricionistas[0].Id, inicio.AddYears(-1));

        using var sexta = await AgendarAsync(afiliado.Id, nutricionistas[1].Id, PrimerBloqueHabilDesde(inicio.AddMonths(8)));
        Assert.Equal(HttpStatusCode.Created, sexta.StatusCode);
        using var septima = await AgendarAsync(afiliado.Id, nutricionistas[1].Id, PrimerBloqueHabilDesde(inicio.AddMonths(9)));
        await AssertMensajeAsync(septima, HttpStatusCode.BadRequest, "límite de 6 turnos presenciales de Nutrición");
    }

    // El cupo corresponde a la especialidad completa, por eso las pruebas alternan profesionales del catálogo real.
    private async Task<Profesional[]> NutricionistasAsync()
    {
        var profesionales = await GetAsync<List<Profesional>>("/profesionales");
        return profesionales.Where(profesional => profesional.Especialidad == "Nutrición").ToArray();
    }
}
