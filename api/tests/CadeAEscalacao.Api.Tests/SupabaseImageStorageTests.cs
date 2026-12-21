using System.Net;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace CadeAEscalacao.Api.Tests;

/// <summary>O que a API manda para o Supabase Storage, sem sair do computador.</summary>
public sealed class SupabaseImageStorageTests
{
    private const string Key = "chave-de-teste";
    private static readonly UploadedImage Image = new([1, 2, 3], "image/png", "png");

    private readonly StubHandler _supabase = new();

    [Fact]
    public async Task Save_SendsTheImageWithTheKey()
    {
        await Storage().SaveAsync("clubs/c1/a.png", Image, default);

        Assert.Equal(["POST https://projeto.example.com/storage/v1/object/imagens/clubs/c1/a.png image/png chave-de-teste 3"], _supabase.Requests);
    }

    [Fact]
    public void UrlOf_IsThePublicAddress() =>
        Assert.Equal("https://projeto.example.com/storage/v1/object/public/imagens/clubs/c1/a.png", Storage().UrlOf("clubs/c1/a.png"));

    [Fact]
    public async Task Refused_SaveThrows_ButDeleteDoesNot()
    {
        _supabase.Status = HttpStatusCode.Forbidden;

        await Assert.ThrowsAsync<DomainException>(() => Storage().SaveAsync("clubs/c1/a.png", Image, default));
        await Storage().DeleteAsync("clubs/c1/a.png", default);

        Assert.StartsWith("DELETE ", _supabase.Requests[^1]);
    }

    [Fact]
    public async Task WithoutTheKey_NothingIsSent()
    {
        var error = await Assert.ThrowsAsync<DomainException>(() => Storage(key: null).SaveAsync("clubs/c1/a.png", Image, default));

        Assert.Contains("não está configurado", error.Message);
        Assert.Empty(_supabase.Requests);
    }

    private SupabaseImageStorage Storage(string? key = Key) =>
        new(new HttpClient(_supabase), new SupabaseOptions("https://projeto.example.com/", key), NullLogger<SupabaseImageStorage>.Instance);

    private sealed class StubHandler : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public List<string> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var size = request.Content is null ? 0 : (await request.Content.ReadAsByteArrayAsync(cancellationToken)).Length;
            Requests.Add($"{request.Method} {request.RequestUri} {request.Content?.Headers.ContentType} {request.Headers.GetValues("apikey").Single()} {size}");
            return new HttpResponseMessage(Status);
        }
    }
}
