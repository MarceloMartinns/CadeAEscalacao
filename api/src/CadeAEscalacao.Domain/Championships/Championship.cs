using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Championships;

/// <summary>
/// Campeonato individual de um clube: os times são misturados a cada jogo e os pontos são de cada jogador.
/// Guarda o elenco, as duplas, o rodízio de quem escala e as temporadas.
/// </summary>
public sealed class Championship : AggregateRoot
{
    private readonly List<RosterPlayer> _roster = [];
    private readonly List<PlayerPair> _pairs = [];
    private readonly List<Season> _seasons = [];

    private Championship(Guid clubId, Modality modality)
    {
        ClubId = clubId;
        Modality = modality;
    }

    public Guid ClubId { get; private init; }

    public Modality Modality { get; private init; }

    public string Name { get; private set; } = "";

    public int PlayersPerSide { get; private set; }

    public DayOfWeek MatchDay { get; private set; }

    public TimeOnly? StartTime { get; private set; }

    public string? Location { get; private set; }

    public ScoringRule Scoring { get; private set; } = ScoringRule.Default;

    public SubstitutePolicy Substitutes { get; private set; } = new(SubstituteOrder.SignUp);

    public IReadOnlyList<RosterPlayer> Roster => _roster;

    public IReadOnlyList<PlayerPair> Pairs => _pairs;

    public IReadOnlyList<Season> Seasons => _seasons;

    /// <summary>Vagas por jogo, somando os dois times.</summary>
    public int Capacity => PlayersPerSide * 2;

    /// <summary>Fila de quem escala: o primeiro que estiver presente escala e vai para o fim.</summary>
    public IReadOnlyList<Guid> CoachRotation =>
        [.. _roster.Where(p => p.RotationOrder is not null).OrderBy(p => p.RotationOrder).Select(p => p.PersonId)];

    private int LastInRotation => _roster.Max(p => p.RotationOrder) ?? 0;

    public static Championship Create(Guid clubId, Modality modality, ChampionshipSettings settings)
    {
        var championship = new Championship(clubId, modality);
        championship.Configure(settings);
        return championship;
    }

    public void Configure(ChampionshipSettings settings)
    {
        Guard.InRange(settings.PlayersPerSide, 2, 22, "Jogadores por time");
        Guard.InRange(settings.Substitutes.RecentGames, 1, 100, "Jogos considerados");
        settings.Scoring.EnsureValid();

        Name = Guard.Text(settings.Name, "Nome do campeonato");
        PlayersPerSide = settings.PlayersPerSide;
        MatchDay = settings.MatchDay;
        StartTime = settings.StartTime;
        Location = settings.Location;
        Scoring = settings.Scoring;
        Substitutes = settings.Substitutes;
    }

    public RosterPlayer? FindPlayer(Guid personId) => _roster.Find(p => p.PersonId == personId);

    public RosterPlayer GetPlayer(Guid personId) =>
        FindPlayer(personId) ?? throw new DomainException("Esta pessoa não está no elenco do campeonato.");

    public void AddPlayer(Guid personId, PlayerKind kind)
    {
        Guard.Ensure(FindPlayer(personId) is null, "Esta pessoa já está no elenco.");
        var player = new RosterPlayer(personId, kind);
        _roster.Add(player);
        SyncRotation(player);
    }

    public void UpdatePlayer(Guid personId, PlayerKind kind, IReadOnlyList<Position> positions, int? rating)
    {
        var player = GetPlayer(personId);
        ModalityRules.For(Modality).EnsurePositions(positions);
        if (rating is { } value)
        {
            Guard.InRange(value, 1, 5, "Nota");
        }

        player.Kind = kind;
        player.Positions = [.. positions.Distinct()];
        player.Rating = rating;
        SyncRotation(player);
    }

