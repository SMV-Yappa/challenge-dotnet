using System.ComponentModel.DataAnnotations.Schema;

namespace ConsultasPlan.Models;

public class Consulta
{
    public int Id { get; set; }
    public int? AfiliadoId { get; set; }
    public Afiliado? Afiliado { get; set; }
    public int ProfesionalId { get; set; }
    public Profesional? Profesional { get; set; }
    public DateTime FechaHora { get; set; }
    public EstadoConsulta Estado { get; set; }
    public ModalidadConsulta Modalidad { get; set; }
    public DateTime FechaCreacion { get; set; }
    public string Motivo { get; set; } = string.Empty;

    // Se guarda aparte para conservar el motivo original del turno y el historial anterior al modal.
    public MotivoCancelacion? MotivoCancelacion { get; set; }

    // Se calcula a partir del estado para ofrecer opciones en la API sin agregar una columna a SQLite.
    [NotMapped]
    public IReadOnlyList<EstadoConsulta> EstadosDisponibles => ReglasEstadoConsulta.DestinosDesde(Estado);
}
