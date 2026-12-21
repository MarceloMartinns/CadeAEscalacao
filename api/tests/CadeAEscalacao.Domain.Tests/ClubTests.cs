using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.People;

namespace CadeAEscalacao.Domain.Tests;

public sealed class ClubTests
{
    private static readonly ClubProfile Profile = new(
        "Clube de teste", "Teste", ["#b91c1c", "#111111"], "BR", "Paraná", [Modality.Volleyball, Modality.Futsal], IsPublic: true);

    private readonly Guid _president = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly Club _club;

    public ClubTests()
    {
        _club = Club.Create(Profile, _president);
        _club.AddMember(_member);
    }

    [Fact]
    public void Invitation_IsAcceptedOrDeclinedByThePerson_OrCancelledByTheBoard()
    {
        var (bia, caio, davi) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        Assert.Throws<DomainException>(() => _club.Invite(_member));
        Assert.False(_club.Invite(bia));
        Assert.Throws<DomainException>(() => _club.Invite(bia));
        Assert.Throws<DomainException>(() => _club.AcceptInvitation(caio));

        _club.AcceptInvitation(bia);
        Assert.True(_club.IsMember(bia));
        Assert.Empty(_club.Invitations);

        _club.Invite(caio);
        _club.DeclineInvitation(caio);
        Assert.False(_club.IsMember(caio));
        _club.Invite(caio);
        _club.CancelInvitation(_club.Invitations.Single().Id);
        Assert.Throws<DomainException>(() => _club.AcceptInvitation(caio));

        // Quem já tinha pedido para entrar entra na hora.
        _club.RequestToJoin(davi);
        Assert.True(_club.Invite(davi));
        Assert.True(_club.IsMember(davi));
        Assert.Empty(_club.JoinRequests);
    }

    [Fact]
    public void Profile_IsNormalized_AndLimitsTheModalities()
    {
        Assert.Equal(["#B91C1C", "#111111"], _club.Colors);
        Assert.Equal([Modality.Futsal, Modality.Volleyball], _club.Modalities);

        _club.EnsurePlays(Modality.Futsal);
        Assert.Throws<DomainException>(() => _club.EnsurePlays(Modality.Basketball));
    }

    [Fact]
    public void Profile_InvalidData_Throws()
    {
        ClubProfile[] invalid =
        [
            Profile with { Name = " " },
            Profile with { Nickname = "" },
            Profile with { Colors = [] },
            Profile with { Colors = ["#111111", "#222222", "#333333", "#444444"] },
            Profile with { Colors = ["vermelho"] },
            Profile with { Country = "Brasil" },
            Profile with { Modalities = [] },
        ];

        Assert.All(invalid, profile => Assert.Throws<DomainException>(() => _club.UpdateProfile(profile)));
    }

    [Fact]
    public void ChangeCrest_ReturnsThePreviousOne()
    {
        Assert.Null(_club.ChangeCrest("a.png"));
        Assert.Equal("a.png", _club.ChangeCrest(null));
        Assert.Null(_club.CrestPath);
    }

    [Fact]
    public void ElectAndDismiss_ChangeTheBoard()
    {
        _club.ElectVicePresident(_member);
        Assert.True(_club.IsBoard(_member));

        _club.DismissVicePresident(_member);
        Assert.False(_club.IsBoard(_member));
    }

    [Fact]
    public void SetVicePresidents_ElectsTheListed_AndDismissesTheOthers()
    {
        Guid[] others = [Guid.NewGuid(), Guid.NewGuid()];
        Array.ForEach(others, _club.AddMember);
        _club.ElectVicePresident(_member);

        _club.SetVicePresidents(others);

        Assert.All(others, id => Assert.Equal(ClubRole.VicePresident, _club.RoleOf(id)));
        Assert.Equal(ClubRole.Member, _club.RoleOf(_member));
        Assert.Equal(_president, _club.PresidentId);

        _club.SetVicePresidents([]);
        Assert.All(others, id => Assert.Equal(ClubRole.Member, _club.RoleOf(id)));
    }

    [Fact]
    public void SetVicePresidents_PresidentOrStranger_ThrowsWithoutChanging()
    {
        Assert.Throws<DomainException>(() => _club.SetVicePresidents([_member, _president]));
        Assert.Throws<DomainException>(() => _club.SetVicePresidents([_member, Guid.NewGuid()]));

        Assert.Equal(ClubRole.Member, _club.RoleOf(_member));
    }

