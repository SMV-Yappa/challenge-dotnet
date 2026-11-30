using ConsultasPlan.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ConsultasPlan.Tests;

public sealed class EsquemaConsultasTests
{
    // Recrea el esquema previo en memoria para comprobar que actualizarlo dos veces conserva el historial.
    [Fact]
    public void Agrega_la_columna_sin_modificar_el_motivo_original()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE Consultas (Id INTEGER PRIMARY KEY, Estado TEXT NOT NULL, Motivo TEXT NOT NULL);
            INSERT INTO Consultas (Id, Estado, Motivo) VALUES (1, 'Cancelado', 'Control');
            """;
        command.ExecuteNonQuery();

        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        using var db = new AppDbContext(options);
        EsquemaConsultas.AgregarMotivoCancelacion(db);
        EsquemaConsultas.AgregarMotivoCancelacion(db);

        command.CommandText = "SELECT Estado, Motivo, MotivoCancelacion FROM Consultas WHERE Id = 1";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal("Cancelado", reader.GetString(0));
        Assert.Equal("Control", reader.GetString(1));
        Assert.True(reader.IsDBNull(2));
    }
}
