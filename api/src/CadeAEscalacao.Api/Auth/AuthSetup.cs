using System.Security.Claims;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace CadeAEscalacao.Api.Auth;

internal static class AuthSetup
{
    public const string GoogleScheme = "Google";

    /// <summary>
    /// Login por cookie <c>HttpOnly</c>: o JavaScript da página não lê a sessão. <c>SameSite=Lax</c> impede
    /// que outros sites façam mudanças em nome da pessoa.
    /// </summary>
    public static void AddAppAuthentication(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireDigit = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddErrorDescriber<PortugueseIdentityErrors>();
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(2));

        var authentication = services.AddAuthentication(IdentityConstants.ApplicationScheme);
        authentication.AddIdentityCookies();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "cadeaescalacao";
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.SlidingExpiration = true;
            // API não redireciona: devolve o código e o front decide.
            options.Events.OnRedirectToLogin = context => Reply(context.Response, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context => Reply(context.Response, StatusCodes.Status403Forbidden);
        });

        // O botão do Google só aparece quando as credenciais estão nos User Secrets.
        if (configuration["Google:ClientId"] is { Length: > 0 } clientId && configuration["Google:ClientSecret"] is { Length: > 0 } clientSecret)
        {
            authentication.AddGoogle(GoogleScheme, options =>
            {
                options.ClientId = clientId;
                options.ClientSecret = clientSecret;
                options.SignInScheme = IdentityConstants.ExternalScheme;
                options.CallbackPath = "/api/auth/google/signin";
                options.ClaimActions.MapJsonKey("email_verified", "email_verified");
            });
        }

        services.AddAuthorization();
        if (environment.IsDevelopment())
        {
            services.AddSingleton<IEmailSender, ConsoleEmailSender>();
        }
        else
        {
            services.AddSingleton<IEmailSender, MissingEmailSender>();
        }
    }

    private static Task Reply(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }
}

internal sealed class CurrentUser(IHttpContextAccessor accessor, IConfiguration configuration) : ICurrentUser
{
    public Guid UserId => Guid.Parse(Claim(ClaimTypes.NameIdentifier));

    public string Email => Claim(ClaimTypes.Email);

    public bool IsAdmin => configuration["Admin:Email"] is { Length: > 0 } email && string.Equals(email.Trim(), Email, StringComparison.OrdinalIgnoreCase);

    private string Claim(string type) =>
        accessor.HttpContext?.User.FindFirstValue(type) ?? throw new ForbiddenException("Entre na sua conta para continuar.");
}

internal interface IEmailSender
{
    Task SendAsync(string to, string subject, string body);
}

/// <summary>Em desenvolvimento, o e-mail aparece no console da API.</summary>
internal sealed partial class ConsoleEmailSender(ILogger<ConsoleEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body)
    {
        LogEmail(to, subject, body);
        return Task.CompletedTask;
    }

    [LoggerMessage(LogLevel.Information, "E-mail para {To}: {Subject}\n{Body}")]
    private partial void LogEmail(string to, string subject, string body);
}

/// <summary>Fora de desenvolvimento, sem provedor configurado: registra a falha sem expor o link no log.</summary>
internal sealed partial class MissingEmailSender(ILogger<MissingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body)
    {
        LogMissing(subject);
        return Task.CompletedTask;
    }

    [LoggerMessage(LogLevel.Error, "Nenhum serviço de e-mail configurado. Não enviado: {Subject}")]
    private partial void LogMissing(string subject);
}

/// <summary>Só as mensagens do Identity que chegam à tela.</summary>
internal sealed class PortugueseIdentityErrors : IdentityErrorDescriber
{
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "Já existe uma conta com este e-mail.");

    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "Já existe uma conta com este e-mail.");

    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "E-mail inválido.");

    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), "E-mail inválido.");

    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "Link inválido ou vencido. Peça um novo.");

    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), $"A senha precisa ter pelo menos {length} caracteres.");

    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
}