    [Fact]
    public void TransferPresidency_KeepsExactlyOnePresident()
    {
        _club.TransferPresidency(_member);

        Assert.Equal(_member, _club.PresidentId);
        Assert.Equal(ClubRole.VicePresident, _club.RoleOf(_president));
    }

    [Fact]
    public void RemoveMember_President_Throws() => Assert.Throws<DomainException>(() => _club.RemoveMember(_president));

    [Fact]
    public void JoinRequest_ApprovedPersonBecomesMember()
    {
        var person = Guid.NewGuid();
        _club.RequestToJoin(person);
        Assert.Throws<DomainException>(() => _club.RequestToJoin(person));

        _club.ApproveJoinRequest(_club.JoinRequests[0].Id);

        Assert.True(_club.IsMember(person));
        Assert.Empty(_club.JoinRequests);
    }

    [Fact]
    public void ReplacePerson_KeepsTheRoleAndDropsTheRequest()
    {
        var account = Guid.NewGuid();
        _club.ElectVicePresident(_member);
        _club.RequestToJoin(account);

        _club.ReplacePerson(_member, account);

        Assert.Equal(ClubRole.VicePresident, _club.RoleOf(account));
        Assert.False(_club.IsMember(_member));
        Assert.Empty(_club.JoinRequests);
    }

    [Fact]
    public void SkillVote_RejectsSelfVoteOutsidersAndInvalidScores()
    {
        var skill = _club.Skills[0].Id;

        Assert.Throws<DomainException>(() => SkillVote.Cast(_club, skill, _member, _member, 5));
        Assert.Throws<DomainException>(() => SkillVote.Cast(_club, skill, Guid.NewGuid(), _member, 5));
        Assert.Throws<DomainException>(() => SkillVote.Cast(_club, skill, _president, _member, 6));
        Assert.Equal(4, SkillVote.Cast(_club, skill, _president, _member, 4).Score);
    }

    [Fact]
    public void Championship_ReplacePerson_KeepsPairAndRotation()
    {
        var championship = Championship.Create(_club.Id, Modality.Futsal, new(
            "Terça", 5, DayOfWeek.Tuesday, null, null, ScoringRule.Default, new(SubstituteOrder.SignUp)));
        championship.AddPlayer(_president, PlayerKind.Regular);
        championship.AddPlayer(_member, PlayerKind.Regular);
        championship.CreatePair(_president, _member);
        var account = Guid.NewGuid();

        championship.ReplacePerson(_member, account);

        Assert.Equal(account, championship.PartnerOf(_president));
        Assert.Equal([_president, account], championship.CoachRotation);
    }

    [Fact]
    public void Championship_PlayerCanBeInOnlyOnePair_AndPositionsMatchTheModality()
    {
        var championship = Championship.Create(_club.Id, Modality.Volleyball, new(
            "Vôlei", 6, DayOfWeek.Friday, null, null, ScoringRule.Default, new(SubstituteOrder.SignUp)));
        Guid[] ids = [_president, _member, Guid.NewGuid()];
        foreach (var id in ids)
        {
            championship.AddPlayer(id, PlayerKind.Regular);
        }

        championship.CreatePair(ids[0], ids[1]);

        Assert.Throws<DomainException>(() => championship.CreatePair(ids[1], ids[2]));
        Assert.Throws<DomainException>(() => championship.UpdatePlayer(ids[0], PlayerKind.Regular, [Position.Goalkeeper], 3));
    }

    [Fact]
    public void Championship_PlayerPutBackInTheRoster_KeepsPositionsAndRating()
    {
        var championship = Championship.Create(_club.Id, Modality.Futsal, new(
            "Terça", 5, DayOfWeek.Tuesday, null, null, ScoringRule.Default, new(SubstituteOrder.SignUp)));
        championship.AddPlayer(_member, PlayerKind.Regular);
        championship.UpdatePlayer(_member, PlayerKind.Regular, [Position.Goalkeeper], 4);

        championship.RemovePlayer(_member);
        championship.AddPlayer(_member, PlayerKind.OccasionalSubstitute);

        var player = championship.GetPlayer(_member);
        Assert.Equal((PlayerKind.OccasionalSubstitute, 4), (player.Kind, player.Rating));
        Assert.Equal([Position.Goalkeeper], player.Positions);
        Assert.Empty(championship.FormerPlayers);
    }

