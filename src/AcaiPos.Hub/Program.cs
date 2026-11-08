using System.Text.Json.Serialization;
using AcaiPos.Hub.Persistence;
using AcaiPos.Hub.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);
var banco = builder.Configuration["Hub:Banco"] ?? "hub.db";
builder.Services.AddDbContext<HubDbContext>(options => options.UseSqlite($"Data Source={banco}"));
builder.Services.AddHttpClient(nameof(DescidaNuvem));
builder.Services.AddScoped<OrcamentoService>();
builder.Services.AddScoped<PedidoService>();
builder.Services.AddHostedService<DescidaNuvem>();
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "AcaiPos Hub",
        Version = "v1",
        Description = "Catálogo, pessoas, sessão e orçamentos do salão."
    });
});

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
    await HubEsquema.GarantirAsync(db);
}

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "AcaiPos Hub");
    options.DocumentTitle = "AcaiPos Hub";
});

app.MapControllers();
app.Run();

public partial class Program;
