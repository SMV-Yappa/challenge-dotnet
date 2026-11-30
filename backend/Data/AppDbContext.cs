using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Models;

namespace ConsultasPlan.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Afiliado> Afiliados { get; set; }
    public DbSet<Consulta> Consultas { get; set; }
    public DbSet<Profesional> Profesionales { get; set; }
    public DbSet<Sede> Sedes { get; set; }

    // La bandeja se guarda en la misma base para registrar una cancelación y su correo juntos.
    public DbSet<CorreoMock> CorreosMock { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Los afiliados nuevos y los datos anteriores a esta regla empiezan con cero advertencias.
        modelBuilder.Entity<Afiliado>().Property(a => a.AdvertenciasCancelacion).HasDefaultValue(0);

        // EF compara el estado original al guardar para evitar que dos transiciones se sobrescriban.
        modelBuilder.Entity<Consulta>()
            .Property(c => c.Estado)
            .HasConversion<string>()
            .IsConcurrencyToken();

        modelBuilder.Entity<Consulta>()
            .Property(c => c.Modalidad)
            .HasConversion<string>();

        // Los nombres del catálogo se guardan como texto para mantener legible el motivo en SQLite.
        modelBuilder.Entity<Consulta>()
            .Property(c => c.MotivoCancelacion)
            .HasConversion<string>();

        modelBuilder.Entity<Consulta>()
            .HasOne(c => c.Afiliado)
            .WithMany()
            .HasForeignKey(c => c.AfiliadoId)
            .OnDelete(DeleteBehavior.SetNull);

        // La clave única evita repetir el mismo aviso tras un reintento o un reinicio.
        modelBuilder.Entity<CorreoMock>().HasIndex(c => new { c.ConsultaId, c.Tipo }).IsUnique();
        // Los avisos históricos se mantienen como simulados y quedan fuera de la cola de entrega.
        modelBuilder.Entity<CorreoMock>().Property(c => c.EstadoEnvio).HasDefaultValue(CorreoMock.Simulado);
    }
}