    [Fact]
    public void Championship_WhoComesBack_JoinsAsBefore_ButWithoutThePair()
    {
        var championship = Championship.Create(_club.Id, Modality.Futsal, new(
            "Terça", 5, DayOfWeek.Tuesday, null, null, ScoringRule.Default, new(SubstituteOrder.SignUp)));
        championship.AddPlayer(_member, PlayerKind.Regular);
        championship.AddPlayer(_president, PlayerKind.Regular);
        championship.UpdatePlayer(_member, PlayerKind.Regular, [Position.Goalkeeper], 4);
        championship.CreatePair(_member, _president);

        championship.RemovePlayer(_member);
        Assert.True(championship.Join(_member));
        Assert.False(championship.Join(_member));

        var player = championship.GetPlayer(_member);
        Assert.Equal((PlayerKind.Regular, 4), (player.Kind, player.Rating));
        Assert.Equal([Position.Goalkeeper], player.Positions);
        // Volta para o fim da fila de quem escala, e a dupla fica para a diretoria refazer.
        Assert.Equal([_president, _member], championship.CoachRotation);
        Assert.Null(championship.PartnerOf(_member));
    }

    [Fact]
    public void Championship_NewMember_JoinsAsOccasionalSubstitute_OutOfTheRotation()
    {
        var championship = Championship.Create(_club.Id, Modality.Futsal, new(
            "Terça", 5, DayOfWeek.Tuesday, null, null, ScoringRule.Default, new(SubstituteOrder.SignUp)));

        Assert.True(championship.Join(_member));

        Assert.Equal(PlayerKind.OccasionalSubstitute, championship.GetPlayer(_member).Kind);
        Assert.Empty(championship.CoachRotation);
    }

    [Fact]
    public void Championship_ReplacePerson_MovesTheSavedDataOfWhoLeft()
    {
        var championship = Championship.Create(_club.Id, Modality.Futsal, new(
            "Terça", 5, DayOfWeek.Tuesday, null, null, ScoringRule.Default, new(SubstituteOrder.SignUp)));
        championship.AddPlayer(_member, PlayerKind.FixedSubstitute);
        championship.RemovePlayer(_member);
        var account = Guid.NewGuid();

        championship.ReplacePerson(_member, account);

        Assert.True(championship.Join(account));
        Assert.Equal(PlayerKind.FixedSubstitute, championship.GetPlayer(account).Kind);
    }

    [Fact]
    public void Championship_BecomingSubstituteLeavesTheRotation()
    {
        var championship = Championship.Create(_club.Id, Modality.Futsal, new(
            "Terça", 5, DayOfWeek.Tuesday, null, null, ScoringRule.Default, new(SubstituteOrder.SignUp)));
        championship.AddPlayer(_president, PlayerKind.Regular);
        championship.AddPlayer(_member, PlayerKind.Regular);

        championship.UpdatePlayer(_president, PlayerKind.FixedSubstitute, [], null);

        Assert.Equal([_member], championship.CoachRotation);
    }

    [Fact]
    public void Person_ProfileIsValidated()
    {
        var profile = new PersonProfile("Ana", "Souza", "Aninha", 62.5m, 168, new(1995, 3, 10), Laterality.Right, Laterality.Both, [Modality.Basketball, Modality.Futsal, Modality.Futsal]);
        var today = new DateOnly(2026, 12, 18);

        var person = Person.CreateWithAccount(Guid.NewGuid(), "ana@example.com", profile, today);

        Assert.True(person.HasAccount);
        Assert.Equal([Modality.Futsal, Modality.Basketball], person.Modalities);
        Assert.Equal((30, 31), (person.AgeOn(new(2026, 3, 9)), person.AgeOn(new(2026, 3, 10))));
        Assert.Throws<DomainException>(() => person.UpdateProfile(profile with { Modalities = [] }, today));
        Assert.Throws<DomainException>(() => person.UpdateProfile(profile with { HeightCm = 1 }, today));
        Assert.Throws<DomainException>(() => person.UpdateProfile(profile with { BirthDate = today }, today));
    }
}
