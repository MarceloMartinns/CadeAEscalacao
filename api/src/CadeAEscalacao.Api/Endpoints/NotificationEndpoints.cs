using System.Threading.Channels;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Notifications;
using CadeAEscalacao.Domain.Notifications;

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

/// <summary>Fila em memória dos avisos: quem agiu recebe a resposta sem esperar o envio.</summary>
internal sealed class NotificationQueue : INotificationQueue
{
    private readonly Channel<Notification> _channel = Channel.CreateUnbounded<Notification>(new() { SingleReader = true });

    public ChannelReader<Notification> Reader => _channel.Reader;

    public void Enqueue(Notification notification) => _channel.Writer.TryWrite(notification);
}

/// <summary>Entrega os avisos da fila, um de cada vez. Um erro num aviso não para os outros.</summary>
internal sealed partial class NotificationWorker(NotificationQueue queue, IServiceScopeFactory scopes, ILogger<NotificationWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var notification in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<NotificationDelivery>().DeliverAsync(notification, stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                LogFailure(notification.Kind, e);
            }
        }
    }

    [LoggerMessage(LogLevel.Error, "Falha ao entregar o aviso {Kind}.")]
    private partial void LogFailure(NotificationKind kind, Exception exception);
}
