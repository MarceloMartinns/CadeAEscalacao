using System.Net;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Domain.Notifications;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Logging;

namespace CadeAEscalacao.Infrastructure.Notifications;

/// <summary>
/// Chaves de envio (VAPID). A pública vai para o navegador; a privada assina cada aviso e nunca sai do servidor.
/// O assunto é um endereço do sistema (https://... ou mailto:...), exigido pelos serviços de push.
/// </summary>
public sealed record PushOptions(string? PublicKey, string? PrivateKey, string? Subject)
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(PublicKey) && !string.IsNullOrWhiteSpace(PrivateKey);
}

/// <summary>Manda os avisos pelos serviços de push dos navegadores, cifrados para cada aparelho.</summary>
internal sealed partial class WebPushSender : IPushSender
{
    private readonly PushServiceClient? _client;
    private readonly ILogger<WebPushSender> _logger;

    public WebPushSender(HttpClient http, PushOptions options, ILogger<WebPushSender> logger)
    {
        _logger = logger;
        if (options.IsConfigured)
        {
            PublicKey = options.PublicKey;
            _client = new PushServiceClient(http)
            {
                DefaultAuthentication = new VapidAuthentication(options.PublicKey, options.PrivateKey)
                {
                    Subject = string.IsNullOrWhiteSpace(options.Subject) ? "https://localhost" : options.Subject,
                },
            };
        }
    }

    public string? PublicKey { get; }

    public async Task<PushResult> SendAsync(PushDevice device, string payload, CancellationToken ct)
    {
        if (_client is null)
        {
            return PushResult.Failed;
        }

        var subscription = new PushSubscription { Endpoint = device.Endpoint };
        subscription.SetKey(PushEncryptionKeyName.P256DH, device.P256dh);
        subscription.SetKey(PushEncryptionKeyName.Auth, device.Auth);
        try
        {
            // Um dia para o aparelho aparecer; depois disso o aviso já não interessa.
            await _client.RequestPushMessageDeliveryAsync(subscription, new PushMessage(payload) { TimeToLive = 86_400 }, ct);
            return PushResult.Sent;
        }
        catch (PushServiceClientException e) when (e.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
        {
            return PushResult.Gone;
        }
        catch (Exception e) when (e is PushServiceClientException or HttpRequestException or TaskCanceledException)
        {
            LogFailure(new Uri(device.Endpoint).Host, e.Message);
            return PushResult.Failed;
        }
    }

    [LoggerMessage(LogLevel.Warning, "Aviso não entregue ao serviço de push {Host}: {Reason}")]
    private partial void LogFailure(string host, string reason);
}
