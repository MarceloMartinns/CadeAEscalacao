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
    private readonly List<FormerPlayer> _formerPlayers = [];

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

    public TeamLook TeamA { get; private set; } = new();

    public TeamLook TeamB { get; private set; } = new();

    public IReadOnlyList<RosterPlayer> Roster => _roster;

    public IReadOnlyList<PlayerPair> Pairs => _pairs;

    public IReadOnlyList<Season> Seasons => _seasons;

    /// <summary>Quem já esteve no elenco e saiu, com os dados de quando saiu.</summary>
    public IReadOnlyList<FormerPlayer> FormerPlayers => _formerPlayers;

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
        var teamA = (settings.TeamA ?? new()).Normalized();
        var teamB = (settings.TeamB ?? new()).Normalized();
        Guard.Ensure(
            teamA.Name is null || !teamA.Name.Equals(teamB.Name, StringComparison.CurrentCultureIgnoreCase), "Os times precisam ter nomes diferentes.");
        Guard.Ensure(teamA.Color is null || teamA.Color != teamB.Color, "Os times precisam ter cores diferentes.");

        Name = Guard.Text(settings.Name, "Nome do campeonato");
        PlayersPerSide = settings.PlayersPerSide;
        MatchDay = settings.MatchDay;
        StartTime = settings.StartTime;
        Location = settings.Location;
        Scoring = settings.Scoring;
        Substitutes = settings.Substitutes;
        (TeamA, TeamB) = (teamA, teamB);
    }

    public RosterPlayer? FindPlayer(Guid personId) => _roster.Find(p => p.PersonId == personId);

    public RosterPlayer GetPlayer(Guid personId) =>
        FindPlayer(personId) ?? throw new DomainException("Esta pessoa não está no elenco do campeonato.");

    /// <summary>Põe no elenco. Quem já tinha saído volta com as posições e a nota de antes.</summary>
    public void AddPlayer(Guid personId, PlayerKind kind)
    {
        Guard.Ensure(FindPlayer(personId) is null, "Esta pessoa já está no elenco.");
        var player = new RosterPlayer(personId, kind);
        if (_formerPlayers.Find(f => f.PersonId == personId) is { } former)
        {
            player.Positions = [.. former.Positions];
            player.Rating = former.Rating;
            _formerPlayers.Remove(former);
        }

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

    /// <summary>
    /// Tira do elenco e desfaz a dupla. Os jogos já disputados continuam no histórico,
    /// e tipo, posições e nota ficam guardados para a pessoa voltar como estava.
    /// </summary>
    public void RemovePlayer(Guid personId)
    {
        var player = GetPlayer(personId);
        _roster.Remove(player);
        _pairs.RemoveAll(p => p.Contains(personId));
        _formerPlayers.RemoveAll(f => f.PersonId == personId);
        _formerPlayers.Add(new FormerPlayer(personId, player.Kind) { Positions = [.. player.Positions], Rating = player.Rating });
    }

    /// <summary>
    /// Quem entra no clube entra também no elenco: quem já tinha saído volta como estava,
    /// e quem é novo entra como suplente esporádico. Devolve verdadeiro se entrou.
    /// </summary>
    public bool Join(Guid personId)
    {
        if (FindPlayer(personId) is not null)
        {
            return false;
        }

        AddPlayer(personId, _formerPlayers.Find(f => f.PersonId == personId)?.Kind ?? PlayerKind.OccasionalSubstitute);
        return true;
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

    /// <summary>Critérios da temporada ou, somando todos os jogos, os da última que começou.</summary>
    public RankingRule RankingFor(Season? season, DateOnly today) =>
        (season ?? _seasons.Where(s => s.HasStarted(today)).MaxBy(s => s.StartsOn))?.Ranking ?? RankingRule.Default;

    /// <param name="ranking">Nulo: critérios padrão.</param>
    public void AddSeason(string name, DateOnly startsOn, DateOnly endsOn, RankingRule? ranking = null)
    {
        EnsurePeriod(startsOn, endsOn, _seasons);
        _seasons.Add(new Season(Guard.Text(name, "Nome da temporada"), startsOn, endsOn, (ranking ?? RankingRule.Default).Normalized()));
    }

    /// <param name="ranking">Nulo: mantém os critérios. Só mudam antes de a temporada começar.</param>
    public void UpdateSeason(Guid seasonId, string name, DateOnly startsOn, DateOnly endsOn, RankingRule? ranking, DateOnly today)
    {
        var season = _seasons.Find(s => s.Id == seasonId) ?? throw new DomainException("Temporada não encontrada.");
        EnsurePeriod(startsOn, endsOn, _seasons.Where(s => s != season));
        season.Update(Guard.Text(name, "Nome da temporada"), startsOn, endsOn, ranking, today);
    }

    public void RemoveSeason(Guid seasonId) => _seasons.RemoveAll(s => s.Id == seasonId);

    /// <summary>Troca o registro sem conta pelo da pessoa cadastrada.</summary>
    public void ReplacePerson(Guid fromId, Guid toId)
    {
        if (_formerPlayers.Find(f => f.PersonId == fromId) is { } former)
        {
            // Se a pessoa cadastrada já tem os próprios dados, os do registro sem conta são descartados.
            if (FindPlayer(toId) is null && !_formerPlayers.Exists(f => f.PersonId == toId))
            {
                former.PersonId = toId;
            }
            else
            {
                _formerPlayers.Remove(former);
            }
        }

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
