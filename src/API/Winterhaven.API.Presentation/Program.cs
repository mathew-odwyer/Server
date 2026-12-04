using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Winterhaven.API.Core.Application.Services.Rooms;
using Winterhaven.API.Infrastructure;

namespace Winterhaven.API.Presentation;

internal static class Program
{
    internal static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var startup = new Startup(builder.Configuration);

        startup.ConfigureServices(builder.Services);

        var application = builder.Build();
        startup.Configure(application, builder.Environment);

        // Fail fast for services that are critical for the application to function properly.
        // This ensures that if there are any issues with the service configuration, they are caught early during application startup.
        application.Services.GetRequiredService<IRoomRegistry>();

        using (var scope = application.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

            db.Database.EnsureDeleted();
            db.Database.EnsureCreated();
        }

        application.Run();
    }
}
