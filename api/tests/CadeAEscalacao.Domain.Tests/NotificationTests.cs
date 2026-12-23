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
