using System.Net;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public sealed class CupoMensualTests : ApiTest
{
    // Los turnos en distintos días y con distintos profesionales prueban el límite por afiliado y por mes.
    [Theory]
    [InlineData(EstadoConsulta.Pendiente)]
    [InlineData(EstadoConsulta.Confirmado)]
    [InlineData(EstadoConsulta.Atendido)]
    [InlineData(EstadoConsulta.Inasistencia)]
    public async Task Rechaza_otro_turno_presencial_de_nutricion_en_el_mismo_mes(EstadoConsulta estado)
    {
        var afiliado = await CrearAfiliadoAsync();
        var nutricionistas = await NutricionistasAsync();
        var inicioMes = new DateTime(DateTime.Today.Year + 1, 2, 1);
        await InsertarConsultaExistenteAsync(afiliado.Id, nutricionistas[0].Id, inicioMes.AddHours(10), estado);

        using var segundo = await AgendarAsync(afiliado.Id, nutricionistas[1].Id, PrimerBloqueHabilDesde(inicioMes.AddDays(8)));
        await AssertMensajeAsync(segundo, HttpStatusCode.BadRequest, "turno presencial de Nutrición en el mes seleccionado");
    }

    // Los registros con otra modalidad, especialidad o período no deben ocupar el cupo del mes elegido.
    [Fact]
    public async Task Admite_el_turno_cuando_el_historial_no_ocupa_el_cupo_mensual()
    {
        var afiliado = await CrearAfiliadoAsync();
        var nutricionistas = await NutricionistasAsync();
        var clinico = await ProfesionalClinicoAsync();
        var inicioMes = new DateTime(DateTime.Today.Year + 1, 2, 1);
        var fecha = inicioMes.AddHours(10);
        await InsertarConsultaExistenteAsync(afiliado.Id, nutricionistas[0].Id, fecha, EstadoConsulta.Cancelado);
        await InsertarConsultaExistenteAsync(afiliado.Id, nutricionistas[0].Id, fecha.AddDays(1), modalidad: ModalidadConsulta.Virtual);
        await InsertarConsultaExistenteAsync(afiliado.Id, clinico.Id, fecha.AddDays(2));
        await InsertarConsultaExistenteAsync(afiliado.Id, nutricionistas[0].Id, fecha.AddDays(-1));
        await InsertarConsultaExistenteAsync(afiliado.Id, nutricionistas[0].Id, fecha.AddYears(-1));

        using var turno = await AgendarAsync(afiliado.Id, nutricionistas[1].Id, PrimerBloqueHabilDesde(inicioMes.AddDays(8)));
        Assert.Equal(HttpStatusCode.Created, turno.StatusCode);
    }

    // Aunque el mes esté ocupado, otro afiliado y las consultas fuera de la política pueden agendar.
    [Fact]
    public async Task El_limite_no_bloquea_virtual_otra_especialidad_ni_otro_afiliado()
    {
        var afiliado = await CrearAfiliadoAsync();
        var otroAfiliado = await CrearAfiliadoAsync();
        var nutricionistas = await NutricionistasAsync();
        var clinico = await ProfesionalClinicoAsync();
        var inicioMes = new DateTime(DateTime.Today.Year + 1, 2, 1);
        await InsertarConsultaExistenteAsync(afiliado.Id, nutricionistas[0].Id, inicioMes.AddHours(10));
        var bloque = PrimerBloqueHabilDesde(inicioMes.AddDays(8));

        using var virtualDeNutricion = await AgendarAsync(afiliado.Id, nutricionistas[1].Id, bloque, "Virtual");
        using var otraEspecialidad = await AgendarAsync(afiliado.Id, clinico.Id, bloque.AddMinutes(30));
        using var otro = await AgendarAsync(otroAfiliado.Id, nutricionistas[1].Id, bloque.AddHours(1));
        Assert.Equal(HttpStatusCode.Created, virtualDeNutricion.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otraEspecialidad.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otro.StatusCode);
    }

    // Dos profesionales del catálogo permiten comprobar que el cupo no depende de quién dé la consulta.
    private async Task<Profesional[]> NutricionistasAsync()
    {
        var profesionales = await GetAsync<List<Profesional>>("/profesionales");
        return profesionales.Where(profesional => profesional.Especialidad == "Nutrición").ToArray();
    }
}
