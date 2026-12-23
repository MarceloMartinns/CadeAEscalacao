using CadeAEscalacao.Domain.Bets;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Forum;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.Records;

namespace CadeAEscalacao.Domain.Tests;

/// <summary>Resenha, apostas e recordes.</summary>
public sealed class ClubLifeTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private static (Club Club, Guid President, Guid Member, Guid Outsider) NewClub()
    {
        var president = Guid.NewGuid();
        var member = Guid.NewGuid();
        var club = Club.Create(new("Clube", "Clube", ["#166534"], "BR", null, [Modality.Futsal], IsPublic: true), president);
        club.AddMember(member);
        return (club, president, member, Guid.NewGuid());
    }

    [Fact]
    public void Topic_PollNeedsTwoDifferentOptions_AndOnlyMembersTakePart()
    {
        var (club, _, member, outsider) = NewClub();

        Assert.Throws<DomainException>(() => Topic.Create(club, member, "Melhor camisa?", null, ["Verde"], Now));
        Assert.Throws<DomainException>(() => Topic.Create(club, member, "Melhor camisa?", null, ["Verde", "verde"], Now));
        Assert.Throws<DomainException>(() => Topic.Create(club, member, "Melhor camisa?", null, [.. Enumerable.Range(1, 11).Select(i => $"Opção {i}")], Now));
        Assert.Throws<DomainException>(() => Topic.Create(club, outsider, "Oi", null, [], Now));

        // Opções em branco são ignoradas: sobra um tópico sem enquete.
        var plain = Topic.Create(club, member, "  Churrasco no sábado  ", "  ", ["", " "], Now);
        Assert.Equal(("Churrasco no sábado", null, false), (plain.Title, plain.Body, plain.IsPoll));
    }

    [Fact]
    public void Topic_EachMemberHasOneVote_ThatCanChange()
    {
        var (club, president, member, outsider) = NewClub();
        var topic = Topic.Create(club, member, "Melhor camisa?", "Para 2027", ["Verde", "Branca"], Now);
        var (green, white) = (topic.Options[0].Id, topic.Options[1].Id);

        topic.Vote(club, member, green);
        topic.Vote(club, president, green);
        topic.Vote(club, member, white);

        Assert.Equal([(member, white), (president, green)], topic.Votes.Select(v => (v.PersonId, v.OptionId)));
        Assert.Throws<DomainException>(() => topic.Vote(club, outsider, green));
        Assert.Throws<DomainException>(() => topic.Vote(club, member, Guid.NewGuid()));
        Assert.Throws<DomainException>(() => Topic.Create(club, member, "Sem enquete", null, [], Now).Vote(club, member, green));
    }

    [Fact]
    public void Topic_LikesDoNotRepeat_AndGoAwayWithTheComment()
    {
        var (club, president, member, _) = NewClub();
        var topic = Topic.Create(club, president, "Jogo de domingo", null, [], Now);
        var comment = topic.Comment(club, member, "Bora!", Now.AddHours(1));

        topic.Like(club, member, null, true);
        topic.Like(club, member, null, true);
        topic.Like(club, president, comment, true);
        Assert.Equal(2, topic.Likes.Count);
        Assert.Equal(Now.AddHours(1), topic.LastActivityAt);

        topic.Like(club, member, null, false);
        Assert.Equal(comment, Assert.Single(topic.Likes).CommentId);

        topic.RemoveComment(club, member, comment);
        Assert.Empty(topic.Comments);
        Assert.Empty(topic.Likes);
    }

    [Fact]
    public void Topic_CommentsAreDeletedByTheirAuthorOrTheBoard()
    {
        var (club, president, member, _) = NewClub();
        var other = Guid.NewGuid();
        club.AddMember(other);
        var topic = Topic.Create(club, member, "Jogo de domingo", null, [], Now);
        var mine = topic.Comment(club, member, "Vou", Now);
        var theirs = topic.Comment(club, other, "Não vou", Now);

        Assert.Throws<DomainException>(() => topic.RemoveComment(club, member, theirs));
        topic.RemoveComment(club, president, theirs);
        topic.RemoveComment(club, member, mine);

        Assert.Empty(topic.Comments);
        Assert.True(Topic.CanModerate(club, president, member));
        Assert.False(Topic.CanModerate(club, other, member));
    }

    [Fact]
    public void Record_MarkIsOfAMember_AndKeepsItAfterTheyLeave()
    {
        var (club, _, member, outsider) = NewClub();
        var record = ClubRecord.Create(club, " Gols em 1 jogo ");
        Assert.Equal("Gols em 1 jogo", record.Title);

        Assert.Throws<DomainException>(() => record.AddMark(club, new(outsider, 8, null, null, null)));
        Assert.Throws<DomainException>(() => record.AddMark(club, new(member, -1, null, null, null)));
        Assert.Throws<DomainException>(() => record.AddMark(club, new(member, 8, null, Guid.NewGuid(), null)));

        var mark = record.AddMark(club, new(member, 8, null, null, new DateOnly(2026, 10, 27)));
        club.RemoveMember(member);
        record.UpdateMark(club, mark, new(member, 9, null, null, null));
        Assert.Equal(9, Assert.Single(record.Marks).Value);
        Assert.Throws<DomainException>(() => record.UpdateMark(club, mark, new(outsider, 9, null, null, null)));

        record.RemoveMark(mark);
        Assert.Empty(record.Marks);
    }

    [Fact]
    public void Payouts_SplitThePoolAmongWhoGotItRight_OrGiveItBack()
    {
        var (club, president, member, _) = NewClub();
        var third = Guid.NewGuid();
        club.AddMember(third);
        var friendly = Friendly.AgainstUnregistered(club.Id, "Rivais", new(Modality.Futsal, Now.AddDays(1), null, null));
        var win = Wager.OnFriendly(club, friendly, president, GameOutcome.Win, 100, 1000, Now);
        var alsoWin = Wager.OnFriendly(club, friendly, member, GameOutcome.Win, 200, 1000, Now);
        var loss = Wager.OnFriendly(club, friendly, third, GameOutcome.Loss, 100, 1000, Now);
        Wager[] all = [win, alsoWin, loss];

        // Bolo de 400 para 300 apostados na vitória: 133 e 266, arredondando para baixo.
        var paid = BetRules.Payouts(all, w => w.Outcome == GameOutcome.Win);
        Assert.Equal([133, 266, 0], all.Select(w => paid[w.Id]));

        var nobody = BetRules.Payouts(all, w => w.Outcome == GameOutcome.Draw);
        Assert.Equal([100, 200, 100], all.Select(w => nobody[w.Id]));
    }

    [Fact]
    public void Wager_ClosesAtKickOff_RespectsTheBalance_AndTheModality()
    {
        var (club, _, member, outsider) = NewClub();
        var friendly = Friendly.AgainstUnregistered(club.Id, "Rivais", new(Modality.Volleyball, Now.AddHours(2), null, null));

        Assert.Throws<DomainException>(() => Wager.OnFriendly(club, friendly, member, GameOutcome.Draw, 10, 1000, Now));
        Assert.Throws<DomainException>(() => Wager.OnFriendly(club, friendly, member, GameOutcome.Win, 0, 1000, Now));
        Assert.Throws<DomainException>(() => Wager.OnFriendly(club, friendly, member, GameOutcome.Win, 501, 500, Now));
        Assert.Throws<DomainException>(() => Wager.OnFriendly(club, friendly, outsider, GameOutcome.Win, 10, 1000, Now));
        Assert.Throws<DomainException>(() => Wager.OnFriendly(club, friendly, member, GameOutcome.Win, 10, 1000, Now.AddHours(2)));

        var wager = Wager.OnFriendly(club, friendly, member, GameOutcome.Win, 500, 500, Now);
        wager.ChangeFriendly(club, friendly, GameOutcome.Loss, 50, 500, Now);
        Assert.Equal((GameOutcome.Loss, 50), (wager.Outcome, wager.Amount));
    }

    [Fact]
    public void Outcome_IsSeenFromTheClub_OnBothSides()
    {
        var host = Guid.NewGuid();
        var guest = Guid.NewGuid();
        var friendly = Friendly.AgainstClub(host, guest, new(Modality.Futsal, Now, null, null));
        friendly.Answer(true);
        Assert.Null(BetRules.OutcomeFor(friendly, host));

        friendly.RegisterResult(3, 1);

        Assert.Equal((GameOutcome.Win, GameOutcome.Loss), (BetRules.OutcomeFor(friendly, host), BetRules.OutcomeFor(friendly, guest)));
    }
}
