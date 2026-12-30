using CadeAEscalacao.Application.People;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace CadeAEscalacao.Api.Auth;

/// <param name="Version">Data da versão que está no ar.</param>
/// <param name="Controller">Quem responde pelo sistema. Nulo enquanto não estiver configurado.</param>
/// <param name="Contact">Contato opcional: a pessoa já resolve tudo sozinha no próprio cadastro.</param>
internal sealed record PrivacyResponse(DateOnly Version, string? Controller, string? Contact);

/// <param name="Password">Nula para quem só entra com o Google.</param>
internal sealed record DeleteAccountRequest(string? Password);

/// <summary>Política de privacidade e os direitos da pessoa sobre os próprios dados (LGPD).</summary>
internal static class PrivacyEndpoints
{
    /// <summary>O texto fica em <c>web/src/pages/privacy/policy.ts</c>. Mudou o texto? Mude a data aqui.</summary>
    public const string PolicyVersion = "2026-12-30";

    /// <summary>Aberta a todos: quem ainda não tem conta precisa ler antes de aceitar.</summary>
    public static void MapPrivacyPolicy(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/privacy", (IConfiguration configuration) => TypedResults.Ok(new PrivacyResponse(
            DateOnly.ParseExact(PolicyVersion, "yyyy-MM-dd"), Text(configuration["Privacy:Controller"]), Text(configuration["Privacy:Contact"]))));

    public static void MapPersonalDataEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/me/export", async (DataExportService service, CancellationToken ct) =>
            TypedResults.File(await service.ExportAsync(ct), "application/json", "meus-dados.json"));
        api.MapGet("/me/deletion", (AccountDeletionService service, CancellationToken ct) => service.GetAsync(ct));
        // A senha vai no corpo, que o DELETE não garante levar.
        api.MapPost("/me/deletion", DeleteAsync).RequireRateLimiting(AuthEndpoints.RateLimit);
    }

    private static async Task<NoContent> DeleteAsync(
        DeleteAccountRequest request, HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn,
        AccountDeletionService service, CancellationToken ct)
    {
        // Um celular emprestado e já logado não basta para apagar a conta de alguém.
        if (await users.GetUserAsync(http.User) is { PasswordHash: not null } user)
        {
            var result = await signIn.CheckPasswordSignInAsync(user, request.Password ?? "", lockoutOnFailure: true);
            if (!result.Succeeded)
            {
                throw new DomainException(result.IsLockedOut ? "Muitas tentativas. Espere 10 minutos e tente de novo." : "Senha incorreta.");
            }
        }

        await service.DeleteAsync(ct);
        await signIn.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
