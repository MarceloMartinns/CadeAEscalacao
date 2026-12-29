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
    public void Sections_StartOn_AndEachOneIsTurnedOffAndOnByItself()
    {
        Assert.Empty(_club.HiddenSections);

        _club.SetSection(ClubSection.Bets, false);
        _club.SetSection(ClubSection.Bets, false);
        _club.SetSection(ClubSection.Records, false);
        Assert.Equal([ClubSection.Bets, ClubSection.Records], _club.HiddenSections);

        _club.SetSection(ClubSection.Bets, true);
        Assert.Equal([ClubSection.Records], _club.HiddenSections);
        Assert.Throws<DomainException>(() => _club.SetSection((ClubSection)99, false));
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

    private Championship Tuesday() => Championship.Create(_club, Modality.Futsal, new(
        "Terça", 5, DayOfWeek.Tuesday, null, null, ScoringRule.Default, new(SubstituteOrder.SignUp)));

    private static readonly SportPosition Keeper = new(Modality.Futsal, Position.Goalkeeper);
    private static readonly SportPosition Libero = new(Modality.Volleyball, Position.Libero);

    [Fact]
    public void Positions_ThePersonsChoiceComesFirst_AndTheBoardsFillsTheOtherSports()
    {
        SportPosition pivo = new(Modality.Futsal, Position.Pivo);
        var profile = new PersonProfile("Ana", "Souza", null, 62, 168, new(1995, 3, 10), Laterality.Right, Laterality.Right, [Modality.Futsal], []);
        var today = new DateOnly(2026, 12, 18);
        var person = Person.CreateWithAccount(Guid.NewGuid(), "ana@example.com", profile, today);
        _club.UpdateMember(_member, PlayerKind.Regular, [Keeper, Libero], null);
        var member = _club.GetMember(_member);
        Modality[] both = [Modality.Futsal, Modality.Volleyball];
        Assert.Equal([Keeper, Libero], member.PositionsOf(person, both));

        person.UpdateProfile(profile with { Positions = [pivo] }, today);
        Assert.Equal([pivo, Libero], member.PositionsOf(person, both));
        Assert.Equal([pivo], member.PositionsOf(person, [Modality.Futsal]));
    }

    [Fact]
    public void Members_StartAsOccasionalSubstitutes_AndTheBoardChangesKindPositionsAndRating()
    {
        Assert.All(_club.Members, m => Assert.Equal(PlayerKind.OccasionalSubstitute, m.Kind));

        _club.UpdateMember(_member, PlayerKind.FixedSubstitute, [Keeper, Keeper, Libero], 4);

        var member = _club.GetMember(_member);
        Assert.Equal((PlayerKind.FixedSubstitute, 4), (member.Kind, member.Rating));
        Assert.Equal([Keeper, Libero], member.Positions);
        // Sem posições no pedido, ficam as que estão.
        _club.UpdateMember(_member, PlayerKind.Regular, null, 4);
        Assert.Equal([Keeper, Libero], member.Positions);
        // O clube não joga basquete, a nota vai até 5 e só membro tem tipo.
        Assert.Throws<DomainException>(() => _club.UpdateMember(_member, PlayerKind.Regular, [new(Modality.Basketball, Position.PointGuard)], null));
        Assert.Throws<DomainException>(() => _club.UpdateMember(_member, PlayerKind.Regular, [new(Modality.Futsal, Position.Libero)], null));
        Assert.Throws<DomainException>(() => _club.UpdateMember(_member, PlayerKind.Regular, [], 6));
        Assert.Throws<DomainException>(() => _club.UpdateMember(Guid.NewGuid(), PlayerKind.Regular, [], null));

        _club.UpdateProfile(Profile with { Modalities = [Modality.Futsal] });
        Assert.Equal([Keeper], member.Positions);
    }

    [Fact]
    public void SetRegulars_WhoIsLeftOutBecomesSubstitute_AndFixedSubstitutesStayAsTheyAre()
    {
        var @fixed = _club.Add(PlayerKind.FixedSubstitute);
        _club.UpdateMember(_president, PlayerKind.Regular, [], null);

        _club.SetRegulars([_member]);

        Assert.Equal(PlayerKind.OccasionalSubstitute, _club.GetMember(_president).Kind);
        Assert.Equal(PlayerKind.Regular, _club.GetMember(_member).Kind);
        Assert.Equal(PlayerKind.FixedSubstitute, _club.GetMember(@fixed).Kind);
        Assert.Throws<DomainException>(() => _club.SetRegulars([Guid.NewGuid()]));
    }

    [Fact]
    public void WhoLeavesTheClubAndComesBack_KeepsKindPositionsAndRating_ButNotThePair()
    {
        _club.SetRegulars([_member, _president]);
        _club.UpdateMember(_member, PlayerKind.Regular, [Keeper], 4);
        var championship = Tuesday();
        championship.CreatePair(_club, _member, _president);

        _club.RemoveMember(_member);
        championship.FollowMembers(_club);
        Assert.Equal([_president], championship.CoachRotation);
        Assert.Null(championship.PartnerOf(_president));

        _club.AddMember(_member);
        championship.FollowMembers(_club);

        var member = _club.GetMember(_member);
        Assert.Equal((PlayerKind.Regular, 4), (member.Kind, member.Rating));
        Assert.Equal([Keeper], member.Positions);
        Assert.Empty(_club.FormerMembers);
        // Volta para o fim da fila de quem escala, e a dupla fica para a diretoria refazer.
        Assert.Equal([_president, _member], championship.CoachRotation);
        Assert.Null(championship.PartnerOf(_member));
    }

    [Fact]
    public void ReplacePerson_KeepsWhatTheRecordWithoutAccountHas_InTheClubAndInTheChampionship()
    {
        var account = Guid.NewGuid();
        _club.AddMember(account);
        _club.RemoveMember(account);
        _club.SetRegulars([_president, _member]);
        var championship = Tuesday();
        championship.CreatePair(_club, _president, _member);

        _club.ReplacePerson(_member, account);
        championship.ReplacePerson(_member, account);

        Assert.Equal(PlayerKind.Regular, _club.GetMember(account).Kind);
        Assert.Empty(_club.FormerMembers);
        Assert.Equal(account, championship.PartnerOf(_president));
        Assert.Equal([_president, account], championship.CoachRotation);
    }

    [Fact]
    public void Championship_MemberCanBeInOnlyOnePair_AndOutsidersInNone()
    {
        var third = _club.Add(PlayerKind.Regular);
        var championship = Tuesday();

        championship.CreatePair(_club, _president, _member);

        Assert.Throws<DomainException>(() => championship.CreatePair(_club, _member, third));
        Assert.Throws<DomainException>(() => championship.CreatePair(_club, third, Guid.NewGuid()));
        Assert.Throws<DomainException>(() => Championship.Create(_club, Modality.Basketball, new(
            "Basquete", 5, DayOfWeek.Friday, null, null, ScoringRule.Default, new(SubstituteOrder.SignUp))));
    }

    [Fact]
    public void Championship_RotationFollowsTheRegularsOfTheClub()
    {
        _club.SetRegulars([_president]);
        var championship = Tuesday();
        Assert.Equal([_president], championship.CoachRotation);

        _club.UpdateMember(_member, PlayerKind.Regular, [], null);
        championship.FollowMembers(_club);
        championship.CompleteCoachTurn(_president);
        Assert.Equal([_member, _president], championship.CoachRotation);

        _club.UpdateMember(_member, PlayerKind.FixedSubstitute, [], null);
        championship.FollowMembers(_club);
        Assert.Equal([_president], championship.CoachRotation);
    }

    [Fact]
    public void Person_ProfileIsValidated()
    {
        var profile = new PersonProfile("Ana", "Souza", "Aninha", 62.5m, 168, new(1995, 3, 10), Laterality.Right, Laterality.Both, [Modality.Basketball, Modality.Futsal, Modality.Futsal], [Keeper, Keeper]);
        var today = new DateOnly(2026, 12, 18);

        var person = Person.CreateWithAccount(Guid.NewGuid(), "ana@example.com", profile, today);

        Assert.True(person.HasAccount);
        Assert.Equal([Modality.Futsal, Modality.Basketball], person.Modalities);
        Assert.Equal((30, 31), (person.AgeOn(new(2026, 3, 9)), person.AgeOn(new(2026, 3, 10))));
        Assert.Equal([Keeper], person.Positions);
        // Posição de modalidade que a pessoa não joga, ou que não existe na modalidade.
        Assert.Throws<DomainException>(() => person.UpdateProfile(profile with { Positions = [Libero] }, today));
        Assert.Throws<DomainException>(() => person.UpdateProfile(profile with { Positions = [new(Modality.Futsal, Position.CenterForward)] }, today));
        Assert.Throws<DomainException>(() => person.UpdateProfile(profile with { Modalities = [] }, today));
        Assert.Throws<DomainException>(() => person.UpdateProfile(profile with { HeightCm = 1 }, today));
        Assert.Throws<DomainException>(() => person.UpdateProfile(profile with { BirthDate = today }, today));
    }
}
