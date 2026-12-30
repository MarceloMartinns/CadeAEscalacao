using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.GameDays;

public enum GameDayStatus
{
    /// <summary>Lista aberta: mensalistas tiram o nome, suplentes se inscrevem.</summary>
    ListOpen,

    /// <summary>Lista fechada: falta definir quem escala, a dupla ou os times.</summary>
    Drafting,

    /// <summary>Times montados: a dupla de quem escalou escolhe o lado.</summary>
    WaitingPartnerChoice,
    LineupReady,
    Finished,
    Cancelled,
}

public enum Side
{
    A,
    B,
}

/// <summary>Um nome na lista do jogo.</summary>
public sealed class GameEntry
{
    internal GameEntry(Guid? personId, PlayerKind? kind, int order)
    {
        PersonId = personId;
        Kind = kind;
        Order = order;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    /// <summary>Nulo para goleiro de aluguel, que joga mas não pontua.</summary>
    public Guid? PersonId { get; internal set; }

    /// <summary>Tipo da pessoa no dia do jogo. Nulo para goleiro de aluguel.</summary>
    public PlayerKind? Kind { get; private init; }

    public int Order { get; internal set; }

    /// <summary>Vaga garantida: mensalistas (até tirarem o nome) e goleiros de aluguel.</summary>
    public bool HasReservedSpot { get; internal set; }

    /// <summary>Tirou o nome da lista.</summary>
    public bool IsOut { get; internal set; }

    /// <summary>Dia em que saiu, para a cobrança saber se avisou no prazo. Nulo para quem já ficou de fora ao abrir a lista.</summary>
    public DateOnly? LeftOn { get; internal set; }

    /// <summary>Ficou com uma das vagas quando a lista fechou.</summary>
    public bool IsPlaying { get; internal set; }

    public Side? Side { get; internal set; }

    /// <summary>Gols que fez no jogo, se alguém informou.</summary>
    public int Goals { get; private set; }

    /// <summary>Passes para gol, se alguém informou.</summary>
    public int Assists { get; private set; }

    public int YellowCards { get; private set; }

    public int RedCards { get; private set; }

    internal void SetStats(PlayerStats? stats) =>
        (Goals, Assists, YellowCards, RedCards) = (stats?.Goals ?? 0, stats?.Assists ?? 0, stats?.YellowCards ?? 0, stats?.RedCards ?? 0);
}

/// <summary>Quem tem vaga e quem espera, em ordem de prioridade.</summary>
public sealed record SpotAllocation(int Capacity, IReadOnlyList<GameEntry> Playing, IReadOnlyList<GameEntry> Waiting)
{
    public int OpenSpots => Math.Max(0, Capacity - Playing.Count);
}

/// <summary>Jogador de um jogo vindo das planilhas. Sem pessoa: goleiro de aluguel ou nome em branco.</summary>
public sealed record ImportedPlayer(Guid? PersonId, PlayerKind? Kind, Side Side);
