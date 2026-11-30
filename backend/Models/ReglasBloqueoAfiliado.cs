namespace ConsultasPlan.Models;

internal static class ReglasBloqueoAfiliado
{
    private const int AdvertenciasParaBloquear = 3;

    public static bool TieneBloqueoTemporal(Afiliado afiliado, DateTimeOffset ahora) =>
        afiliado.BloqueadoHastaUtc is { } hasta && ahora < hasta;

    // Al vencer la sanción empieza un nuevo ciclo de advertencias, aunque el afiliado no vuelva a agendar enseguida.
    public static void RestablecerVencido(Afiliado afiliado, DateTimeOffset ahora)
    {
        if (afiliado.BloqueadoHastaUtc is not { } hasta || ahora < hasta) return;
        afiliado.AdvertenciasCancelacion = 0;
        afiliado.BloqueadoHastaUtc = null;
    }

    // Registra una advertencia por cancelación efectiva y fija el vencimiento al alcanzar el umbral.
    public static void RegistrarAdvertencia(Afiliado afiliado, DateTimeOffset ahoraLocal, TimeZoneInfo zonaHoraria)
    {
        RestablecerVencido(afiliado, ahoraLocal);
        afiliado.AdvertenciasCancelacion++;
        if (afiliado.AdvertenciasCancelacion >= AdvertenciasParaBloquear && afiliado.BloqueadoHastaUtc == null)
        {
            var vencimientoLocal = ahoraLocal.DateTime.AddMonths(1);
            afiliado.BloqueadoHastaUtc = new DateTimeOffset(vencimientoLocal, zonaHoraria.GetUtcOffset(vencimientoLocal)).ToUniversalTime();
        }
    }
}
