using Catalog.API.Data;
using Catalog.API.Integration;
using Catalog.API.Integration.ItemEvents;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using System.Reflection;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();

// la conexión a la bd está definida en appsettings
string? db2Use = Environment.GetEnvironmentVariable("DB2USE");
// En caso de que el entorno de despliegue producción (Docker)
if (db2Use == "DockerSQLServer")
{
    builder.Services.AddDbContext<CatalogContext>(options => {
        options.UseSqlServer(builder.Configuration
        .GetConnectionString("SQLServerDockerConnection"),
        sqlServerOptionsAction: sqlOptions => {
            //Recuperamos el nombre del Ensamblado donde está la migración
            sqlOptions.MigrationsAssembly(
    Assembly.GetExecutingAssembly().GetName().Name);
            //Configuramos una conexión resiliente a la BD
            sqlOptions.
    EnableRetryOnFailure(maxRetryCount: 5,
    maxRetryDelay: TimeSpan.FromSeconds(30),
    errorNumbersToAdd: null);
        });
    });
}
else
{
    builder.Services.AddDbContext<CatalogContext>(options => options
    .UseSqlServer(builder.Configuration
    .GetConnectionString("DefaultConnection")));
}

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(
 options => {
     options.SwaggerDoc("v1",
     new OpenApiInfo
     {
         Title = "API Rest del Ejemplo eShopOnContainers",
         Contact = new OpenApiContact
         {
             Email = "duf2@alu.ua.es",
             Name = "Daniel Uroz Franco",
             Url = new Uri("https://www.ua.es/")
         },
         License = new OpenApiLicense
         {
             Name = "Apache License, 2.0",
             Url = new Uri("https://www.apache.org/licenses/LICENSE-2.0.html")
         },
         // Cuidado que Version es obligatorio.
         Version = "v1"
     });
     // Para añadir la información de documentación del XML generado a Swagger.
     var xmlfile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
     var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlfile);
 });

builder.Services.Configure<RabbitOptions>(builder.Configuration.GetSection("RabbitMq"));
builder.Services.Configure<RabbitMqExchange>(builder.Configuration.GetSection("RabbitMqExchange"));
builder.Services.AddSingleton<IEventsPublisher, EventsPublisher>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Catalog API V1");
    });
}

app.UseHttpsRedirection();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<CatalogContext>();
        //it creates the DB in case it does not exist
        //this is used only while developing the system
        db.Database.Migrate();
    }
    catch (Exception ex)
    {
        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred seeding the DB.");
    }
}

app.MapControllers();

try
{
    //registering the publisher
    app.Lifetime.ApplicationStarted.Register(() => {
        var eventsPublisher = app.Services.GetService<IEventsPublisher>();
        eventsPublisher.Start();
    });
    app.Lifetime.ApplicationStopping.Register(() => {
        var eventsPublisher = app.Services.GetService<IEventsPublisher>();
        eventsPublisher.Stop();
    });

}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "An error while connecting to RabbitMq.");
}

app.Run();
