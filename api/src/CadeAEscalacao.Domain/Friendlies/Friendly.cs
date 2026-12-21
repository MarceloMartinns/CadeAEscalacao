using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Friendlies;

public enum FriendlyStatus
{
    /// <summary>Esperando a diretoria do clube adversário aceitar.</summary>
    Proposed,
    Scheduled,
    Declined,
    Finished,
    Cancelled,
}

/// <summary>
/// Amistoso. O adversário pode ser um clube sem cadastro (só o nome), outra equipe do mesmo clube
/// ou uma equipe de outro clube cadastrado, que precisa aceitar o convite.
/// </summary>
public sealed class Friendly : AggregateRoot
{
    private Friendly(Guid clubId, Guid teamId, Modality modality, DateTimeOffset playsAt, string? location)
    {
        ClubId = clubId;
        TeamId = teamId;
        Modality = modality;
        PlaysAt = playsAt;
        Location = location;
    }

    public Guid ClubId { get; private init; }

    public Guid TeamId { get; private init; }

    public Modality Modality { get; private init; }

    public Guid? OpponentClubId { get; private init; }

    public Guid? OpponentTeamId { get; private init; }

    /// <summary>Nome do adversário sem cadastro.</summary>
    public string? OpponentName { get; private init; }

    public DateTimeOffset PlaysAt { get; private set; }

    public string? Location { get; private set; }

    public FriendlyStatus Status { get; private set; }

    public int? Score { get; private set; }

    public int? OpponentScore { get; private set; }

    public static Friendly AgainstUnregistered(Team team, string opponentName, DateTimeOffset playsAt, string? location) =>
        new(team.ClubId, team.Id, team.Modality, playsAt, location)
        {
            OpponentName = Guard.Text(opponentName, "Adversário"),
            Status = FriendlyStatus.Scheduled,
        };

    public static Friendly AgainstTeam(Team team, Team opponent, DateTimeOffset playsAt, string? location)
    {
        Guard.Ensure(team.Id != opponent.Id, "Uma equipe não pode jogar contra ela mesma.");
        Guard.Ensure(team.Modality == opponent.Modality, "As duas equipes precisam ser da mesma modalidade.");
        return new(team.ClubId, team.Id, team.Modality, playsAt, location)
        {
            OpponentClubId = opponent.ClubId,
            OpponentTeamId = opponent.Id,
            Status = team.ClubId == opponent.ClubId ? FriendlyStatus.Scheduled : FriendlyStatus.Proposed,
        };
    }

    public void Answer(bool accept)
    {
        Guard.Ensure(Status == FriendlyStatus.Proposed, "Este amistoso não está esperando resposta.");
        Status = accept ? FriendlyStatus.Scheduled : FriendlyStatus.Declined;
    }

    public void RegisterResult(int score, int opponentScore)
    {
        Guard.Ensure(Status is FriendlyStatus.Scheduled or FriendlyStatus.Finished, "Este amistoso não pode receber resultado.");
        ModalityRules.For(Modality).EnsureScore(score, opponentScore);
        (Score, OpponentScore, Status) = (score, opponentScore, FriendlyStatus.Finished);
    }

    public void Cancel()
    {
        Guard.Ensure(Status is FriendlyStatus.Proposed or FriendlyStatus.Scheduled, "Este amistoso não pode ser cancelado.");
        Status = FriendlyStatus.Cancelled;
    }
}
