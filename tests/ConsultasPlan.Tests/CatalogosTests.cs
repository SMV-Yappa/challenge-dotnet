using System.Text.Json.Nodes;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public sealed class CatalogosTests : ApiTest
{
    [Fact]
    public async Task Backend_publica_su_documento_de_Swagger()
    {
        var swagger = await GetAsync<JsonObject>("/swagger/v1/swagger.json");
        Assert.NotNull(swagger["paths"]);
    }

    [Fact]
    public async Task Catálogos_cargan_sedes_y_los_profesionales_incluyen_su_sede()
    {
        var sedes = await GetAsync<List<Sede>>("/sedes");
        var profesionales = await GetAsync<List<Profesional>>("/profesionales");

        Assert.NotEmpty(sedes);
        Assert.NotEmpty(profesionales);
        Assert.Contains(profesionales, profesional => profesional.Especialidad == "Nutrición");
        Assert.All(profesionales, profesional =>
        {
            var sede = Assert.Single(sedes, sede => sede.Id == profesional.SedeId);
            Assert.NotNull(profesional.Sede);
            Assert.Equal(sede.Id, profesional.Sede.Id);
            Assert.Equal(sede.Nombre, profesional.Sede.Nombre);
        });
    }
}
