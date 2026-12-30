using CadeAEscalacao.Application.Notifications;
using CadeAEscalacao.Domain.Notifications;
using CadeAEscalacao.Infrastructure.Notifications;

namespace CadeAEscalacao.Api.Endpoints;

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this IEndpointRouteBuilder api)
    {
        var notifications = api.MapGroup("/notifications");
        notifications.MapGet("/", (NotificationService service, CancellationToken ct) => service.GetAsync(ct));
        notifications.MapPut("/preferences/{kind}", (NotificationKind kind, NotificationPreferenceRequest request, NotificationService service, CancellationToken ct) =>
            service.SetPreferenceAsync(kind, request.Enabled, ct));
        notifications.MapPut("/devices", (PushDeviceRequest request, NotificationService service, CancellationToken ct) =>
            service.RegisterDeviceAsync(request, ct));
        // O endereço do aparelho é longo e tem barras: vai no corpo, não na rota.
        notifications.MapPost("/devices/remove", (RemovePushDeviceRequest request, NotificationService service, CancellationToken ct) =>
            service.RemoveDeviceAsync(request.Endpoint, ct));
    }
}

/// <summary>Entrega os avisos gravados: logo que um entra e, de minuto em minuto, os que falharam ou ficaram de antes de a API reiniciar.</summary>
internal sealed partial class NotificationWorker(
    NotificationSignal signal, IServiceScopeFactory scopes, TimeProvider clock, ILogger<NotificationWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                while (await DeliverNextAsync(stoppingToken))
                {
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                LogFailure(e);
            }

            await signal.WaitAsync(Interval, stoppingToken);
        }
    }

    private async Task<bool> DeliverNextAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<NotificationDelivery>().DeliverNextAsync(clock.GetUtcNow().UtcDateTime, ct);
    }

    [LoggerMessage(LogLevel.Error, "Falha ao entregar os avisos. Uma nova tentativa sai em instantes.")]
    private partial void LogFailure(Exception exception);
}
