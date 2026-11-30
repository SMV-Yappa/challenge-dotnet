using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ConsultasPlan.Data;

public static class EsquemaConsultas
{
    // Los profesionales existentes comienzan sin almuerzo configurado y mantienen sus turnos.
    public static void AgregarInicioAlmuerzo(AppDbContext db)
    {
        using var transaction = db.Database.BeginTransaction();
        AgregarColumnasSiFaltan(db, transaction, "Profesionales", [
            ("InicioAlmuerzo", "ALTER TABLE Profesionales ADD COLUMN InicioAlmuerzo TEXT NULL")
        ]);
        transaction.Commit();
    }

    // Las bases creadas antes de los correos incorporan la bandeja sin modificar los turnos existentes.
    public static void CrearBandejaCorreoMock(AppDbContext db)
    {
        using var transaction = db.Database.BeginTransaction();
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS CorreosMock (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                ConsultaId INTEGER NOT NULL,
                Tipo TEXT NOT NULL,
                Destinatario TEXT NOT NULL,
                Asunto TEXT NOT NULL,
                Cuerpo TEXT NOT NULL,
                Enlace TEXT NULL,
                FechaRegistroUtc TEXT NOT NULL,
                ModoEnvio TEXT NULL,
                EstadoEnvio TEXT NOT NULL DEFAULT 'Simulado',
                DestinatarioEnvio TEXT NULL,
                FechaEnvioUtc TEXT NULL,
                ReintentarDesdeUtc TEXT NULL,
                IntentosEnvio INTEGER NOT NULL DEFAULT 0
            );
            CREATE UNIQUE INDEX IF NOT EXISTS IX_CorreosMock_ConsultaId_Tipo ON CorreosMock (ConsultaId, Tipo);
            """);
        // Las bases anteriores conservan todos sus correos como simulados para evitar reenviar el historial.
        AgregarColumnasSiFaltan(db, transaction, "CorreosMock", [
            ("ModoEnvio", "ALTER TABLE CorreosMock ADD COLUMN ModoEnvio TEXT NULL"),
            ("EstadoEnvio", "ALTER TABLE CorreosMock ADD COLUMN EstadoEnvio TEXT NOT NULL DEFAULT 'Simulado'"),
            ("DestinatarioEnvio", "ALTER TABLE CorreosMock ADD COLUMN DestinatarioEnvio TEXT NULL"),
            ("FechaEnvioUtc", "ALTER TABLE CorreosMock ADD COLUMN FechaEnvioUtc TEXT NULL"),
            ("ReintentarDesdeUtc", "ALTER TABLE CorreosMock ADD COLUMN ReintentarDesdeUtc TEXT NULL"),
            ("IntentosEnvio", "ALTER TABLE CorreosMock ADD COLUMN IntentosEnvio INTEGER NOT NULL DEFAULT 0")
        ]);
        transaction.Commit();
    }

    // Agrega el contador y el vencimiento sin interpretar los bloqueos históricos como sanciones nuevas.
    public static void AgregarAdvertenciasCancelacion(AppDbContext db)
    {
        using var transaction = db.Database.BeginTransaction();
        AgregarColumnasSiFaltan(db, transaction, "Afiliados", [
            ("AdvertenciasCancelacion", "ALTER TABLE Afiliados ADD COLUMN AdvertenciasCancelacion INTEGER NOT NULL DEFAULT 0"),
            ("BloqueadoHastaUtc", "ALTER TABLE Afiliados ADD COLUMN BloqueadoHastaUtc TEXT NULL")
        ]);
        transaction.Commit();
    }

    // Lee el esquema una sola vez para que los arranques sucesivos no intenten duplicar columnas.
    private static void AgregarColumnasSiFaltan(AppDbContext db, IDbContextTransaction transaction, string tabla,
        (string Nombre, string Sql)[] nuevasColumnas)
    {
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = "SELECT name FROM pragma_table_info($tabla)";
        var parametro = command.CreateParameter();
        parametro.ParameterName = "$tabla";
        parametro.Value = tabla;
        command.Parameters.Add(parametro);
        var columnas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read()) columnas.Add(reader.GetString(0));
        }

        foreach (var (nombre, sql) in nuevasColumnas)
        {
            if (!columnas.Contains(nombre)) db.Database.ExecuteSqlRaw(sql);
        }
    }

    // EnsureCreated deja intactas las bases existentes, por eso se agrega la columna si falta.
    public static void AgregarMotivoCancelacion(AppDbContext db)
    {
        using var transaction = db.Database.BeginTransaction();
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Consultas') WHERE name = 'MotivoCancelacion' COLLATE NOCASE";

        if (Convert.ToInt64(command.ExecuteScalar()) == 0)
        {
            // La columna admite NULL para conservar las consultas que ya se cancelaron sin un motivo registrado.
            db.Database.ExecuteSqlRaw("ALTER TABLE Consultas ADD COLUMN MotivoCancelacion TEXT NULL");
        }

        transaction.Commit();
    }
}
