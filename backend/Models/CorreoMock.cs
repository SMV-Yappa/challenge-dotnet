namespace ConsultasPlan.Models;

// Conserva la notificación y su estado de entrega para que los reintentos sobrevivan a un reinicio.
public class CorreoMock
{
    public const string Recordatorio = "Recordatorio";
    public const string CancelacionAfiliado = "CancelacionAfiliado";
    public const string CancelacionMedico = "CancelacionMedico";
    // Identifica las confirmaciones en las que el motivo interno no indica quién canceló.
    public const string CancelacionGeneral = "CancelacionGeneral";
    public const string Simulado = "Simulado";
    public const string Pendiente = "Pendiente";
    public const string Enviando = "Enviando";
    public const string Enviado = "Enviado";
    public const string Error = "Error";
    public const string Vencido = "Vencido";

    public int Id { get; set; }
    public int ConsultaId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Destinatario { get; set; } = string.Empty;
    public string Asunto { get; set; } = string.Empty;
    public string Cuerpo { get; set; } = string.Empty;
    public string? Enlace { get; set; }
    public DateTime FechaRegistroUtc { get; set; }

    // Se distingue el correo del afiliado del destino efectivo para no convertir pruebas pendientes en envíos reales.
    public string? ModoEnvio { get; set; }
    public string EstadoEnvio { get; set; } = Simulado;
    public string? DestinatarioEnvio { get; set; }
    public DateTime? FechaEnvioUtc { get; set; }
    public DateTime? ReintentarDesdeUtc { get; set; }
    public int IntentosEnvio { get; set; }
}
