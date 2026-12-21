using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.People;

namespace CadeAEscalacao.Domain.Tests;

public sealed class ClubTests
{
    private readonly Guid _president = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly Club _club;

    public ClubTests()
    {
        _club = Club.Create("Clube de teste", _president);
        _club.AddMember(_member);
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
