using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Softaway.Api.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"softaway-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Softaway:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:SoftawayDB", $"Data Source={_databasePath}");
        builder.UseSetting("Softaway:ChaveAdmin", "chave-softaway-teste");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing || !File.Exists(_databasePath))
            return;

        try
        {
            File.Delete(_databasePath);
        }
        catch (IOException)
        {
        }
    }
}
