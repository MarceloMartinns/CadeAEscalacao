using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Championships;

/// <summary>
/// Campeonato individual de um clube: os times são misturados a cada jogo e os pontos são de cada jogador.
/// Joga quem é membro do clube. Aqui ficam as duplas, o rodízio de quem escala e as temporadas.
/// </summary>
public sealed class Championship : AggregateRoot
{
    private readonly List<CoachTurn> _coachTurns = [];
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

    public TeamLook TeamA { get; private set; } = new();

    public TeamLook TeamB { get; private set; } = new();

    /// <summary>Um lugar para cada mensalista do clube.</summary>
    public IReadOnlyList<CoachTurn> CoachTurns => _coachTurns;

    public IReadOnlyList<PlayerPair> Pairs => _pairs;

    public IReadOnlyList<Season> Seasons => _seasons;

    /// <summary>Vagas por jogo, somando os dois times.</summary>
    public int Capacity => PlayersPerSide * 2;

    /// <summary>Fila de quem escala: o primeiro que estiver presente escala e vai para o fim.</summary>
    public IReadOnlyList<Guid> CoachRotation => [.. _coachTurns.OrderBy(t => t.Order).Select(t => t.PersonId)];

    private int NextTurn => _coachTurns.Count == 0 ? 1 : _coachTurns.Max(t => t.Order) + 1;

    public static Championship Create(Club club, Modality modality, ChampionshipSettings settings)
    {
        club.EnsurePlays(modality);
        var championship = new Championship(club.Id, modality);
        championship.Configure(settings);
        championship.FollowMembers(club);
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

    /// <summary>
    /// Leva ao campeonato o que mudou nos membros: quem virou mensalista entra no fim da fila de quem escala,
    /// quem deixou de ser sai dela, e a dupla de quem saiu do clube se desfaz.
    /// </summary>
    public void FollowMembers(Club club)
    {
        _coachTurns.RemoveAll(t => club.FindMember(t.PersonId)?.Kind != PlayerKind.Regular);
        foreach (var member in club.Members.Where(m => m.Kind == PlayerKind.Regular && !_coachTurns.Exists(t => t.PersonId == m.PersonId)))
        {
            _coachTurns.Add(new CoachTurn(member.PersonId, NextTurn));
        }

        _pairs.RemoveAll(p => !club.IsMember(p.FirstId) || !club.IsMember(p.SecondId));
    }

    public Guid? PartnerOf(Guid personId) => _pairs.Find(p => p.Contains(personId))?.PartnerOf(personId);

    public void CreatePair(Club club, Guid firstId, Guid secondId)
    {
        Guard.Ensure(firstId != secondId, "Escolha duas pessoas diferentes.");
        foreach (var id in new[] { firstId, secondId })
        {
            club.GetMember(id);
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
            _coachTurns.Find(t => t.PersonId == personIds[i])!.Order = i + 1;
        }
    }

    /// <summary>Quem escala: o primeiro da fila que está presente. Quem faltou mantém o lugar.</summary>
    public Guid? NextCoach(IReadOnlySet<Guid> present) =>
        CoachRotation.Where(present.Contains).Select(id => (Guid?)id).FirstOrDefault();

    /// <summary>Depois de escalar, a pessoa vai para o fim da fila.</summary>
    public void CompleteCoachTurn(Guid personId)
    {
        if (_coachTurns.Find(t => t.PersonId == personId) is { } turn)
        {
            turn.Order = NextTurn;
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
        if (_coachTurns.Find(t => t.PersonId == fromId) is { } turn)
        {
            turn.PersonId = toId;
        }

        _pairs.Find(p => p.Contains(fromId))?.Replace(fromId, toId);
    }

    private static void EnsurePeriod(DateOnly startsOn, DateOnly endsOn, IEnumerable<Season> others)
    {
        Guard.Period(startsOn, endsOn);
        Guard.Ensure(others.All(s => endsOn < s.StartsOn || startsOn > s.EndsOn), "As datas se sobrepõem às de outra temporada.");
    }
}
