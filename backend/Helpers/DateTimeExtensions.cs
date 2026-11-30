namespace ConsultasPlan.Helpers;

public static class DateTimeExtensions
{
    // El evaluador puede compartir el mismo reloj para comprobar el año y la hora del turno.
    public static bool IsInCurrentYear(this DateTime fecha, DateTime? ahora = null)
    {
        return fecha.Year == (ahora ?? DateTime.Now).Year;
    }
}
