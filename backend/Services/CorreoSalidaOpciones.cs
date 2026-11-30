using System.Net.Mail;

namespace ConsultasPlan.Services;

public sealed class CorreoSalidaOpciones(IConfiguration configuracion)
{
    public const string Testing = "testing";
    public const string Produccion = "produccion";

    public string Modo { get; } = configuracion["CORREO_MODO"]?.Trim().ToLowerInvariant() ?? Testing;
    public string? DestinoTesting { get; } = configuracion["CORREO_DESTINO_TESTING"]?.Trim();
    public string? Host { get; } = configuracion["SMTP_HOST"]?.Trim();
    public int Puerto { get; } = int.TryParse(configuracion["SMTP_PORT"] ?? "587", out var puerto) ? puerto : 0;
    public string Seguridad { get; } = configuracion["SMTP_SEGURIDAD"]?.Trim().ToLowerInvariant() ?? "starttls";
    public string? Remitente { get; } = configuracion["SMTP_REMITENTE"]?.Trim();
    public string? Usuario { get; } = configuracion["SMTP_USUARIO"]?.Trim();
    public string? Password { get; } = configuracion["SMTP_PASSWORD"];

    // Un modo desconocido o un destino de prueba inválido mantiene la bandeja local sin enviar a afiliados por defecto.
    public bool Habilitado => (Modo == Produccion || (Modo == Testing && EsCasilla(DestinoTesting))) &&
        !string.IsNullOrWhiteSpace(Host) && (Puerto is > 0 and <= 65535) && (Seguridad is "starttls" or "ssl") &&
        EsCasilla(Remitente) && (string.IsNullOrEmpty(Usuario) == string.IsNullOrEmpty(Password));

    public string? DestinoPara(string destinatarioAfiliado)
    {
        if (!Habilitado) return null;
        var candidato = Modo == Testing ? DestinoTesting : destinatarioAfiliado.Trim();
        return EsCasilla(candidato) ? candidato : null;
    }

    private static bool EsCasilla(string? valor) => MailAddress.TryCreate(valor, out var direccion) && direccion.Address == valor;

    // Carga solo la configuración de correo y conserva la prioridad de las variables del proceso sobre el archivo local.
    public static void CargarEnv(ConfigurationManager configuracion, string directorio)
    {
        var ruta = Path.Combine(directorio, ".env");
        if (!File.Exists(ruta)) return;
        var valores = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var linea in File.ReadLines(ruta))
        {
            var contenido = linea.Trim();
            if (contenido.Length == 0 || contenido.StartsWith('#')) continue;
            var separador = contenido.IndexOf('=');
            if (separador <= 0) continue;
            var nombre = contenido[..separador].Trim();
            if ((!nombre.StartsWith("SMTP_", StringComparison.OrdinalIgnoreCase) &&
                !nombre.StartsWith("CORREO_", StringComparison.OrdinalIgnoreCase)) || configuracion[nombre] != null) continue;

            var valor = contenido[(separador + 1)..].Trim();
            // Las comillas permiten conservar espacios o signos de la contraseña sin interpretar el contenido.
            if (valor.Length >= 2 && (valor[0] is '\'' or '"') && valor[^1] == valor[0]) valor = valor[1..^1];
            valores[nombre] = valor;
        }

        configuracion.AddInMemoryCollection(valores);
    }
}
