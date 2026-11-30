using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using System.Text.Json.Serialization;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class ProfesionalesController : ControllerBase
{
    private readonly AppDbContext _context;

    public ProfesionalesController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var profesionales = await _context.Profesionales.Include(p => p.Sede).ToListAsync();
        return Ok(profesionales);
    }

    // Publica las opciones de la grilla para que el formulario y la validación usen el mismo horario.
    [HttpGet("horarios-almuerzo")]
    public IActionResult ObtenerHorariosAlmuerzo()
    {
        var opciones = AgendaConsultas.BloquesDe(DateOnly.MinValue)
            .Select(TimeOnly.FromDateTime)
            .Where(AgendaConsultas.EsInicioAlmuerzoValido)
            .Select(inicio => new { inicio, fin = inicio.Add(AgendaConsultas.DuracionAlmuerzo) });
        return Ok(opciones);
    }

    // Solo cambia el inicio del almuerzo. El valor nulo explícito libera los dos bloques.
    [HttpPut("{id:int}/almuerzo")]
    public async Task<IActionResult> ActualizarAlmuerzo(int id, ActualizarAlmuerzoRequest solicitud)
    {
        if (solicitud.InicioAlmuerzo is TimeOnly inicio && !AgendaConsultas.EsInicioAlmuerzoValido(inicio))
            return BadRequest(new { mensaje = "Elegí un horario de inicio en un bloque de 30 minutos entre las 09:00 y las 17:00." });

        var profesional = await _context.Profesionales.FindAsync(id);
        if (profesional == null) return NotFound(new { mensaje = "Profesional no encontrado." });

        // Fuerza la escritura de esta opción para que el último guardado decida también ante cambios simultáneos.
        profesional.InicioAlmuerzo = solicitud.InicioAlmuerzo;
        _context.Entry(profesional).Property(p => p.InicioAlmuerzo).IsModified = true;
        await _context.SaveChangesAsync();
        return Ok(new { profesional.InicioAlmuerzo });
    }
}

public sealed class ActualizarAlmuerzoRequest
{
    // Distingue un pedido de quitar el almuerzo de un cuerpo sin el campo requerido.
    [JsonRequired]
    public TimeOnly? InicioAlmuerzo { get; set; }
}
