using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace ConsultasPlan.Tests;

public sealed class EntregaCorreosTests : ApiTest
{
    // El transporte falso registra la casilla efectiva para probar los tres tipos sin abrir una conexión SMTP.
    [Fact]
    public async Task Testing_redirige_todo_y_produccion_entrega_solo_a_sus_afiliados()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var transporte = new TransporteDePrueba();
        db.CorreosMock.AddRange(
            Aviso(1, CorreoMock.Recordatorio, "primero@example.test", CorreoSalidaOpciones.Testing),
            Aviso(2, CorreoMock.CancelacionAfiliado, "segundo@example.test", CorreoSalidaOpciones.Testing),
            Aviso(3, CorreoMock.CancelacionMedico, "tercero@example.test", CorreoSalidaOpciones.Testing),
            Aviso(4, CorreoMock.CancelacionMedico, "real@example.test", CorreoSalidaOpciones.Produccion),
            Aviso(5, CorreoMock.CancelacionAfiliado, "otro@example.test", CorreoSalidaOpciones.Testing),
            Aviso(6, CorreoMock.CancelacionAfiliado, "historico@example.test", null));
        await db.SaveChangesAsync();
        var enTesting = Configurar(CorreoSalidaOpciones.Testing, "pruebas@example.test");
        var enProduccion = Configurar(CorreoSalidaOpciones.Produccion);

        await ProcesarAsync(db, enProduccion, transporte);
        Assert.Equal("real@example.test", Assert.Single(transporte.Destinos));

        await ProcesarAsync(db, enTesting, transporte);
        await ProcesarAsync(db, enTesting, transporte);
        Assert.Equal(5, transporte.Destinos.Count);
        Assert.All(transporte.Destinos.Skip(1), destino => Assert.Equal("pruebas@example.test", destino));
        Assert.Equal(5, await db.CorreosMock.CountAsync(c => c.EstadoEnvio == CorreoMock.Enviado));
        Assert.Equal(1, await db.CorreosMock.CountAsync(c => c.EstadoEnvio == CorreoMock.Simulado));
    }

    // En testing sin casilla válida, el correo del afiliado nunca es un destino de respaldo.
    [Fact]
    public async Task Testing_sin_destino_valido_no_intenta_enviar()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var transporte = new TransporteDePrueba();
        db.CorreosMock.Add(Aviso(1, CorreoMock.CancelacionMedico, "afiliado@example.test", CorreoSalidaOpciones.Testing));
        await db.SaveChangesAsync();

        await ProcesarAsync(db, Configurar(CorreoSalidaOpciones.Testing, "no-es-un-correo"), transporte);

        Assert.Empty(transporte.Destinos);
        Assert.Equal(CorreoMock.Pendiente, (await db.CorreosMock.AsNoTracking().SingleAsync()).EstadoEnvio);
    }

    // Un rechazo cuando ya se intentó transmitir queda registrado y no programa otro envío automático.
    [Fact]
    public async Task Error_despues_de_iniciar_la_entrega_no_repite_el_envio()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var transporte = new TransporteDePrueba { Falla = new InvalidOperationException() };
        db.CorreosMock.Add(Aviso(1, CorreoMock.CancelacionMedico, "afiliado@example.test", CorreoSalidaOpciones.Testing));
        await db.SaveChangesAsync();
        var opciones = Configurar(CorreoSalidaOpciones.Testing, "pruebas@example.test");

        await ProcesarAsync(db, opciones, transporte);
        await ProcesarAsync(db, opciones, transporte);

        Assert.Single(transporte.Destinos);
        Assert.Equal(CorreoMock.Error, (await db.CorreosMock.AsNoTracking().SingleAsync()).EstadoEnvio);
    }

    // Los avisos de prueba usan datos ficticios y nunca invocan el transporte SMTP.
    private static CorreoMock Aviso(int consultaId, string tipo, string destinatario, string? modo) => new()
    {
        ConsultaId = consultaId, Tipo = tipo, Destinatario = destinatario, Asunto = "Aviso de prueba", Cuerpo = "Ejemplo",
        FechaRegistroUtc = DateTime.UtcNow, EstadoEnvio = modo == null ? CorreoMock.Simulado : CorreoMock.Pendiente, ModoEnvio = modo
    };

    private static CorreoSalidaOpciones Configurar(string modo, string? destino = null) => new(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["CORREO_MODO"] = modo, ["CORREO_DESTINO_TESTING"] = destino,
            ["SMTP_HOST"] = "smtp.example.test", ["SMTP_REMITENTE"] = "turnos@example.test"
        }).Build());

    private static Task ProcesarAsync(AppDbContext db, CorreoSalidaOpciones opciones, TransporteDePrueba transporte) =>
        new EntregaCorreosService(db, opciones, transporte, TimeProvider.System, NullLogger<EntregaCorreosService>.Instance)
            .ProcesarAsync(CancellationToken.None);

    private sealed class TransporteDePrueba : ITransporteCorreo
    {
        public List<string> Destinos { get; } = [];
        public Exception? Falla { get; init; }

        public Task EnviarAsync(CorreoMock correo, string destino, CancellationToken cancellationToken)
        {
            Destinos.Add(destino);
            return Falla == null ? Task.CompletedTask : Task.FromException(Falla);
        }
    }
}
