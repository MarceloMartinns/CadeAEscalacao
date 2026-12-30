using System.Globalization;
using System.Text.Json;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Notifications;

namespace CadeAEscalacao.Application.Notifications;

/// <summary>Chaves que o navegador entrega junto com o endereço do aparelho.</summary>
public sealed record PushKeys(string P256dh, string Auth);

/// <summary>A inscrição do navegador, no formato do <c>PushSubscription.toJSON()</c>.</summary>
public sealed record PushDeviceRequest(string Endpoint, PushKeys Keys);

public sealed record RemovePushDeviceRequest(string Endpoint);

public sealed record NotificationPreference(NotificationKind Kind, bool Enabled);

public sealed record NotificationPreferenceRequest(bool Enabled);

/// <param name="PublicKey">Chave pública de envio. Nula quando o servidor não tem as chaves: aí não há avisos.</param>
public sealed record NotificationSettings(string? PublicKey, IReadOnlyList<NotificationPreference> Preferences);

/// <summary>Aviso a mandar para os aparelhos das pessoas.</summary>
/// <param name="Url">Tela que abre ao tocar no aviso.</param>
public sealed record Notification(IReadOnlyCollection<Guid> PersonIds, NotificationKind Kind, string Title, string Body, string Url)
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Data como aparece nos avisos: "domingo, 27/12".</summary>
    public static string DateText(DateOnly date) => date.ToString("dddd, dd/MM", PtBr);
}

/// <summary>Cada pessoa escolhe os avisos que quer e cadastra os aparelhos em que quer recebê-los.</summary>
public sealed class NotificationService(
    ClubAccess access, IPersonRepository people, IPushDeviceRepository devices, IPushSender sender, IUnitOfWork unitOfWork)
{
    public async Task<NotificationSettings> GetAsync(CancellationToken ct)
    {
        var me = await people.GetAsync(await access.MyIdAsync(ct), ct);
        return new NotificationSettings(
            sender.PublicKey,
            [.. Enum.GetValues<NotificationKind>().Select(kind => new NotificationPreference(kind, me.Wants(kind)))]);
    }

    public async Task SetPreferenceAsync(NotificationKind kind, bool enabled, CancellationToken ct)
    {
        var me = await people.GetAsync(await access.MyIdAsync(ct), ct);
        me.SetNotification(kind, enabled);
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>Cadastra o aparelho. Se outra pessoa usava o mesmo navegador, os avisos passam a ser de quem está entrando.</summary>
    public async Task RegisterDeviceAsync(PushDeviceRequest request, CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        if (await devices.FindByEndpointAsync(request.Endpoint, ct) is { } device)
        {
            device.Renew(me, request.Keys.P256dh, request.Keys.Auth);
        }
        else
        {
            devices.Add(PushDevice.Register(me, request.Endpoint, request.Keys.P256dh, request.Keys.Auth));
        }

        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>Para de mandar avisos a este aparelho, por exemplo ao sair da conta.</summary>
    public async Task RemoveDeviceAsync(string endpoint, CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        if (await devices.FindByEndpointAsync(endpoint, ct) is { } device && device.PersonId == me)
        {
            devices.Remove(device);
            await unitOfWork.SaveAsync(ct);
        }
    }
}

/// <summary>Um aviso no banco para cada pessoa. Sem as chaves de envio, não guarda nada.</summary>
public sealed class NotificationQueue(IQueuedNotificationRepository queue, IPushSender sender, TimeProvider clock) : INotificationQueue
{
    public void Enqueue(Notification notification)
    {
        if (sender.PublicKey is null)
        {
            return;
        }

        foreach (var personId in notification.PersonIds.Distinct())
        {
            queue.Add(QueuedNotification.Create(
                personId, notification.Kind, notification.Title, notification.Body, notification.Url, clock.GetUtcNow().UtcDateTime));
        }
    }
}

/// <summary>Entrega os avisos da fila. Roda fora da requisição, para quem agiu não esperar pelo envio.</summary>
public sealed class NotificationDelivery(
    IQueuedNotificationRepository queue, IPersonRepository people, IPushDeviceRepository devices, IPushSender sender, IUnitOfWork unitOfWork)
{
    /// <summary>Tempo de sobra para mandar a todos os aparelhos de uma pessoa.</summary>
    private static readonly TimeSpan Reservation = TimeSpan.FromMinutes(5);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Manda o próximo aviso vencido. O aparelho que falhar ganha uma tentativa só dele, mais tarde.</summary>
    /// <returns><c>false</c> quando não há mais nada para mandar agora.</returns>
    public async Task<bool> DeliverNextAsync(DateTime now, CancellationToken ct)
    {
        if (await queue.ClaimNextAsync(now, now + Reservation, ct) is not { } notification)
        {
            return false;
        }

        if (!notification.IsStale(now) && (await people.GetAsync(notification.PersonId, ct)).Wants(notification.Kind))
        {
            await SendAsync(notification, now, ct);
        }

        queue.Remove(notification);
        await unitOfWork.SaveAsync(ct);
        return true;
    }

    private async Task SendAsync(QueuedNotification notification, DateTime now, CancellationToken ct)
    {
        // Se o mesmo aviso sair duas vezes, a etiqueta faz o segundo ficar no lugar do primeiro.
        var payload = JsonSerializer.Serialize(new { notification.Title, notification.Body, notification.Url, Tag = notification.Id }, Json);
        foreach (var device in (await devices.ListByPeopleAsync([notification.PersonId], ct)).Where(d => notification.DeviceId is null || d.Id == notification.DeviceId))
        {
            switch (await sender.SendAsync(device, payload, ct))
            {
                case PushResult.Gone:
                    // O aparelho desinstalou o app ou tirou a permissão: o endereço não serve mais.
                    devices.Remove(device);
                    break;
                case PushResult.Failed when notification.RetryFor(device.Id, now) is { } retry:
                    queue.Add(retry);
                    break;
            }
        }
    }
}
