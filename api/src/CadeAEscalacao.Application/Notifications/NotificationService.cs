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

/// <summary>Entrega os avisos da fila. Roda fora da requisição, para quem agiu não esperar pelo envio.</summary>
public sealed class NotificationDelivery(IPersonRepository people, IPushDeviceRepository devices, IPushSender sender, IUnitOfWork unitOfWork)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task DeliverAsync(Notification notification, CancellationToken ct)
    {
        if (sender.PublicKey is null || notification.PersonIds.Count == 0)
        {
            return;
        }

        var wanted = (await people.ListAsync(notification.PersonIds, ct))
            .Where(p => p.Wants(notification.Kind)).Select(p => p.Id).ToList();
        var payload = JsonSerializer.Serialize(new { notification.Title, notification.Body, notification.Url }, Json);
        var removed = false;
        foreach (var device in await devices.ListByPeopleAsync(wanted, ct))
        {
            // O aparelho desinstalou o app ou tirou a permissão: o endereço não serve mais.
            if (await sender.SendAsync(device, payload, ct) == PushResult.Gone)
            {
                devices.Remove(device);
                removed = true;
            }
        }

        if (removed)
        {
            await unitOfWork.SaveAsync(ct);
        }
    }
}
