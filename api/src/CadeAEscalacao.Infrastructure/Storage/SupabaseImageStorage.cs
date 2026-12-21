using System.Net.Http.Headers;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Common;
using Microsoft.Extensions.Logging;

namespace CadeAEscalacao.Infrastructure.Storage;

/// <param name="Url">Endereço do projeto (https://....supabase.co).</param>
/// <param name="SecretKey">Chave secreta do projeto. Só a API usa; ela nunca vai para o navegador.</param>
public sealed record SupabaseOptions(string? Url, string? SecretKey);

/// <summary>Imagens no Supabase Storage, num bucket que qualquer pessoa pode ler e só a API pode gravar.</summary>
internal sealed class SupabaseImageStorage(HttpClient http, SupabaseOptions options, ILogger<SupabaseImageStorage> logger) : IImageStorage
{
    /// <summary>Criado pela migração UserPhoto.</summary>
    private const string Bucket = "imagens";

    private readonly string? _objects = string.IsNullOrWhiteSpace(options.Url) ? null : $"{options.Url.TrimEnd('/')}/storage/v1/object";

    public string? UrlOf(string path) => _objects is null ? null : $"{_objects}/public/{Bucket}/{path}";

    public async Task SaveAsync(string path, UploadedImage image, CancellationToken ct)
    {
        if (_objects is null || string.IsNullOrWhiteSpace(options.SecretKey))
        {
            throw new DomainException("A imagem não foi salva: o envio de imagens ainda não está configurado no servidor.");
        }

        var content = new ByteArrayContent(image.Content);
        content.Headers.ContentType = new MediaTypeHeaderValue(image.ContentType);
        if (!await SendAsync(HttpMethod.Post, path, content, ct))
        {
            throw new DomainException("A imagem não foi salva. Tente de novo em instantes.");
        }
    }

    public Task DeleteAsync(string path, CancellationToken ct) => SendAsync(HttpMethod.Delete, path, null, ct);

    private async Task<bool> SendAsync(HttpMethod method, string path, HttpContent? content, CancellationToken ct)
    {
        if (_objects is null)
        {
            return false;
        }

        using var request = new HttpRequestMessage(method, $"{_objects}/{Bucket}/{path}") { Content = content };
        request.Headers.Add("apikey", options.SecretKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.SecretKey);
        // Cada imagem tem um nome novo, então o navegador pode guardar a imagem por um ano.
        request.Headers.CacheControl = new CacheControlHeaderValue { MaxAge = TimeSpan.FromDays(365) };
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
            {
                return true;
            }

            logger.LogError("Supabase Storage respondeu {Status} em {Method} {Path}: {Body}", (int)response.StatusCode, method, path, await response.Content.ReadAsStringAsync(ct));
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogError(exception, "Sem resposta do Supabase Storage em {Method} {Path}", method, path);
        }

        return false;
    }
}
