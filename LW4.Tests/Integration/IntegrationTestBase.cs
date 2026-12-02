using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LW4.Dtos;

namespace LW4.Tests.Integration;

public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected readonly ClinicApiFactory Factory;
    protected readonly HttpClient Client;

    protected IntegrationTestBase(ClinicApiFactory factory)
    {
        Factory = factory;
        Client = factory.CreateClient();
    }

    /// <summary>Перед кожним тестом — чиста БД з початковими даними та токен адміністратора.</summary>
    public async Task InitializeAsync()
    {
        await Factory.ResetDatabaseAsync();
        var login = await Client.PostAsJsonAsync("/api/auth/login", new LoginDto { Email = "admin@clinic.ua", Password = "Admin123!" });
        login.EnsureSuccessStatusCode();
        var tokens = await login.Content.ReadFromJsonAsync<TokenPairDto>(Json);
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    protected async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;
}
