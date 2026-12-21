using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;

namespace CadeAEscalacao.Domain.Tests;

public sealed class FriendlyTests
{
    private static readonly DateTimeOffset Date = new(2027, 1, 10, 9, 0, 0, TimeSpan.FromHours(-3));

    private static readonly FriendlySettings Free = new(Modality.Futsal, Date, "Quadra 1", null);

    /// <summary>Clube de futebol 7 com o presidente e mais três membros.</summary>
    private static (Club Club, Guid[] Members) NewClub()
    {
        var president = Guid.NewGuid();
        var club = Club.Create(new("Clube", "Clube", ["#166534"], "BR", null, [Modality.Football7], IsPublic: true), president);
        Guid[] others = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        foreach (var id in others)
        {
            club.AddMember(id);
        }

        return (club, [president, .. others]);
    }

    [Fact]
    public void AgainstARegisteredClub_NeedsAcceptance_AndAgainAfterChangingTheDate()
    {
        var (club, _) = NewClub();
        var (rival, _) = NewClub();
        Assert.Equal(FriendlyStatus.Scheduled, Friendly.AgainstUnregistered(club.Id, "Time do bairro", Free).Status);
        Assert.Throws<DomainException>(() => Friendly.AgainstUnregistered(club.Id, " ", Free));
        Assert.Throws<DomainException>(() => Friendly.AgainstClub(club.Id, club.Id, Free));

        var friendly = Friendly.AgainstClub(club.Id, rival.Id, Free);
        Assert.Throws<DomainException>(() => friendly.RegisterResult(1, 0));
        friendly.Answer(accept: true);
        friendly.Update(null, Free with { MaxPlayers = 10 });
        Assert.Equal(FriendlyStatus.Scheduled, friendly.Status);
        friendly.Update(null, Free with { PlaysAt = Date.AddDays(1) });
        Assert.Equal(FriendlyStatus.Proposed, friendly.Status);

        friendly.Answer(accept: true);
        friendly.RegisterResult(1, 0);
        Assert.Throws<DomainException>(() => friendly.Update(null, Free));
        Assert.Throws<DomainException>(friendly.Cancel);
    }

    [Fact]
    public void List_FillsTheSpotsInOrder_AndTheNextGetsTheSpotOfWhoLeaves()
    {
        var (club, m) = NewClub();
        var friendly = Friendly.AgainstUnregistered(club.Id, "Time do bairro", Free with { MaxPlayers = 2 });
        foreach (var id in m.Take(3))
        {
            friendly.SetAttendance(club, id, isGoing: true);
        }

        // Repetir a resposta não faz perder o lugar.
        friendly.SetAttendance(club, m[0], isGoing: true);
        Assert.Equal([m[0], m[1]], friendly.ListOf(club.Id).Going);
        Assert.Equal([m[2]], friendly.ListOf(club.Id).Waiting);

        friendly.SetAttendance(club, m[0], isGoing: false);
        Assert.Equal([m[1], m[2]], friendly.ListOf(club.Id).Going);
        Assert.Equal([m[0]], friendly.ListOf(club.Id).NotGoing);

        // Quem volta vai para o fim; sem limite, todos entram.
        friendly.SetAttendance(club, m[0], isGoing: true);
        Assert.Equal([m[0]], friendly.ListOf(club.Id).Waiting);
        friendly.Update("Time do bairro", Free);
        Assert.Equal([m[1], m[2], m[0]], friendly.ListOf(club.Id).Going);
    }

    [Fact]
    public void List_OnlyForMembers_InOneClub_WhileTheFriendlyIsOpen()
    {
        var (club, m) = NewClub();
        var (rival, _) = NewClub();
        rival.AddMember(m[1]);
        var friendly = Friendly.AgainstClub(club.Id, rival.Id, Free);

        Assert.Throws<DomainException>(() => friendly.SetAttendance(club, Guid.NewGuid(), isGoing: true));
        Assert.Throws<DomainException>(() => friendly.SetAttendance(rival, m[1], isGoing: true));
        friendly.Answer(accept: true);
        friendly.SetAttendance(club, m[1], isGoing: true);
        Assert.Throws<DomainException>(() => friendly.SetAttendance(rival, m[1], isGoing: true));
        friendly.SetAttendance(club, m[1], isGoing: false);
        friendly.SetAttendance(rival, m[1], isGoing: true);
        Assert.Equal([m[1]], friendly.ListOf(rival.Id).Going);
        Assert.Empty(friendly.ListOf(club.Id).NotGoing);

        friendly.Cancel();
        Assert.Throws<DomainException>(() => friendly.SetAttendance(club, m[0], isGoing: true));
    }

    [Fact]
    public void ReplacePerson_KeepsThePlaceInTheList()
    {
        var (club, m) = NewClub();
        var friendly = Friendly.AgainstUnregistered(club.Id, "Time do bairro", Free);
        friendly.SetAttendance(club, m[0], isGoing: true);
        friendly.SetAttendance(club, m[1], isGoing: true);
        var account = Guid.NewGuid();

        friendly.ReplacePerson(m[0], account);
        Assert.Equal([account, m[1]], friendly.ListOf(club.Id).Going);
        // Se os dois já responderam, fica só um.
        friendly.ReplacePerson(m[1], account);
        Assert.Equal([account], friendly.ListOf(club.Id).Going);
    }
}
