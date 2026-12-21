using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Championships;

public enum PlayerKind
{
    /// <summary>Mensalista: já entra na lista de cada jogo e participa do rodízio de quem escala.</summary>
    Regular,
    FixedSubstitute,
    OccasionalSubstitute,
}

/// <summary>Como as vagas abertas são distribuídas entre os suplentes.</summary>
public enum SubstituteOrder
{
    /// <summary>Quem colocou o nome primeiro.</summary>
    SignUp,

    /// <summary>Quem mais jogou nos últimos jogos; empate por ordem de inscrição.</summary>
    RecentAppearances,
}

/// <summary>Regra de vagas dos suplentes, definida por campeonato.</summary>
/// <param name="FixedFirst">Suplentes fixos têm prioridade sobre os esporádicos.</param>
/// <param name="RecentGames">Quantos jogos contam em <see cref="SubstituteOrder.RecentAppearances"/>.</param>
public sealed record SubstitutePolicy(SubstituteOrder Order, bool FixedFirst = true, int RecentGames = 10);

/// <summary>Configurações que a diretoria pode mudar a qualquer momento.</summary>
public sealed record ChampionshipSettings(
    string Name,
    int PlayersPerSide,
    DayOfWeek MatchDay,
    TimeOnly? StartTime,
    string? Location,
    ScoringRule Scoring,
    SubstitutePolicy Substitutes);

public sealed class RosterPlayer
{
    internal RosterPlayer(Guid personId, PlayerKind kind)
    {
        PersonId = personId;
        Kind = kind;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid PersonId { get; internal set; }

    public PlayerKind Kind { get; internal set; }

    public List<Position> Positions { get; internal set; } = [];

    /// <summary>Nota de 1 a 5 dada pela diretoria. Só ela vê.</summary>
    public int? Rating { get; internal set; }

    /// <summary>Lugar na fila de quem escala. Nulo para suplentes.</summary>
    public int? RotationOrder { get; internal set; }
}

/// <summary>Dupla de jogadores parecidos: quando um deles escala, os dois ficam em times diferentes.</summary>
public sealed class PlayerPair
{
    internal PlayerPair(Guid firstId, Guid secondId)
    {
        FirstId = firstId;
        SecondId = secondId;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid FirstId { get; private set; }

    public Guid SecondId { get; private set; }

    public bool Contains(Guid personId) => FirstId == personId || SecondId == personId;

    public Guid PartnerOf(Guid personId) => FirstId == personId ? SecondId : FirstId;

    internal void Replace(Guid fromId, Guid toId) =>
        (FirstId, SecondId) = (FirstId == fromId ? toId : FirstId, SecondId == fromId ? toId : SecondId);
}

public sealed class Season
{
    internal Season(string name, DateOnly startsOn, DateOnly endsOn)
    {
        Name = name;
        StartsOn = startsOn;
        EndsOn = endsOn;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public string Name { get; private set; }

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    internal void Update(string name, DateOnly startsOn, DateOnly endsOn) => (Name, StartsOn, EndsOn) = (name, startsOn, endsOn);

    public bool Contains(DateOnly date) => date >= StartsOn && date <= EndsOn;
}
