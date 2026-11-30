using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ConsultasPlan.Tests;

public sealed class CorreoMockTests : ApiTest
{
    // Repetir el proceso comprueba que cada turno de mañana se recuerde una vez y que el vínculo funcione.
    [Fact]
    public async Task Recordatorio_con_datos_del_turno_permite_cancelar_y_registra_la_confirmacion()
    {
        var (afiliado, consulta) = await AgendarTurnoAsync();
        var ignorado = await InsertarConsultaExistenteAsync(afiliado.Id, consulta.ProfesionalId,
            consulta.FechaHora.AddMinutes(30), EstadoConsulta.Cancelado);
        var otroDia = await InsertarConsultaExistenteAsync(afiliado.Id, consulta.ProfesionalId, consulta.FechaHora.AddDays(1));

        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var enlaces = scope.ServiceProvider.GetRequiredService<EnlacesCancelacion>();
        var fechaAnterior = consulta.FechaHora.Date.AddDays(-1).AddHours(1);
        // Mantiene los recordatorios de la prueba registrados con la configuración simulada del fixture.
        var salida = scope.ServiceProvider.GetRequiredService<CorreoSalidaOpciones>();
        var servicio = new CorreoMockService(db, new RelojFijo(fechaAnterior), enlaces, salida);
        await servicio.GenerarRecordatoriosAsync();
        await servicio.GenerarRecordatoriosAsync();
        var correo = Assert.Single(await CorreosAsync(consulta.Id));
        Assert.Equal(CorreoMock.Recordatorio, correo.Tipo);
        Assert.Equal(afiliado.Email, correo.Destinatario);
        Assert.Contains("Clínica Médica", correo.Cuerpo);
        Assert.Contains("Profesional:", correo.Cuerpo);
        Assert.Contains("Motivo: Control de prueba", correo.Cuerpo);
        Assert.Contains("10:00", correo.Cuerpo);
        Assert.Empty(await CorreosAsync(ignorado.Id));
        Assert.Empty(await CorreosAsync(otroDia.Id));

        Assert.NotNull(correo.Enlace);
        var token = Uri.UnescapeDataString(new Uri(correo.Enlace).Fragment.Split('/')[^1]);
        using var vista = await Client.PostAsJsonAsync("/consultas/cancelacion-publica/verificar", new { token });
        Assert.Equal(HttpStatusCode.OK, vista.StatusCode);
        var datos = await ReadAsync<JsonObject>(vista);
        Assert.True(datos["puedeCancelar"]!.GetValue<bool>());
        Assert.False(datos.ContainsKey("afiliado"));

        using var cancelacion = await Client.PostAsJsonAsync("/consultas/cancelacion-publica", new { token, motivoCancelacion = "Otros" });
        Assert.Equal(HttpStatusCode.OK, cancelacion.StatusCode);
        using var reintento = await Client.PostAsJsonAsync("/consultas/cancelacion-publica", new { token, motivoCancelacion = "Otros" });
        Assert.Equal(HttpStatusCode.OK, reintento.StatusCode);
        var confirmacion = Assert.Single(await CorreosAsync(consulta.Id), aviso => aviso.Tipo == CorreoMock.CancelacionAfiliado);
        // Una cancelación anticipada por enlace debe confirmar el turno sin anunciar una advertencia.
        Assert.Contains("ha sido cancelado", confirmacion.Cuerpo);
        Assert.DoesNotContain("advertencia", confirmacion.Cuerpo);
        Assert.Null(confirmacion.Enlace);
        Assert.Equal(EstadoConsulta.Cancelado, (await GetAsync<Consulta>($"/consultas/{consulta.Id}")).Estado);
    }

