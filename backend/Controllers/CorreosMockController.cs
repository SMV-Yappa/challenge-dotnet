using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using ConsultasPlan.Data;
using ConsultasPlan.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConsultasPlan.Controllers;

[ApiExplorerSettings(IgnoreApi = true)]
public sealed class CorreosMockController(AppDbContext db, IWebHostEnvironment ambiente, CorreoSalidaOpciones opciones) : ControllerBase
{
    // Los correos contienen datos del afiliado y enlaces privados. La vista se limita al equipo local en desarrollo.
    [HttpGet("/notificaciones-mock")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Bandeja(CancellationToken cancellationToken)
    {
        var ip = HttpContext.Connection.RemoteIpAddress;
        if (!ambiente.IsDevelopment() || ip is null || !IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip))
            return NotFound();

        var correos = await db.CorreosMock.AsNoTracking().OrderByDescending(c => c.Id).Take(100).ToListAsync(cancellationToken);
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var html = new StringBuilder("""
            <!doctype html><html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>Bandeja de notificaciones</title><style>
            body{max-width:760px;margin:32px auto;padding:0 16px;font:16px system-ui;color:#202d3c;background:#f5f7fa}
            article{margin:16px 0;padding:16px;border:1px solid #dbe3ec;border-radius:10px;background:white}
            h2{font-size:18px;margin:0 0 8px}p{white-space:pre-wrap;overflow-wrap:anywhere}small{color:#4b5563}
            </style></head><body><h1>Bandeja de notificaciones</h1>
            """);
        var encoder = HtmlEncoder.Default;
        // El estado de la entrega y su casilla efectiva se ven sin mostrar datos de acceso a SMTP.
        var modo = opciones.Habilitado ? encoder.Encode(opciones.Modo) : "simulado (SMTP sin configurar)";
        html.Append($"<p>Modo de envío: {modo}</p>");
        if (correos.Count == 0) html.Append("<p>Todavía no hay notificaciones.</p>");

        // Codifica los datos de la consulta para que aparezcan como texto incluso cuando contienen etiquetas.
        foreach (var correo in correos)
        {
            html.Append($"<article><h2>{encoder.Encode(correo.Asunto)}</h2><small>Correo del afiliado: {encoder.Encode(correo.Destinatario)} · Turno #{correo.ConsultaId} · {encoder.Encode(correo.EstadoEnvio)}</small>");
            if (correo.DestinatarioEnvio != null)
                html.Append($"<br><small>Destino de envío: {encoder.Encode(correo.DestinatarioEnvio)}</small>");
            html.Append($"<p>{encoder.Encode(correo.Cuerpo)}</p>");
            if (Uri.TryCreate(correo.Enlace, UriKind.Absolute, out var enlace) && enlace.Scheme is "http" or "https")
                html.Append($"<a rel=\"noreferrer\" href=\"{encoder.Encode(enlace.AbsoluteUri)}\">Abrir página de cancelación</a>");
            html.Append("</article>");
        }

        html.Append("</body></html>");
        return Content(html.ToString(), "text/html; charset=utf-8");
    }
}
