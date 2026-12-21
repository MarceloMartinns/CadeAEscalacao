using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.People;
using CadeAEscalacao.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CadeAEscalacao.Api.Tests;

/// <summary>A API de verdade, com um SQLite em memória no lugar do Postgres. Nunca usa o banco do Supabase.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public static JsonSerializerOptions JsonOptions => Json;

    /// <summary>Imagens guardadas em memória, no lugar do Supabase Storage.</summary>
    public FakeImageStorage Images { get; } = new();

    /// <summary>Cria uma conta com cadastro completo e devolve um cliente já logado.</summary>
    public async Task<ApiClient> SignUpAsync(string nickname)
    {
        var client = new ApiClient(CreateClient());
        await client.PostAsync("/api/auth/register", new { email = $"{nickname.ToLowerInvariant()}@example.com", password = "senha-de-teste" });
        await client.PutAsync("/api/me", new ProfileRequest(
            nickname, "Teste", nickname, 75, 178, new DateOnly(1990, 5, 20), Laterality.Right, Laterality.Both, [Modality.Futsal]));
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        builder.UseSetting("ConnectionStrings:Default", "Host=nao-usado");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection).UseSnakeCaseNamingConvention());

            services.RemoveAll<IImageStorage>();
            services.AddSingleton<IImageStorage>(Images);

            using var scope = services.BuildServiceProvider().CreateScope();
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _connection.Dispose();
    }
}

public sealed class FakeImageStorage : IImageStorage
{
    public Dictionary<string, UploadedImage> Files { get; } = [];

    public string? UrlOf(string path) => $"https://imagens.example.com/{path}";

    public Task SaveAsync(string path, UploadedImage image, CancellationToken ct)
    {
        Files.Add(path, image);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string path, CancellationToken ct)
    {
        Files.Remove(path);
        return Task.CompletedTask;
    }
}

/// <summary>Atalhos para os testes lerem como o fluxo real.</summary>
public sealed class ApiClient(HttpClient http)
{
    public HttpClient Http => http;

    public async Task<T> GetAsync<T>(string url) => (await http.GetFromJsonAsync<T>(url, ApiFactory.JsonOptions))!;

    public Task PostAsync(string url, object? body = null) => EnsureAsync(http.PostAsJsonAsync(url, body ?? new { }, ApiFactory.JsonOptions));

    public Task PutAsync(string url, object body) => EnsureAsync(http.PutAsJsonAsync(url, body, ApiFactory.JsonOptions));

    public Task DeleteAsync(string url) => EnsureAsync(http.DeleteAsync(url));

    public async Task<Guid> CreateAsync(string url, object body)
    {
        var response = await EnsureAsync(http.PostAsJsonAsync(url, body, ApiFactory.JsonOptions));
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> EnsureAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response;
    }
}