    /// <summary>Tira do elenco e desfaz a dupla. Os jogos já disputados continuam no histórico.</summary>
    public void RemovePlayer(Guid personId)
    {
        _roster.Remove(GetPlayer(personId));
        _pairs.RemoveAll(p => p.Contains(personId));
    }

    public Guid? PartnerOf(Guid personId) => _pairs.Find(p => p.Contains(personId))?.PartnerOf(personId);

    public void CreatePair(Guid firstId, Guid secondId)
    {
        Guard.Ensure(firstId != secondId, "Escolha duas pessoas diferentes.");
        foreach (var id in new[] { firstId, secondId })
        {
            GetPlayer(id);
            Guard.Ensure(PartnerOf(id) is null, "Uma das pessoas já tem dupla.");
        }

        _pairs.Add(new PlayerPair(firstId, secondId));
    }

    public void DissolvePair(Guid pairId) =>
        Guard.Ensure(_pairs.RemoveAll(p => p.Id == pairId) == 1, "Dupla não encontrada.");

    /// <summary>A diretoria define a fila. Precisa ter cada mensalista exatamente uma vez.</summary>
    public void ReorderRotation(IReadOnlyList<Guid> personIds)
    {
        var regulars = CoachRotation.ToHashSet();
        Guard.Ensure(
            personIds.Count == regulars.Count && regulars.SetEquals(personIds),
            "A fila precisa ter todos os mensalistas, uma vez cada.");

        for (var i = 0; i < personIds.Count; i++)
        {
            GetPlayer(personIds[i]).RotationOrder = i + 1;
        }
    }

    /// <summary>Quem escala: o primeiro da fila que está presente. Quem faltou mantém o lugar.</summary>
    public Guid? NextCoach(IReadOnlySet<Guid> present) =>
        CoachRotation.Where(present.Contains).Select(id => (Guid?)id).FirstOrDefault();

    /// <summary>Depois de escalar, a pessoa vai para o fim da fila.</summary>
    public void CompleteCoachTurn(Guid personId)
    {
        if (FindPlayer(personId) is { RotationOrder: not null } player)
        {
            player.RotationOrder = LastInRotation + 1;
        }
    }

    public void AddSeason(string name, DateOnly startsOn, DateOnly endsOn)
    {
        EnsurePeriod(startsOn, endsOn, _seasons);
        _seasons.Add(new Season(Guard.Text(name, "Nome da temporada"), startsOn, endsOn));
    }

    public void UpdateSeason(Guid seasonId, string name, DateOnly startsOn, DateOnly endsOn)
    {
        var season = _seasons.Find(s => s.Id == seasonId) ?? throw new DomainException("Temporada não encontrada.");
        EnsurePeriod(startsOn, endsOn, _seasons.Where(s => s != season));
        season.Update(Guard.Text(name, "Nome da temporada"), startsOn, endsOn);
    }

    public void RemoveSeason(Guid seasonId) => _seasons.RemoveAll(s => s.Id == seasonId);

    /// <summary>Troca o registro sem conta pelo da pessoa cadastrada.</summary>
    public void ReplacePerson(Guid fromId, Guid toId)
    {
        if (FindPlayer(fromId) is not { } player)
        {
            return;
        }

        Guard.Ensure(FindPlayer(toId) is null, $"As duas pessoas já estão no elenco de {Name}.");
        player.PersonId = toId;
        _pairs.Find(p => p.Contains(fromId))?.Replace(fromId, toId);
    }

    private static void EnsurePeriod(DateOnly startsOn, DateOnly endsOn, IEnumerable<Season> others)
    {
        Guard.Period(startsOn, endsOn);
        Guard.Ensure(others.All(s => endsOn < s.StartsOn || startsOn > s.EndsOn), "As datas se sobrepõem às de outra temporada.");
    }

    private void SyncRotation(RosterPlayer player) => player.RotationOrder =
        player.Kind == PlayerKind.Regular ? player.RotationOrder ?? LastInRotation + 1 : null;
}
