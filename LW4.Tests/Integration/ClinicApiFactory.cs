using LW4.Data;
using LW4.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Mongo2Go;
using MongoDB.Driver;

namespace LW4.Tests.Integration;

/// <summary>
/// Піднімає API у пам'яті (WebApplicationFactory) і підміняє робочу MongoDB
/// тимчасовим екземпляром Mongo2Go (MongoDbRunner). Після тестів БД знищується.
/// </summary>
public class ClinicApiFactory : WebApplicationFactory<Program>
{
    private readonly MongoDbRunner _runner = MongoDbRunner.Start(singleNodeReplSet: false);
    public string DatabaseName { get; } = "ClinicDb_Test_" + Guid.NewGuid().ToString("N")[..8];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("MongoDbSettings:ConnectionString", _runner.ConnectionString);
        builder.UseSetting("MongoDbSettings:DatabaseName", DatabaseName);
    }

    public IMongoDatabase Database => Services.GetRequiredService<IMongoDatabase>();

    /// <summary>Повертає БД до початкового стану: чистить колекції й заново запускає DataSeeder.</summary>
    public async Task ResetDatabaseAsync()
    {
        var settings = Services.GetRequiredService<IOptions<MongoDbSettings>>().Value;
        foreach (var name in new[] { settings.DoctorsCollection, settings.PatientsCollection,
                                     settings.AppointmentsCollection, settings.DoctorSlotsCollection })
            await Database.DropCollectionAsync(name);

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _runner.Dispose();
    }
}

/// <summary>Одна фабрика (і один Mongo2Go) на всі інтеграційні тести; тести виконуються послідовно.</summary>
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ClinicApiFactory>
{
    public const string Name = "Clinic API";
}
