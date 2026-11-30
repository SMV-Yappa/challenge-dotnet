using System.Net;
using System.Net.Http.Json;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public sealed class AfiliadosTests : ApiTest
{
    [Fact]
    public async Task Alta_aparece_en_listado_y_detalle_con_fecha_y_activo()
    {
        var antesDelAlta = DateTime.UtcNow;
        var afiliado = await CrearAfiliadoAsync();

        Assert.True(afiliado.isActive);
        Assert.InRange(afiliado.createdAt, antesDelAlta, DateTime.UtcNow);
        var listado = await GetAsync<List<Afiliado>>("/afiliados");
        Assert.Contains(listado, item => item.Id == afiliado.Id);
        var detalle = await GetAsync<Afiliado>($"/afiliados/{afiliado.Id}");
        Assert.Equal("Afiliada de prueba", detalle.NombreCompleto);
        Assert.Equal("90909090", detalle.DNI);
    }

    [Fact]
    public async Task Edicion_persiste_datos_de_contacto_y_nombre_completo()
    {
        var afiliado = await CrearAfiliadoAsync(bloqueado: true);
        var path = $"/afiliados/{afiliado.Id}";
        using var response = await Client.PutAsJsonAsync(path, new
        {
            nombreCompleto = "Nombre actualizado",
            dni = "91919191",
            email = "actualizado@example.test",
            telefono = "1100000001"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detalle = await GetAsync<Afiliado>(path);
        Assert.Equal("Nombre actualizado", detalle.NombreCompleto);
        Assert.Equal("91919191", detalle.DNI);
        Assert.Equal("actualizado@example.test", detalle.Email);
        Assert.Equal("1100000001", detalle.Telefono);
        Assert.True(detalle.Bloqueado);
    }

    [Fact]
    public async Task Baja_elimina_al_afiliado_y_conserva_su_consulta()
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        // Reserva un bloque válido para que esta prueba se concentre en la baja del afiliado.
        var consulta = await CrearConsultaAsync(afiliado.Id, profesional.Id, PrimerBloqueHabilDesde(DateTime.Today.AddDays(2)));

        using var baja = await Client.DeleteAsync($"/afiliados/{afiliado.Id}");
        Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        using var eliminado = await Client.GetAsync($"/afiliados/{afiliado.Id}");
        Assert.Equal(HttpStatusCode.NotFound, eliminado.StatusCode);
        var listado = await GetAsync<List<Afiliado>>("/afiliados");
        Assert.DoesNotContain(listado, item => item.Id == afiliado.Id);
        var conservada = await GetAsync<Consulta>($"/consultas/{consulta.Id}");
        Assert.Null(conservada.AfiliadoId);
        Assert.Null(conservada.Afiliado);
        Assert.Equal(profesional.Id, conservada.ProfesionalId);
    }

    [Fact]
    public async Task Lectura_edicion_y_baja_devuelven_404_ante_un_id_inexistente()
    {
        const string path = "/afiliados/2147483647";
        using var lectura = await Client.GetAsync(path);
        using var edicion = await Client.PutAsJsonAsync(path, new { nombreCompleto = "Otro nombre" });
        using var baja = await Client.DeleteAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, lectura.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, edicion.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, baja.StatusCode);
    }
}
