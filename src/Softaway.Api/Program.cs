using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Softaway.Api.Persistence;
using Softaway.Api.Seguranca;
using Softaway.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var provider = builder.Configuration["Softaway:Provider"] ?? "MySql";
var connection = builder.Configuration.GetConnectionString("SoftawayDB");
var chaveAdmin = builder.Configuration["Softaway:ChaveAdmin"];
var usaSqlite = provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase);

if (string.IsNullOrWhiteSpace(connection))
    connection = usaSqlite ? "Data Source=softaway.db" : throw new InvalidOperationException("Defina ConnectionStrings:SoftawayDB no ambiente.");
if (!usaSqlite && connection.IndexOf("CharSet=", StringComparison.OrdinalIgnoreCase) < 0)
    connection += ";CharSet=utf8mb4";
if (string.IsNullOrWhiteSpace(chaveAdmin))
    throw new InvalidOperationException("Defina Softaway:ChaveAdmin no ambiente.");

builder.Services.AddDbContext<SoftawayDbContext>(options =>
{
    if (usaSqlite)
        options.UseSqlite(connection);
    else
        options.UseMySQL(connection);
});
builder.Services.AddSingleton(new ChaveAdmin(chaveAdmin));
builder.Services.AddScoped<AssinaturaService>();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
    {
        Title = "Softaway API",
        Version = "v1",
        Description = "Diretório de assinaturas da software house."
    });
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Softaway API");
    options.DocumentTitle = "Softaway API";
});

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SoftawayDbContext>();
    db.Database.EnsureCreated();
    AssinaturaSchema.GarantirAsync(db).GetAwaiter().GetResult();
}

app.MapControllers();
app.Run();

public partial class Program;
