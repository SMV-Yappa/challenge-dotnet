using System.Net.Sockets;
using ConsultasPlan.Models;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace ConsultasPlan.Services;

public interface ITransporteCorreo
{
    Task EnviarAsync(CorreoMock correo, string destino, CancellationToken cancellationToken);
}

public sealed class TransporteCorreoSmtp(CorreoSalidaOpciones opciones) : ITransporteCorreo
{
    public async Task EnviarAsync(CorreoMock correo, string destino, CancellationToken cancellationToken)
    {
        // El sobre de SMTP tiene un solo destinatario. El correo original del afiliado nunca se agrega en copia.
        using var mensaje = new MimeMessage();
        mensaje.From.Add(MailboxAddress.Parse(opciones.Remitente!));
        mensaje.To.Add(MailboxAddress.Parse(destino));
        mensaje.Subject = opciones.Modo == CorreoSalidaOpciones.Testing ? $"[TESTING] {correo.Asunto}" : correo.Asunto;
        mensaje.Body = new TextPart("plain")
        {
            Text = correo.Enlace == null ? correo.Cuerpo : $"{correo.Cuerpo}\n\nCancelar turno: {correo.Enlace}"
        };

        using var smtp = new SmtpClient { Timeout = 15000 };
        var seguridad = opciones.Seguridad == "ssl" ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        try
        {
            await smtp.ConnectAsync(opciones.Host!, opciones.Puerto, seguridad, cancellationToken);
            if (!string.IsNullOrEmpty(opciones.Usuario))
                await smtp.AuthenticateAsync(opciones.Usuario, opciones.Password!, cancellationToken);
        }
        catch (Exception error) when (error is IOException or SocketException or TimeoutException)
        {
            // Todavía no se transmitió el mensaje, así que un nuevo intento no puede duplicar un envío aceptado.
            throw new ConexionCorreoNoDisponibleException(error);
        }

        var resultado = await smtp.SendAsync(mensaje, cancellationToken);
        if (!resultado.AcceptedRecipients.Any())
            throw new InvalidOperationException("El servidor SMTP no aceptó el destinatario.");
    }
}

public sealed class ConexionCorreoNoDisponibleException(Exception causa)
    : Exception("No se pudo conectar antes de transmitir el correo.", causa)
{
}
