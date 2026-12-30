using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Finance;
using CadeAEscalacao.Domain.Forum;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.Notifications;
using CadeAEscalacao.Domain.People;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Domain.Tests;

/// <summary>O que sobra de quem excluiu a conta em cada parte do sistema.</summary>
public sealed class ForgetTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Bia = Guid.NewGuid();
    private static readonly Guid Caio = Guid.NewGuid();

    [Fact]
    public void Person_LosesEverythingThatIdentifiesHer()
    {
        var person = Person.CreateWithAccount(Guid.NewGuid(), "ana@example.com", new PersonProfile(
            "Ana", "Teste", "Aninha", 60, 165, new DateOnly(1990, 5, 20), Laterality.Right, Laterality.Left,
            [Modality.Futsal], [new(Modality.Futsal, Position.Pivo)]), new DateOnly(2026, 12, 30));
        person.ChangePhoto("users/ana/foto.png");
        person.SetNotification(NotificationKind.VotingOpened, false);

        Assert.Equal("users/ana/foto.png", person.Erase());

        Assert.Equal("Jogador removido", person.DisplayName);
        Assert.False(person.HasAccount || person.HasProfile);
        Assert.True(person is
        {
            LastName: null, Email: null, WeightKg: null, HeightCm: null, BirthDate: null, PreferredFoot: null, PreferredHand: null,
            PhotoPath: null, Modalities: [], Positions: [], MutedNotifications: [],
        });
    }

    [Fact]
    public void Club_ForgetsMembersFormerMembersRequestsAndInvitations()
    {
        var club = TestClub.WithRegulars(Ana, Bia);
        club.RemoveMember(Bia);
        club.RequestToJoin(Caio);

        club.Forget(Ana);
        club.Forget(Bia);
        club.Forget(Caio);

        Assert.False(club.IsMember(Ana));
        Assert.Empty(club.FormerMembers);
        Assert.Empty(club.JoinRequests);
    }

    [Fact]
    public void Club_PresidentNeedsASuccessor_OnlyWhenSomeoneElseHasAnAccount()
    {
        var club = TestClub.WithRegulars(Ana);
        var president = club.PresidentId;

        Assert.False(club.NeedsSuccessorOf(president, new HashSet<Guid> { president }));
        Assert.True(club.NeedsSuccessorOf(president, new HashSet<Guid> { president, Ana }));
        Assert.False(club.NeedsSuccessorOf(Ana, new HashSet<Guid> { president, Ana }));
    }

    [Fact]
    public void Club_WhenTheOnlyAccountLeaves_ClosesItself()
    {
        var club = TestClub.WithRegulars(Ana);
        club.UpdateContact(new("pix@example.com", "ana@example.com", false));
        club.Invite(Bia);
        club.RequestToJoin(Caio);

        club.Forget(club.PresidentId);

        Assert.True(club is { IsPublic: false, PixKey: null, Contact: null, Invitations: [], JoinRequests: [] });
    }

    [Fact]
    public void GameDay_LeavesTheOpenList_ButStaysOnFinishedGames()
    {
        Guid[] regulars = [Ana, Bia, Caio, Guid.NewGuid()];
        var club = TestClub.WithRegulars(regulars);
        var championship = Championship.Create(club, Modality.Futsal, new ChampionshipSettings(
            "Domingo", 2, DayOfWeek.Sunday, null, null, ScoringRule.Default, new(SubstituteOrder.SignUp)));
        championship.AddSeason("2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        championship.CreatePair(club, Ana, Bia);
        var open = GameDay.Open(club, championship, new DateOnly(2026, 12, 27), new HashSet<Guid>(), Ana);
        var finished = GameDay.Import(championship, new DateOnly(2026, 12, 20),
            regulars.Select((id, i) => new ImportedPlayer(id, PlayerKind.Regular, i % 2 == 0 ? Side.A : Side.B)), Ana, 1, null);

        open.Forget(Bia);
        Assert.Null(open.PartnerEntryId);
        Assert.NotNull(open.CoachEntryId);
        open.Forget(Ana);
        finished.Forget(Ana);

        Assert.Null(open.CoachEntryId);
        Assert.Equal(2, open.Entries.Count);
        Assert.NotNull(finished.FindByPerson(Ana));
    }

    [Fact]
    public void Friendly_LeavesOnlyTheOpenList()
    {
        var club = TestClub.WithRegulars(Ana);
        FriendlySettings settings = new(Modality.Futsal, Now.AddDays(1), null, null);
        var open = Friendly.AgainstUnregistered(club.Id, "Rivais", settings);
        var finished = Friendly.AgainstUnregistered(club.Id, "Rivais", settings);
        open.SetAttendance(club, Ana, true);
        finished.SetAttendance(club, Ana, true);
        finished.RegisterResult(1, 0);

        open.Forget(Ana);
        finished.Forget(Ana);

        Assert.Empty(open.Entries);
        Assert.Single(finished.Entries);
    }

    [Fact]
    public void Topic_ErasesOnlyHerTexts()
    {
        var club = TestClub.WithRegulars(Ana, Bia);
        var topic = Topic.Create(club, Ana, "Churrasco na minha casa", "Rua das Flores", ["Sábado", "Domingo"], Now);
        topic.Vote(club, Bia, topic.Options[1].Id);
        topic.Comment(club, Ana, "Levem gelo", Now);
        topic.Comment(club, Bia, "Eu levo", Now.AddMinutes(1));

        topic.EraseTextsOf(Ana);

        Assert.Equal((Topic.RemovedText, null), (topic.Title, topic.Body));
        Assert.Equal(["Opção 1", "Opção 2"], topic.Options.Select(o => o.Text));
        Assert.Equal([Topic.RemovedText, "Eu levo"], topic.Comments.Select(c => c.Text));
        Assert.Single(topic.Votes);
    }

    [Fact]
    public void Ledger_KeepsTheAmountWithoutTheNote()
    {
        var entry = LedgerEntry.Create(TestClub.WithRegulars(Ana), Ana, LedgerKind.Payment, 50, new DateOnly(2026, 12, 1), "Pix da Ana");
        entry.EraseNote();
        Assert.True(entry is { Amount: 50, Note: null });
    }

    [Fact]
    public void Tournament_TheOldestOrganizerTakesOver()
    {
        var tournament = Open(TournamentKind.Individual);
        tournament.AddOrganizer(Bia);
        tournament.Enter(Ana, null);
        Assert.False(tournament.DependsOn(Ana));

        tournament.Forget(Ana);

        Assert.Equal((Bia, true), (tournament.CreatorId, tournament.IsPublic));
        Assert.Empty(tournament.Entrants);
    }

    [Fact]
    public void Tournament_WithoutOrganizers_LeavesTheSearch()
    {
        var tournament = Open(TournamentKind.Teams);
        Assert.True(tournament.DependsOn(Ana));

        tournament.Forget(Ana);

        Assert.True(tournament is { CreatorId: null, IsPublic: false, Organizers: [] });
    }

    [Fact]
    public void Tournament_AfterTheDraw_KeepsPlayersAndTeams()
    {
        var tournament = Open(TournamentKind.Teams);
        tournament.AddOrganizer(Caio);
        var mine = tournament.Enter(Ana, new TeamSheet("Raios", "#6D28D9", [Ana, Bia], []));
        var other = tournament.AddTeam(new TeamSheet("Trovões", "#166534", [], ["Zeca"]));
        tournament.Start([mine.Id, other.Id]);

        tournament.Forget(Ana);

        Assert.Null(mine.PersonId);
        Assert.Equal(2, tournament.PlayersOf(mine.Id).Count());
        Assert.Equal(2, tournament.Entrants.Count);
    }

    private static Tournament Open(TournamentKind kind) => Tournament.CreateOpen(Ana, kind, Modality.Futsal, null, new TournamentSettings(
        "Copa de teste", TournamentFormat.League, ScoringRule.Default, new DateOnly(2026, 8, 1), new DateOnly(2026, 11, 30), IsPublic: true));
}
