namespace ConsultasPlan.Services;

public sealed class EntregaCorreosWorker(IServiceScopeFactory scopes, ILogger<EntregaCorreosWorker> logger,
    CorreoSalidaOpciones opciones) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Sin SMTP o sin un destino de testing válido, la bandeja conserva el comportamiento simulado.
        if (!opciones.Habilitado) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        try
        {
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<EntregaCorreosService>().ProcesarAsync(stoppingToken);
                }
                catch (Exception error) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("No se pudo procesar la cola de correos. Tipo de error: {TipoError}.", error.GetType().Name);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Las entregas pendientes pueden continuar después de reiniciar el backend.
        }
    }
}
