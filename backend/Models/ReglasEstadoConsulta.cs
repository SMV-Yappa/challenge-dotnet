using ConsultasPlan.Helpers;

namespace ConsultasPlan.Models;

internal enum ResultadoTransicion
{
    Permitida,
    SinCambio,
    EstadoInvalido,
    Conflicto,
    FueraDePlazo
}

internal static class ReglasEstadoConsulta
{
    // Las 24 horas determinan si corresponde advertir al afiliado. El turno se puede cancelar hasta su comienzo.
    public static bool EsCancelacionTardia(DateTime fechaHora, DateTime ahora) =>
        fechaHora > ahora && fechaHora - ahora < TimeSpan.FromHours(24);

    // Un solo catálogo sirve para validar las operaciones y mostrar las opciones de cada estado en Vue.
    private static readonly IReadOnlyList<EstadoConsulta> DesdePendiente = Array.AsReadOnly(new[]
    {
        EstadoConsulta.Confirmado, EstadoConsulta.Cancelado, EstadoConsulta.Atendido, EstadoConsulta.Inasistencia
    });

    private static readonly IReadOnlyList<EstadoConsulta> DesdeConfirmado = Array.AsReadOnly(new[]
    {
        EstadoConsulta.Cancelado, EstadoConsulta.Atendido, EstadoConsulta.Inasistencia
    });

    public static IReadOnlyList<EstadoConsulta> DestinosDesde(EstadoConsulta origen) => origen switch
    {
        EstadoConsulta.Pendiente => DesdePendiente,
        EstadoConsulta.Confirmado => DesdeConfirmado,
        _ => Array.Empty<EstadoConsulta>()
    };

    public static (ResultadoTransicion Resultado, string? Mensaje) Evaluar(
        EstadoConsulta origen, EstadoConsulta? destino, DateTime fechaHora, DateTime ahora)
    {
        if (destino is not EstadoConsulta estado || !Enum.IsDefined(estado))
            return (ResultadoTransicion.EstadoInvalido, "Indicá un estado válido para la consulta.");

        // Una cancelación repetida debe confirmar el resultado anterior aunque después haya vencido el plazo.
        if (origen == EstadoConsulta.Cancelado && estado == EstadoConsulta.Cancelado)
            return (ResultadoTransicion.SinCambio, null);

        if (!DestinosDesde(origen).Contains(estado))
            return (ResultadoTransicion.Conflicto, $"No se puede cambiar la consulta de {origen} a {estado}.");

        // Se usa el mismo instante para todos los controles de fecha y se devuelve el motivo del rechazo.
        var mensaje = estado switch
        {
            EstadoConsulta.Confirmado when fechaHora <= ahora =>
                "Solo se puede confirmar una consulta antes de la hora del turno.",
            EstadoConsulta.Cancelado when fechaHora <= ahora =>
                "Solo se puede cancelar una consulta antes de la hora del turno.",
            EstadoConsulta.Atendido when !fechaHora.IsInCurrentYear(ahora) =>
                "Solo se pueden registrar atenciones de consultas del año en curso.",
            EstadoConsulta.Atendido when fechaHora > ahora =>
                "No se puede registrar una atención antes de la hora del turno.",
            EstadoConsulta.Inasistencia when fechaHora >= ahora =>
                "Solo se puede registrar una inasistencia después de la hora del turno.",
            _ => null
        };

        return mensaje is null ? (ResultadoTransicion.Permitida, null) : (ResultadoTransicion.FueraDePlazo, mensaje);
    }
}
