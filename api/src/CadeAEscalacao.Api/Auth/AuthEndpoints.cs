using System.Security.Claims;
using CadeAEscalacao.Api.Common;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace CadeAEscalacao.Api.Auth;

/// <param name="AcceptedPrivacy">Leu e aceitou a política de privacidade. Sem isso, a conta não é criada.</param>
internal sealed record RegisterRequest(string Email, string Password, bool AcceptedPrivacy);

internal sealed record LoginRequest(string Email, string Password, bool Remember = false);

internal sealed record ForgotPasswordRequest(string Email);

internal sealed record ResetPasswordRequest(string Email, string Token, string Password);

internal sealed record ProvidersResponse(bool Google);

internal sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(r => r.Email).EmailAddress().WithMessage("E-mail inválido.").MaximumLength(256).WithMessage("E-mail inválido.");
        RuleFor(r => r.Password).MaximumLength(128).WithMessage("Use no máximo 128 caracteres na senha.");
        RuleFor(r => r.AcceptedPrivacy).Equal(true).WithMessage("Para criar a conta, aceite a política de privacidade.");
    }
}

internal static class AuthEndpoints
{
    public const string RateLimit = "auth";

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").RequireRateLimiting(RateLimit).AddEndpointFilter<ValidationFilter>();
        auth.MapGet("/providers", (IConfiguration configuration) =>
            TypedResults.Ok(new ProvidersResponse(!string.IsNullOrEmpty(configuration["Google:ClientId"]))));
        auth.MapPost("/register", RegisterAsync);
        auth.MapPost("/login", LoginAsync);
        auth.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return TypedResults.NoContent();
        });
        auth.MapPost("/forgot-password", ForgotPasswordAsync);
        auth.MapPost("/reset-password", ResetPasswordAsync);
        auth.MapGet("/google", (SignInManager<AppUser> signIn) => TypedResults.Challenge(
            signIn.ConfigureExternalAuthenticationProperties(AuthSetup.GoogleScheme, "/api/auth/google/callback"), [AuthSetup.GoogleScheme]));
        auth.MapGet("/google/callback", GoogleCallbackAsync);
    }

    private static async Task<NoContent> RegisterAsync(
        RegisterRequest request, UserManager<AppUser> users, SignInManager<AppUser> signIn, TimeProvider clock)
    {
        var user = NewUser(request.Email.Trim(), clock);
        Ensure(await users.CreateAsync(user, request.Password));
        await signIn.SignInAsync(user, isPersistent: true);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> LoginAsync(LoginRequest request, SignInManager<AppUser> signIn)
    {
        var result = await signIn.PasswordSignInAsync(request.Email.Trim(), request.Password, request.Remember, lockoutOnFailure: true);
        return result.Succeeded
            ? TypedResults.NoContent()
            : TypedResults.Problem(
                result.IsLockedOut ? "Muitas tentativas. Espere 10 minutos e tente de novo." : "E-mail ou senha incorretos.",
                statusCode: StatusCodes.Status401Unauthorized);
    }

    /// <summary>Responde igual com ou sem conta, para não revelar quem está cadastrado.</summary>
    private static async Task<Accepted> ForgotPasswordAsync(
        ForgotPasswordRequest request, UserManager<AppUser> users, IEmailSender email, IConfiguration configuration)
    {
        if (await users.FindByEmailAsync(request.Email.Trim()) is { } user)
        {
            // O endereço vem da configuração: o cabeçalho Host pode ser forjado por quem faz o pedido.
            var site = configuration["SiteUrl"] ?? "http://localhost:5173";
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var link = $"{site}/redefinir-senha#email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
            await email.SendAsync(user.Email!, "Redefinir senha", $"Para criar uma nova senha, abra: {link}\nO link vale por 2 horas.");
        }

        return TypedResults.Accepted((string?)null);
    }

    private static async Task<NoContent> ResetPasswordAsync(ResetPasswordRequest request, UserManager<AppUser> users)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim()) ?? throw new DomainException("Link inválido ou vencido. Peça um novo.");
        Ensure(await users.ResetPasswordAsync(user, request.Token, request.Password));
        if (!user.EmailConfirmed)
        {
            // Só quem recebe o e-mail tem o token, então o endereço está confirmado.
            user.EmailConfirmed = true;
            Ensure(await users.UpdateAsync(user));
        }

        return TypedResults.NoContent();
    }

    private static async Task<RedirectHttpResult> GoogleCallbackAsync(
        HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn, TimeProvider clock)
    {
        var info = await signIn.GetExternalLoginInfoAsync();
        var email = info?.Principal.FindFirstValue(ClaimTypes.Email);
        var isVerified = bool.TryParse(info?.Principal.FindFirstValue("email_verified"), out var verified) && verified;
        if (info is null || email is null || !isVerified)
        {
            return TypedResults.Redirect("/entrar?erro=google");
        }

        var user = await users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
        if (user is null)
        {
            user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                // O texto ao lado do botão do Google avisa que continuar é aceitar a política.
                user = NewUser(email, clock);
                user.EmailConfirmed = true;
                Ensure(await users.CreateAsync(user));
            }
            else if (!user.EmailConfirmed)
            {
                // Alguém criou a conta com este e-mail sem provar que é dono dele. A senha antiga deixa de valer.
                user.EmailConfirmed = true;
                Ensure(await users.RemovePasswordAsync(user));
                Ensure(await users.UpdateSecurityStampAsync(user));
            }

            Ensure(await users.AddLoginAsync(user, info));
        }

        await signIn.SignInAsync(user, isPersistent: true, info.LoginProvider);
        await http.SignOutAsync(IdentityConstants.ExternalScheme);
        return TypedResults.Redirect("/");
    }

    /// <summary>Conta nova, com o registro de quando e qual versão da política de privacidade a pessoa aceitou.</summary>
    private static AppUser NewUser(string email, TimeProvider clock) => new()
    {
        Id = Guid.CreateVersion7(),
        UserName = email,
        Email = email,
        PrivacyAcceptedAt = clock.GetUtcNow(),
        PrivacyVersion = PrivacyEndpoints.PolicyVersion,
    };

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new DomainException(string.Join(" ", result.Errors.Select(e => e.Description).Distinct()));
        }
    }
}
