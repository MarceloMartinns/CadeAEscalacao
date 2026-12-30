using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using CadeAEscalacao.Api.Auth;
using CadeAEscalacao.Api.Common;
using CadeAEscalacao.Api.Endpoints;
using CadeAEscalacao.Application;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Infrastructure;
using CadeAEscalacao.Infrastructure.Notifications;
using CadeAEscalacao.Infrastructure.Storage;
using FluentValidation;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Default nos User Secrets (veja o README).");

builder.Services.AddApplication();
// Os validadores deste projeto são internos, e o FluentValidation pula os internos se não for avisado.
builder.Services.AddValidatorsFromAssemblyContaining<Program>(includeInternalTypes: true);
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddImageStorage(new SupabaseOptions(builder.Configuration["Supabase:Url"], builder.Configuration["Supabase:SecretKey"]));
builder.Services.AddPush(new PushOptions(
    builder.Configuration["Push:PublicKey"], builder.Configuration["Push:PrivateKey"], builder.Configuration["Push:Subject"] ?? builder.Configuration["SiteUrl"]));
builder.Services.AddSingleton<NotificationQueue>();
builder.Services.AddSingleton<INotificationQueue>(sp => sp.GetRequiredService<NotificationQueue>());
builder.Services.AddHostedService<NotificationWorker>();
builder.Services.AddAppAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    // Campo obrigatório ausente ou nulo vira 400, sem precisar checar em cada caso de uso.
    options.SerializerOptions.RespectNullableAnnotations = true;
    options.SerializerOptions.RespectRequiredConstructorParameters = true;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthEndpoints.RateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapPrivacyPolicy();
var api = app.MapGroup("/api").RequireAuthorization().AddEndpointFilter<ValidationFilter>();
api.MapProfileEndpoints();
api.MapPersonalDataEndpoints();
api.MapClubEndpoints();
api.MapFriendlyEndpoints();
api.MapChampionshipEndpoints();
api.MapGameDayEndpoints();
api.MapTournamentEndpoints();
api.MapNotificationEndpoints();
api.MapClubLifeEndpoints();
api.MapFinanceEndpoints();

await app.RunAsync();
