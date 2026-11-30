using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConsultasPlan.Controllers;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

[assembly: WebApplicationFactoryContentRoot("ConsultasPlan", "../../../../../backend", "ConsultasPlan.csproj", "0")]

namespace ConsultasPlan.Tests;

public abstract class ApiTest : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiFactory _factory;
    protected HttpClient Client { get; }
    // Permite revisar los correos guardados en la base aislada de cada prueba.
    protected IServiceProvider Services => _factory.Services;

    // Las pruebas pueden fijar la hora de agenda para comprobar el mismo día con resultados reproducibles.
    protected ApiTest(TimeProvider? reloj = null)
    {
        _factory = new ApiFactory(reloj);
        Client = _factory.CreateClient();
    }

    protected async Task<T> GetAsync<T>(string path) where T : class
    {
        using var response = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync<T>(response);
    }

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response) where T : class
    {
        var body = await response.Content.ReadFromJsonAsync<T>(Json);
        Assert.NotNull(body);
        return body;
    }

    protected async Task<Afiliado> CrearAfiliadoAsync(bool bloqueado = false)
    {
        using var response = await Client.PostAsJsonAsync("/afiliados", new
        {
            nombreCompleto = "Afiliada de prueba",
            dni = "90909090",
            email = "afiliada@example.test",
            telefono = "1100000000",
            bloqueado,
            isActive = false
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<Afiliado>(response);
    }

    protected Task<HttpResponseMessage> AgendarAsync(int? afiliadoId, int profesionalId, DateTime fechaHora,
        string modalidad = "Presencial") => Client.PostAsJsonAsync("/consultas", new
    {
        afiliadoId,
        profesionalId,
        fechaHora,
        modalidad,
        motivo = "Control de prueba",
        estado = "Confirmado"
    });

    protected async Task<Consulta> CrearConsultaAsync(int afiliadoId, int profesionalId, DateTime fechaHora)
    {
        using var response = await AgendarAsync(afiliadoId, profesionalId, fechaHora);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<Consulta>(response);
    }

    // Genera un bloque futuro válido para pruebas cuyo objetivo no es comprobar la agenda.
    protected static DateTime PrimerBloqueHabilDesde(DateTime fecha)
    {
        var bloque = fecha.Date.AddHours(10);
        while (bloque.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) bloque = bloque.AddDays(1);
        return bloque;
    }

    // Prepara turnos existentes con el estado y la modalidad que requiere cada escenario.
    protected async Task<Consulta> InsertarConsultaExistenteAsync(int afiliadoId, int profesionalId, DateTime fechaHora,
        EstadoConsulta estado = EstadoConsulta.Pendiente, ModalidadConsulta modalidad = ModalidadConsulta.Presencial)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var consulta = new Consulta
        {
            AfiliadoId = afiliadoId,
            ProfesionalId = profesionalId,
            FechaHora = fechaHora,
            FechaCreacion = DateTime.UtcNow,
            Estado = estado,
            Modalidad = modalidad,
            Motivo = "Turno existente de prueba"
        };
        db.Consultas.Add(consulta);
        await db.SaveChangesAsync();
        return consulta;
    }

    // Las pruebas usan la misma ruta que el modal y envían un motivo válido por defecto.
    protected Task<HttpResponseMessage> CancelarAsync(int id, string motivo = "CancelaPaciente") =>
        Client.PostAsJsonAsync($"/consultas/{id}/cancelacion", new { motivoCancelacion = motivo });

    protected async Task<Profesional> ProfesionalClinicoAsync()
    {
        var profesionales = await GetAsync<List<Profesional>>("/profesionales");
        return Assert.Single(profesionales, profesional => profesional.Especialidad == "Clínica Médica");
    }

    protected static async Task AssertMensajeAsync(HttpResponseMessage response, HttpStatusCode status, string texto)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await ReadAsync<Dictionary<string, string>>(response);
        Assert.Contains(texto, body["mensaje"], StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose() => _factory.Dispose();

    // La fábrica localiza el punto de entrada en el ensamblado del controlador.
    private sealed class ApiFactory(TimeProvider? reloj) : WebApplicationFactory<ConsultasController>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureTestServices(services =>
            {
                // Las pruebas aíslan la cola de la configuración local y nunca inician entregas por SMTP.
                var workers = services.Where(item => item.ServiceType == typeof(IHostedService) &&
                    (item.ImplementationType == typeof(RecordatoriosTurnosWorker) || item.ImplementationType == typeof(EntregaCorreosWorker)))
                    .ToArray();
                foreach (var worker in workers) services.Remove(worker);
                services.Replace(ServiceDescriptor.Singleton(new CorreoSalidaOpciones(new ConfigurationBuilder().Build())));
                // Solo los escenarios que lo necesiten reemplazan el reloj de producción.
                if (reloj is not null) services.Replace(ServiceDescriptor.Singleton<TimeProvider>(reloj));
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.AddSingleton<DbConnection>(_ =>
                {
                    var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
                    connection.Open();
                    return connection;
                });
                services.AddDbContext<AppDbContext>((provider, options) =>
                    options.UseSqlite(provider.GetRequiredService<DbConnection>()));
            });
        }
    }
}
