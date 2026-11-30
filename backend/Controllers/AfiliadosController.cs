using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Models;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class AfiliadosController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly TimeProvider _reloj;

    // Usa el reloj del sistema de turnos para informar las advertencias vigentes en el catálogo.
    public AfiliadosController(AppDbContext context, TimeProvider reloj)
    {
        _context = context;
        _reloj = reloj;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        // La consulta muestra el ciclo vigente sin escribir en la base al leer el listado.
        var afiliados = await _context.Afiliados.AsNoTracking().ToListAsync();
        var ahora = _reloj.GetUtcNow();
        foreach (var afiliado in afiliados) ReglasBloqueoAfiliado.RestablecerVencido(afiliado, ahora);
        return Ok(afiliados);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var afiliado = await _context.Afiliados.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id);
        if (afiliado == null) return NotFound();
        ReglasBloqueoAfiliado.RestablecerVencido(afiliado, _reloj.GetUtcNow());
        return Ok(afiliado);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] Afiliado afiliado)
    {
        afiliado.createdAt = DateTime.UtcNow;
        afiliado.isActive = true;
        // El ciclo de advertencias se inicia por cancelaciones registradas y no puede indicarse en el alta.
        afiliado.AdvertenciasCancelacion = 0;
        afiliado.BloqueadoHastaUtc = null;
        _context.Afiliados.Add(afiliado);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = afiliado.Id }, afiliado);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] Afiliado afiliado)
    {
        var existing = await _context.Afiliados.FindAsync(id);
        if (existing == null) return NotFound();

        // El modelo expone NombreCompleto para guardar el nombre que recibe la API al editar.
        existing.NombreCompleto = afiliado.NombreCompleto;
        existing.DNI = afiliado.DNI;
        existing.Email = afiliado.Email;
        existing.Telefono = afiliado.Telefono;

        await _context.SaveChangesAsync();
        return Ok(existing);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var afiliado = await _context.Afiliados.FindAsync(id);
        if (afiliado == null) return NotFound();

        _context.Afiliados.Remove(afiliado);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
