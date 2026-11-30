using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace ConsultasPlan.Services;

public sealed class EnlacesCancelacion(IDataProtectionProvider proteccion, TimeProvider reloj, IConfiguration configuracion)
{
    // El vínculo autoriza una sola combinación de turno y afiliado, con un propósito y vencimiento propios.
    private readonly ITimeLimitedDataProtector _protector = proteccion.CreateProtector("Consultas.CancelacionAfiliado.v1")
        .ToTimeLimitedDataProtector();

    public string ParaTurno(int consultaId, int afiliadoId, DateTime fechaHora)
    {
        var horaLocal = DateTime.SpecifyKind(fechaHora, DateTimeKind.Unspecified);
        var vencimiento = new DateTimeOffset(horaLocal, reloj.LocalTimeZone.GetUtcOffset(horaLocal));
        var token = _protector.Protect(FormattableString.Invariant($"{consultaId}:{afiliadoId}"), vencimiento);
        // El destino real usa el frontend configurado en el entorno del backend.
        var baseUrl = configuracion["CORREO_URL_FRONTEND"] ?? configuracion["CorreoMock:UrlFrontend"] ?? "http://localhost:5173";
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https") ||
            !string.IsNullOrEmpty(url.Query) || !string.IsNullOrEmpty(url.Fragment))
            throw new InvalidOperationException("CORREO_URL_FRONTEND debe ser una URL HTTP o HTTPS sin consulta ni fragmento.");

        // El fragmento mantiene el token fuera de la URL de las solicitudes al servidor web.
        return $"{url.AbsoluteUri.TrimEnd('/')}/#/cancelar-turno/{Uri.EscapeDataString(token)}";
    }

    public (int ConsultaId, int AfiliadoId)? Leer(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 512) return null;
        try
        {
            var datos = _protector.Unprotect(token, out _).Split(':');
            if (datos.Length == 2 &&
                int.TryParse(datos[0], NumberStyles.None, CultureInfo.InvariantCulture, out var consultaId) &&
                int.TryParse(datos[1], NumberStyles.None, CultureInfo.InvariantCulture, out var afiliadoId))
                return (consultaId, afiliadoId);
        }
        catch (Exception error) when (error is CryptographicException or FormatException)
        {
            // Los enlaces vencidos o alterados reciben la misma respuesta, sin exponer el contenido del token.
        }

        return null;
    }
}
