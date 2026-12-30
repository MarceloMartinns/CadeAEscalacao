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
    /// <summary>Recebendo inscrições.</summary>
    Registration,

    /// <summary>Pontos corridos ou fase de grupos.</summary>
    Rounds,
    Knockout,
    Finished,
}

/// <summary>Quem disputa os jogos.</summary>
public enum TournamentKind
{
    /// <summary>Equipes fixas, com jogadores.</summary>
    Teams,

    /// <summary>Um contra um: cada pessoa joga por si.</summary>
    Individual,

    /// <summary>Clubes inteiros, inscritos pelas diretorias.</summary>
    Clubs,
}

public enum EntrantStatus
{
    /// <summary>Pediu para entrar e espera um organizador.</summary>
    Requested,

    /// <summary>Foi convidado e ainda não respondeu.</summary>
    Invited,
    Accepted,
}

/// <param name="DoubleRound">Turno e returno (pontos corridos e grupos).</param>
/// <param name="QualifiersPerGroup">Quantos de cada grupo vão para o mata-mata.</param>
/// <param name="AllowsDraw">Só vale para outros esportes; nas modalidades do sistema, a regra é a delas.</param>
public sealed record TournamentSettings(
    string Name,
    TournamentFormat Format,
    ScoringRule Scoring,
    DateOnly StartsOn,
    DateOnly EndsOn,
    bool DoubleRound = false,
    int GroupCount = 2,
    int QualifiersPerGroup = 2,
    string? Description = null,
    bool IsPublic = false,
    bool AllowsDraw = true);

/// <summary>Dados que o responsável ou o organizador informa sobre uma equipe.</summary>
/// <param name="PersonIds">Jogadores com registro no sistema.</param>
/// <param name="GuestNames">Jogadores só pelo nome.</param>
public sealed record TeamSheet(string Name, string Color, IReadOnlyCollection<Guid> PersonIds, IReadOnlyCollection<string> GuestNames);

/// <summary>Placar da disputa de pênaltis.</summary>
public sealed record PenaltyScore(int Home, int Away);

public sealed class TournamentOrganizer
{
    internal TournamentOrganizer(Guid personId) => PersonId = personId;

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid PersonId { get; private init; }
}

/// <summary>Quem está inscrito, foi convidado ou pediu para entrar: uma pessoa, uma equipe ou um clube.</summary>
public sealed class Entrant
{
    internal Entrant(EntrantStatus status) => Status = status;

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public EntrantStatus Status { get; internal set; }

    /// <summary>O competidor ou, por equipes, o responsável pela equipe. Nulo para clube, para quem o organizador colocou só pelo nome e quando o responsável excluiu a conta.</summary>
    public Guid? PersonId { get; internal set; }

    public Guid? ClubId { get; internal init; }

    /// <summary>Nome da equipe ou do competidor sem conta. Nos outros casos, vale o nome da pessoa ou do clube.</summary>
    public string? Name { get; internal set; }

    /// <summary>Cor da camisa da equipe em hexadecimal (#RRGGBB).</summary>
    public string? Color { get; internal set; }

    /// <summary>Número do grupo, a partir de 1. Nulo fora da fase de grupos.</summary>
    public int? Group { get; internal set; }
}

/// <summary>Jogador de uma equipe: alguém do sistema ou só um nome.</summary>
public sealed class EntrantPlayer
{
    internal EntrantPlayer(Guid entrantId, Guid? personId, string? name)
    {
        EntrantId = entrantId;
        PersonId = personId;
        Name = name;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid EntrantId { get; private init; }

    public Guid? PersonId { get; internal set; }

    public string? Name { get; private init; }
}

/// <summary>Gols, assistências e cartões de um jogador de equipe num jogo.</summary>
public sealed class FixtureStats
{
    internal FixtureStats(Guid fixtureId, Guid playerId)
    {
        FixtureId = fixtureId;
        PlayerId = playerId;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid FixtureId { get; private init; }

    public Guid PlayerId { get; private init; }

    public int Goals { get; private set; }

    public int Assists { get; private set; }

    public int YellowCards { get; private set; }

    public int RedCards { get; private set; }

    internal void Set(PlayerStats stats) =>
        (Goals, Assists, YellowCards, RedCards) = (stats.Goals, stats.Assists, stats.YellowCards, stats.RedCards);
}

public sealed class Fixture
{
    internal Fixture(bool isKnockout, int round, int slot, Guid? homeId, Guid? awayId, int? group = null)
    {
        IsKnockout = isKnockout;
        Round = round;
        Slot = slot;
        HomeId = homeId;
        AwayId = awayId;
        Group = group;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public bool IsKnockout { get; private init; }

    public int Round { get; private init; }

    /// <summary>Posição na rodada. No mata-mata, quem vence o jogo <c>n</c> vai para o jogo <c>n / 2</c> da próxima.</summary>
    public int Slot { get; private init; }

    public int? Group { get; private init; }

    /// <summary>Nulo enquanto a fase anterior não define quem joga.</summary>
    public Guid? HomeId { get; internal set; }

    public Guid? AwayId { get; internal set; }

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
                > 0 => HomeId,
                < 0 => AwayId,
                _ => null,
            };
        }
    }
}
