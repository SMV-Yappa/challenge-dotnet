namespace ConsultasPlan.Models;

internal static class AgendaConsultas
{
    // La consulta y el guardado comparten la jornada y la duración para ofrecer solo bloques válidos.
    public static readonly TimeOnly Apertura = new(9, 0);
    public static readonly TimeOnly Cierre = new(18, 0);
    public static readonly TimeSpan Duracion = TimeSpan.FromMinutes(30);

    // El almuerzo ocupa dos bloques completos y debe terminar dentro de la jornada.
    public static readonly TimeSpan DuracionAlmuerzo = Duracion * 2;

    public static bool EsInicioAlmuerzoValido(TimeOnly inicio) =>
        inicio >= Apertura && inicio <= Cierre.Add(-DuracionAlmuerzo) &&
        (inicio - Apertura).Ticks % Duracion.Ticks == 0;

    // La agenda y el alta comparten el intervalo para que el bloque siguiente al almuerzo quede libre.
    public static bool EsBloqueDeAlmuerzo(TimeOnly? inicioAlmuerzo, DateTime bloque) =>
        inicioAlmuerzo is TimeOnly inicio && TimeOnly.FromDateTime(bloque).IsBetween(inicio, inicio.Add(DuracionAlmuerzo));

    public static bool EsHabil(DateOnly fecha) => fecha.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    public static DateOnly LunesDe(DateOnly fecha) => fecha.AddDays(-(((int)fecha.DayOfWeek + 6) % 7));

    public static IEnumerable<DateTime> BloquesDe(DateOnly fecha)
    {
        var cantidad = (int)((Cierre - Apertura) / Duracion);
        return Enumerable.Range(0, cantidad).Select(i => fecha.ToDateTime(Apertura).AddTicks(i * Duracion.Ticks));
    }

    // Un turno histórico fuera de la grilla ocupa el bloque que contiene su hora de inicio.
    public static DateTime InicioDeBloque(DateTime fechaHora) => fechaHora.AddTicks(-(fechaHora.Ticks % Duracion.Ticks));

    public static bool EsInicioValido(DateTime fechaHora)
    {
        var hora = TimeOnly.FromDateTime(fechaHora);
        return EsHabil(DateOnly.FromDateTime(fechaHora)) && hora >= Apertura && hora < Cierre &&
            fechaHora == InicioDeBloque(fechaHora);
    }
}
