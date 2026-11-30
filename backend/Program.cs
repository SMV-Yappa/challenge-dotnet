using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using ConsultasPlan.Data;
using ConsultasPlan.Services;

var builder = WebApplication.CreateBuilder(args);

// Lee la configuración local antes de registrar el servicio que decide el destino de los avisos.
CorreoSalidaOpciones.CargarEnv(builder.Configuration, builder.Environment.ContentRootPath);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite("Data Source=consultas.db"));

// La agenda usa el reloj local del servidor para mantener la misma referencia temporal que los turnos existentes.
builder.Services.AddSingleton(TimeProvider.System);

// Separa el registro de correos de su entrega para que una falla de SMTP no bloquee la agenda.
builder.Services.AddDataProtection();
builder.Services.AddSingleton<EnlacesCancelacion>();
builder.Services.AddSingleton<CorreoSalidaOpciones>();
builder.Services.AddSingleton<ITransporteCorreo, TransporteCorreoSmtp>();
builder.Services.AddScoped<CorreoMockService>();
builder.Services.AddScoped<EntregaCorreosService>();
builder.Services.AddHostedService<RecordatoriosTurnosWorker>();
builder.Services.AddHostedService<EntregaCorreosWorker>();

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.ReferenceHandler =
        System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    options.JsonSerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    // Actualiza la base existente antes de consultar o insertar turnos con el nuevo campo.
    EsquemaConsultas.AgregarMotivoCancelacion(db);
    // Incorpora advertencias y vencimientos a las bases instaladas antes de aplicar la política.
    EsquemaConsultas.AgregarAdvertenciasCancelacion(db);
    // La bandeja debe existir antes de que el proceso en segundo plano consulte los turnos.
    EsquemaConsultas.CrearBandejaCorreoMock(db);
    // El catálogo necesita la columna también en las bases de datos creadas por versiones anteriores.
    EsquemaConsultas.AgregarInicioAlmuerzo(db);
    DbSeeder.Seed(db);
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors();
app.MapControllers();
app.Run();
