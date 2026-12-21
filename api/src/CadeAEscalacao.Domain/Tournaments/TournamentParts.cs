using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Tournaments;

public enum TournamentFormat
{
    /// <summary>Pontos corridos: todos contra todos.</summary>
    League,
    Knockout,
    GroupsAndKnockout,
}

public enum TournamentStatus
{
    /// <summary>Recebendo clubes e equipes.</summary>
    Registration,

    /// <summary>Pontos corridos ou fase de grupos.</summary>
    Rounds,
    Knockout,
    Finished,
}

public enum InvitationStatus
{
    Pending,
    Accepted,
    Declined,
}

/// <param name="DoubleRound">Turno e returno (pontos corridos e grupos).</param>
/// <param name="QualifiersPerGroup">Quantos de cada grupo vão para o mata-mata.</param>
public sealed record TournamentSettings(
    string Name,
    TournamentFormat Format,
    ScoringRule Scoring,
    DateOnly StartsOn,
    DateOnly EndsOn,
    bool DoubleRound = false,
    int GroupCount = 2,
    int QualifiersPerGroup = 2);

/// <summary>Placar da disputa de pênaltis.</summary>
public sealed record PenaltyScore(int Home, int Away);

/// <summary>Clube convidado pelo organizador.</summary>
public sealed class ClubInvitation
{
    internal ClubInvitation(Guid clubId, InvitationStatus status)
    {
        ClubId = clubId;
        Status = status;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid ClubId { get; private init; }

    public InvitationStatus Status { get; internal set; }
}

public sealed class TournamentTeam
{
    internal TournamentTeam(Guid teamId, Guid clubId)
    {
        TeamId = teamId;
        ClubId = clubId;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid TeamId { get; private init; }

    public Guid ClubId { get; private init; }

    /// <summary>Número do grupo, a partir de 1. Nulo fora da fase de grupos.</summary>
    public int? Group { get; internal set; }
}

public sealed class Fixture
{
    internal Fixture(bool isKnockout, int round, int slot, Guid? homeTeamId, Guid? awayTeamId, int? group = null)
    {
        IsKnockout = isKnockout;
        Round = round;
        Slot = slot;
        HomeTeamId = homeTeamId;
        AwayTeamId = awayTeamId;
        Group = group;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public bool IsKnockout { get; private init; }

    public int Round { get; private init; }

    /// <summary>Posição na rodada. No mata-mata, quem vence o jogo <c>n</c> vai para o jogo <c>n / 2</c> da próxima.</summary>
    public int Slot { get; private init; }

    public int? Group { get; private init; }

    /// <summary>Nulo enquanto a fase anterior não define a equipe.</summary>
    public Guid? HomeTeamId { get; internal set; }

    public Guid? AwayTeamId { get; internal set; }

    public DateTimeOffset? PlaysAt { get; internal set; }

    public int? HomeScore { get; internal set; }

    public int? AwayScore { get; internal set; }

    public int? HomePenalties { get; internal set; }

    public int? AwayPenalties { get; internal set; }

    public bool HasResult => HomeScore is not null;

    public Guid? WinnerId
    {
        get
        {
            var difference = HomeScore - AwayScore;
            if (difference == 0)
            {
                difference = HomePenalties - AwayPenalties;
            }

            return difference switch
            {
                > 0 => HomeTeamId,
                < 0 => AwayTeamId,
                _ => null,
            };
        }
    }
}
