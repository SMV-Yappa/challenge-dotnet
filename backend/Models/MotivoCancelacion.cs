namespace ConsultasPlan.Models;

// Limita la cancelación a los motivos que el operador puede registrar desde el modal.
public enum MotivoCancelacion
{
    CancelaPaciente,
    CancelaMedico,
    Otros
}
