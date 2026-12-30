using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.Notifications;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Notifications;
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

    /// <summary>Avisos registrados em memória: nada sai para os serviços de push.</summary>
    public FakePushSender Push { get; } = new();

    /// <summary>Cria uma conta com cadastro completo e devolve um cliente já logado.</summary>
    public async Task<ApiClient> SignUpAsync(string nickname)
    {
        var client = new ApiClient(CreateClient());
        await client.PostAsync("/api/auth/register", new { email = $"{nickname.ToLowerInvariant()}@example.com", password = "senha-de-teste", acceptedPrivacy = true });
        await client.PutAsync("/api/me", new ProfileRequest(
            nickname, "Teste", nickname, 75, 178, new DateOnly(1990, 5, 20), Laterality.Right, Laterality.Both, [Modality.Futsal], []));
        return client;
    }

    /// <summary>Manda os avisos vencidos, como o envio em segundo plano faria daqui a <paramref name="later"/>.</summary>
    public async Task DeliverAsync(TimeSpan later = default)
    {
        bool delivered;
        do
        {
            await using var scope = Services.CreateAsyncScope();
            delivered = await scope.ServiceProvider.GetRequiredService<NotificationDelivery>().DeliverNextAsync(DateTime.UtcNow + later, CancellationToken.None);
        }
        while (delivered);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        builder.UseSetting("ConnectionStrings:Default", "Host=nao-usado");
        builder.UseSetting("Admin:Email", "admin@example.com");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection).UseSnakeCaseNamingConvention());

            services.RemoveAll<IImageStorage>();
            services.AddSingleton<IImageStorage>(Images);

            services.RemoveAll<IPushSender>();
            services.AddSingleton<IPushSender>(Push);
            // Sem o envio em segundo plano: o teste escolhe a hora, com DeliverAsync.
            services.Remove(services.Single(s => s.ImplementationType?.Name == "NotificationWorker"));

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

public sealed class FakePushSender : IPushSender
{
    private readonly ConcurrentQueue<(string Endpoint, string Title, string Body, string Url)> _sent = new();

    /// <summary>Aparelhos que o serviço de push diz não existirem mais.</summary>
    public ConcurrentDictionary<string, bool> Gone { get; } = new();

    /// <summary>Aparelhos em que o envio falha, como quando o serviço de push está fora do ar.</summary>
    public ConcurrentDictionary<string, bool> Failing { get; } = new();

    public string? PublicKey { get; set; } = "chave-publica-de-teste";

    public IReadOnlyList<(string Endpoint, string Title, string Body, string Url)> Sent => [.. _sent];

    public Task<PushResult> SendAsync(PushDevice device, string payload, CancellationToken ct)
    {
        if (Failing.ContainsKey(device.Endpoint))
        {
            return Task.FromResult(PushResult.Failed);
        }

        var json = JsonDocument.Parse(payload).RootElement;
        _sent.Enqueue((device.Endpoint, json.GetProperty("title").GetString()!, json.GetProperty("body").GetString()!, json.GetProperty("url").GetString()!));
        return Task.FromResult(Gone.ContainsKey(device.Endpoint) ? PushResult.Gone : PushResult.Sent);
    }

    public void Clear() => _sent.Clear();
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
