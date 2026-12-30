using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Notifications;
using CadeAEscalacao.Domain.People;

namespace CadeAEscalacao.Domain.Tests;

public sealed class NotificationTests
{
    [Fact]
    public void PushDevice_OnlyAcceptsSecureAddresses_AndChangesOwnerWhenSomeoneElseSignsIn()
    {
        Assert.Throws<DomainException>(() => PushDevice.Register(Guid.NewGuid(), "http://push.example.com/a", "chave", "segredo"));
        Assert.Throws<DomainException>(() => PushDevice.Register(Guid.NewGuid(), "não é endereço", "chave", "segredo"));
        Assert.Throws<DomainException>(() => PushDevice.Register(Guid.NewGuid(), "https://push.example.com/a", " ", "segredo"));

        var device = PushDevice.Register(Guid.NewGuid(), "https://push.example.com/a", "chave", "segredo");
        var other = Guid.NewGuid();
        device.Renew(other, "nova", "outro");

        Assert.Equal((other, "nova", "outro"), (device.PersonId, device.P256dh, device.Auth));
    }

    [Fact]
    public void Person_StartsWithEveryNotification_AndTurnsEachOnAndOff()
    {
        var person = Person.CreateWithoutAccount("Zeca");
        Assert.All(Enum.GetValues<NotificationKind>(), kind => Assert.True(person.Wants(kind)));

        person.SetNotification(NotificationKind.VotingOpened, false);
        person.SetNotification(NotificationKind.VotingOpened, false);
        Assert.False(person.Wants(NotificationKind.VotingOpened));
        Assert.Equal([NotificationKind.VotingOpened], person.MutedNotifications);

        person.SetNotification(NotificationKind.VotingOpened, true);
        Assert.True(person.Wants(NotificationKind.VotingOpened));
        Assert.Empty(person.MutedNotifications);
    }
}

public sealed class QueuedNotificationTests
{
    private static readonly DateTime Now = new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void QueuedNotification_StartsReady_AndExpiresAfterADay()
    {
        var notification = QueuedNotification.Create(Guid.NewGuid(), NotificationKind.VotingOpened, "Título", "Texto", "/", Now);

        Assert.Equal((Now, 0, null), (notification.DueAt, notification.Attempts, notification.DeviceId));
        Assert.False(notification.IsStale(Now.AddHours(24)));
        Assert.True(notification.IsStale(Now.AddHours(25)));

        // A nova tentativa é só para o aparelho que falhou e não renova o prazo.
        var device = Guid.NewGuid();
        var retry = notification.RetryFor(device, Now.AddHours(23))!;
        Assert.Equal((device, Now.AddHours(23).AddMinutes(1), "Título"), (retry.DeviceId!.Value, retry.DueAt, retry.Title));
        Assert.True(retry.IsStale(Now.AddHours(25)));
    }
}
