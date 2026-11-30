namespace ConsultasPlan.Services;

public sealed class RecordatoriosTurnosWorker(IServiceScopeFactory scopes, ILogger<RecordatoriosTurnosWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Revisa al iniciar y cada minuto para continuar después de un reinicio sin esperar al día siguiente.
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var correos = scope.ServiceProvider.GetRequiredService<CorreoMockService>();
                await correos.GenerarRecordatoriosAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogError(error, "No se pudieron preparar los recordatorios simulados. Se volverá a intentar.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
