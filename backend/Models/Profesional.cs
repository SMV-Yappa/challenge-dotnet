namespace ConsultasPlan.Models;

public class Profesional
{
    public int Id { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string Especialidad { get; set; } = string.Empty;
    // Un inicio opcional permite reservar dos bloques diarios sin cambiar las agendas existentes.
    public TimeOnly? InicioAlmuerzo { get; set; }
    public int SedeId { get; set; }
    public Sede? Sede { get; set; }
}
