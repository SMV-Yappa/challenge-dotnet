using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace ConsultasPlan.Tests;

public sealed class AdvertenciasCancelacionTests : ApiTest
{
    // El 31 de enero comprueba un mes calendario incluso si el siguiente mes tiene menos días.
    private readonly RelojPrueba _reloj;

    public AdvertenciasCancelacionTests() : this(new RelojPrueba()) { }

    private AdvertenciasCancelacionTests(RelojPrueba reloj) : base(reloj) => _reloj = reloj;

    [Fact]
    public async Task La_tercera_advertencia_bloquea_hasta_el_mes_siguiente_y_luego_reinicia_el_ciclo()
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        var fechaBloqueo = _reloj.Ahora;
        for (var numero = 1; numero <= 4; numero++)
        {
            var turno = await InsertarConsultaExistenteAsync(afiliado.Id, profesional.Id, fechaBloqueo.DateTime.AddHours(numero));
            using var cancelacion = await CancelarAsync(turno.Id);
            Assert.Equal(HttpStatusCode.OK, cancelacion.StatusCode);
            using var repetida = await CancelarAsync(turno.Id);
            Assert.Equal(HttpStatusCode.OK, repetida.StatusCode);
            var actual = await GetAsync<Afiliado>($"/afiliados/{afiliado.Id}");
            Assert.Equal(numero, actual.AdvertenciasCancelacion);
            Assert.Equal(numero < 3 ? (DateTimeOffset?)null : fechaBloqueo.AddMonths(1), actual.BloqueadoHastaUtc);
            // Cada advertencia efectiva genera un solo correo para el turno aunque se repita la cancelación.
            var aviso = await CorreoDeCancelacionAsync(turno.Id);
            Assert.Equal(afiliado.Email, aviso.Destinatario);
            Assert.Contains("se registró una advertencia", aviso.Cuerpo);
        }

        using var bloqueado = await AgendarAsync(afiliado.Id, profesional.Id, PrimerBloqueHabilDesde(fechaBloqueo.Date.AddDays(2)));
        Assert.Equal(HttpStatusCode.BadRequest, bloqueado.StatusCode);
        var rechazo = await ReadAsync<JsonObject>(bloqueado);
        Assert.NotNull(rechazo["bloqueadoHastaUtc"]);

        _reloj.Ahora = fechaBloqueo.AddMonths(1);
        var restablecido = await GetAsync<Afiliado>($"/afiliados/{afiliado.Id}");
        Assert.Equal(0, restablecido.AdvertenciasCancelacion);
        Assert.Null(restablecido.BloqueadoHastaUtc);
        var fechaNueva = PrimerBloqueHabilDesde(_reloj.Ahora.Date.AddDays(2));
        using var permitida = await AgendarAsync(afiliado.Id, profesional.Id, fechaNueva);
        Assert.Equal(HttpStatusCode.Created, permitida.StatusCode);

        var turnoNuevo = await InsertarConsultaExistenteAsync(afiliado.Id, profesional.Id, _reloj.Ahora.DateTime.AddHours(1));
        using var nuevaCancelacion = await CancelarAsync(turnoNuevo.Id);
        Assert.Equal(HttpStatusCode.OK, nuevaCancelacion.StatusCode);
        Assert.Equal(1, (await GetAsync<Afiliado>($"/afiliados/{afiliado.Id}")).AdvertenciasCancelacion);
    }

    // Distingue el umbral exacto de 24 horas y los motivos que pueden sumar una advertencia.
    [Theory]
    [InlineData("CancelaPaciente", 23, 1)]
    [InlineData("CancelaPaciente", 24, 0)]
    [InlineData("CancelaPaciente", 25, 0)]
    [InlineData("CancelaMedico", 1, 0)]
    [InlineData("Otros", 1, 0)]
    public async Task Solo_la_cancelacion_tardia_atribuida_al_afiliado_suma(string motivo, int horas, int advertencias)
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        var turno = await InsertarConsultaExistenteAsync(afiliado.Id, profesional.Id, _reloj.Ahora.DateTime.AddHours(horas));
        using var cancelacion = await CancelarAsync(turno.Id, motivo);
        Assert.Equal(HttpStatusCode.OK, cancelacion.StatusCode);
        Assert.Equal(advertencias, (await GetAsync<Afiliado>($"/afiliados/{afiliado.Id}")).AdvertenciasCancelacion);
        // El mensaje incluye el turno y agrega únicamente la aclaración que corresponde.
        var aviso = await CorreoDeCancelacionAsync(turno.Id);
        Assert.Contains(profesional.NombreCompleto, aviso.Cuerpo);
        Assert.Contains($"{turno.FechaHora:HH:mm}", aviso.Cuerpo);
        Assert.Equal(advertencias == 1, aviso.Cuerpo.Contains("se registró una advertencia"));
        Assert.Equal(motivo == "CancelaMedico", aviso.Cuerpo.Contains("disculpas por las molestias"));
    }

    // En el enlace autenticado por token, «Otros» también es una cancelación del afiliado.
    [Fact]
    public async Task Enlace_tardio_informa_y_registra_la_advertencia_al_confirmar()
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        var turno = await InsertarConsultaExistenteAsync(afiliado.Id, profesional.Id, _reloj.Ahora.DateTime.AddHours(2));
        var enlace = Services.GetRequiredService<EnlacesCancelacion>().ParaTurno(turno.Id, afiliado.Id, turno.FechaHora);
        var token = Uri.UnescapeDataString(new Uri(enlace).Fragment.Split('/')[^1]);
        using var vista = await Client.PostAsJsonAsync("/consultas/cancelacion-publica/verificar", new { token });
        Assert.Equal(HttpStatusCode.OK, vista.StatusCode);
        Assert.True((await ReadAsync<JsonObject>(vista))["sumaAdvertencia"]!.GetValue<bool>());
        using var cancelacion = await Client.PostAsJsonAsync("/consultas/cancelacion-publica", new { token, motivoCancelacion = "Otros" });
        Assert.Equal(HttpStatusCode.OK, cancelacion.StatusCode);
        Assert.True((await ReadAsync<JsonObject>(cancelacion))["advertenciaRegistrada"]!.GetValue<bool>());
        Assert.Equal(1, (await GetAsync<Afiliado>($"/afiliados/{afiliado.Id}")).AdvertenciasCancelacion);
        Assert.Contains("se registró una advertencia", (await CorreoDeCancelacionAsync(turno.Id)).Cuerpo);
    }

    // Lee la notificación real de la base de prueba sin efectuar ninguna entrega por SMTP.
    private async Task<CorreoMock> CorreoDeCancelacionAsync(int consultaId)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.CorreosMock.AsNoTracking().SingleAsync(c => c.ConsultaId == consultaId);
    }

    private sealed class RelojPrueba : TimeProvider
    {
        public DateTimeOffset Ahora { get; set; } = new(DateTime.UtcNow.Year + 1, 1, 31, 10, 0, 0, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => Ahora;
    }
}