    // El motivo cargado por el operador elige la plantilla y un reintento no agrega otro aviso.
    [Theory]
    [InlineData("CancelaPaciente", CorreoMock.CancelacionAfiliado, false)]
    [InlineData("CancelaMedico", CorreoMock.CancelacionMedico, true)]
    [InlineData("Otros", CorreoMock.CancelacionGeneral, false)]
    public async Task Cancelacion_desde_el_sistema_registra_una_confirmacion_segun_el_motivo(string motivo, string tipo, bool disculpa)
    {
        var (afiliado, consulta) = await AgendarTurnoAsync();
        using var primera = await CancelarAsync(consulta.Id, motivo);
        using var segunda = await CancelarAsync(consulta.Id, motivo);
        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        var aviso = Assert.Single(await CorreosAsync(consulta.Id));
        Assert.Equal(tipo, aviso.Tipo);
        Assert.Equal(afiliado.Email, aviso.Destinatario);
        Assert.Contains("ha sido cancelado", aviso.Cuerpo);
        Assert.DoesNotContain("advertencia", aviso.Cuerpo);
        Assert.Equal(disculpa, aviso.Cuerpo.Contains("Le pedimos disculpas por las molestias ocasionadas."));
    }

    // El enlace solo autoriza al afiliado ligado al turno y sigue vigente hasta su vencimiento.
    [Fact]
    public async Task El_enlace_vencido_no_funciona_y_no_permite_cancelar_en_nombre_del_medico()
    {
        var (afiliado, consulta) = await AgendarTurnoAsync();
        var turnoCercano = await InsertarConsultaExistenteAsync(afiliado.Id, consulta.ProfesionalId, DateTime.Now.AddHours(4));
        var enlaces = Services.GetRequiredService<EnlacesCancelacion>();
        var token = new Uri(enlaces.ParaTurno(consulta.Id, afiliado.Id, consulta.FechaHora)).Fragment.Split('/')[^1];
        var vencido = new Uri(enlaces.ParaTurno(turnoCercano.Id, afiliado.Id, DateTime.Now.AddHours(-1))).Fragment.Split('/')[^1];
        var distintoAfiliado = new Uri(enlaces.ParaTurno(consulta.Id, afiliado.Id + 1, consulta.FechaHora)).Fragment.Split('/')[^1];
        using var enlaceAjeno = await Client.PostAsJsonAsync("/consultas/cancelacion-publica/verificar", new { token = distintoAfiliado });
        Assert.Equal(HttpStatusCode.NotFound, enlaceAjeno.StatusCode);
        using var enlaceInvalido = await Client.PostAsJsonAsync("/consultas/cancelacion-publica/verificar", new { token = "invalido" });
        Assert.Equal(HttpStatusCode.NotFound, enlaceInvalido.StatusCode);
        using var medico = await Client.PostAsJsonAsync("/consultas/cancelacion-publica", new { token, motivoCancelacion = "CancelaMedico" });
        Assert.Equal(HttpStatusCode.BadRequest, medico.StatusCode);
        using var tarde = await Client.PostAsJsonAsync("/consultas/cancelacion-publica", new { token = vencido, motivoCancelacion = "CancelaPaciente" });
        Assert.Equal(HttpStatusCode.NotFound, tarde.StatusCode);
        Assert.Empty(await CorreosAsync(consulta.Id));
        Assert.Empty(await CorreosAsync(turnoCercano.Id));
    }

    // Los escenarios usan un turno futuro y consultan la bandeja sin acceder a la base de trabajo.
    private async Task<(Afiliado, Consulta)> AgendarTurnoAsync()
    {
        var afiliado = await CrearAfiliadoAsync();
        var profesional = await ProfesionalClinicoAsync();
        var consulta = await CrearConsultaAsync(afiliado.Id, profesional.Id, PrimerBloqueHabilDesde(DateTime.Today.AddDays(3)));
        return (afiliado, consulta);
    }

    private async Task<List<CorreoMock>> CorreosAsync(int consultaId)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.CorreosMock.AsNoTracking().Where(c => c.ConsultaId == consultaId).ToListAsync();
    }

    private sealed class RelojFijo(DateTime horaLocal) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(horaLocal).ToUniversalTime();
    }
}
