using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Clubs;

/// <summary>Nota de 1 a 5 que um membro dá a outro em uma habilidade. O voto é secreto; só a média aparece.</summary>
public sealed class SkillVote
{
    private SkillVote(Guid clubId, Guid skillId, Guid voterId, Guid targetId, int score)
    {
        ClubId = clubId;
        SkillId = skillId;
        VoterId = voterId;
        TargetId = targetId;
        Score = score;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid ClubId { get; private init; }

    public Guid SkillId { get; private init; }

    public Guid VoterId { get; private init; }

    public Guid TargetId { get; private set; }

    public int Score { get; private set; }

    public static SkillVote Cast(Club club, Guid skillId, Guid voterId, Guid targetId, int score)
    {
        Guard.Ensure(voterId != targetId, "Você não pode votar em si.");
        Guard.Ensure(club.IsMember(voterId) && club.IsMember(targetId), "Só membros do clube votam e são votados.");
        Guard.Ensure(club.Skills.Any(s => s.Id == skillId), "Habilidade não encontrada neste clube.");
        Guard.InRange(score, 1, 5, "Nota");
        return new SkillVote(club.Id, skillId, voterId, targetId, score);
    }

    public void Change(int score)
    {
        Guard.InRange(score, 1, 5, "Nota");
        Score = score;
    }

    public void ReplaceTarget(Guid personId) => TargetId = personId;
}
