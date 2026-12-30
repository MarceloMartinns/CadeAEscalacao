using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Tournaments;

/// <summary>
/// Campeonato com tabela de jogos. O interno é de um clube, só com equipes de membros, e a diretoria cuida de tudo.
/// O aberto não é de clube nenhum: qualquer pessoa cria, chama outros organizadores e recebe inscrições.
/// </summary>
public sealed class Tournament : AggregateRoot
{
    private const int MaxEntrants = 64;

    private readonly List<TournamentOrganizer> _organizers = [];
    private readonly List<Entrant> _entrants = [];
    private readonly List<EntrantPlayer> _players = [];
    private readonly List<Fixture> _fixtures = [];
    private readonly List<FixtureStats> _stats = [];

    private Tournament(Guid? clubId, Guid? creatorId, TournamentKind kind, Modality? modality, string? sport)
    {
        ClubId = clubId;
        CreatorId = creatorId;
        Kind = kind;
        Modality = modality;
        Sport = sport;
    }

    /// <summary>Clube dono do campeonato interno. Nulo no aberto.</summary>
    public Guid? ClubId { get; private init; }

    /// <summary>Quem criou o campeonato aberto: o único que não pode ser tirado da organização e que pode excluir. Nulo no interno e quando todos os organizadores excluíram a conta.</summary>
    public Guid? CreatorId { get; private set; }

    public TournamentKind Kind { get; private init; }

    /// <summary>Nula quando o campeonato aberto é de outro esporte ou jogo, descrito em <see cref="Sport"/>.</summary>
    public Modality? Modality { get; private init; }

    /// <summary>Nome do esporte ou jogo que não está entre as modalidades (ex.: Tênis).</summary>
    public string? Sport { get; private init; }

    public string Name { get; private set; } = "";

    public string? Description { get; private set; }

    /// <summary>O público aparece na busca e recebe pedidos; o privado, só para quem participa ou foi convidado.</summary>
    public bool IsPublic { get; private set; }

    public bool AllowsDraw { get; private set; }

    public TournamentFormat Format { get; private set; }

    public ScoringRule Scoring { get; private set; } = ScoringRule.Default;

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public bool DoubleRound { get; private set; }

    public int GroupCount { get; private set; }

    public int QualifiersPerGroup { get; private set; }

    public TournamentStatus Status { get; private set; }

    public Guid? ChampionId { get; private set; }

    public IReadOnlyList<TournamentOrganizer> Organizers => _organizers;

    public IReadOnlyList<Entrant> Entrants => _entrants;

    /// <summary>Quem joga em cada equipe.</summary>
    public IReadOnlyList<EntrantPlayer> Players => _players;

    public IReadOnlyList<Fixture> Fixtures => _fixtures;

    /// <summary>Gols, assistências e cartões de cada jogo, quando informados.</summary>
    public IReadOnlyList<FixtureStats> Stats => _stats;

    /// <summary>Quem disputa: sem os convites e pedidos esperando resposta.</summary>
    public IEnumerable<Entrant> Competitors => _entrants.Where(e => e.Status == EntrantStatus.Accepted);

    public static Tournament CreateInternal(Club club, Modality modality, TournamentSettings settings)
    {
        club.EnsurePlays(modality);
        var tournament = new Tournament(club.Id, null, TournamentKind.Teams, modality, null);
        tournament.Configure(settings with { IsPublic = false });
        return tournament;
    }

    /// <param name="sport">Obrigatório sem <paramref name="modality"/>.</param>
    public static Tournament CreateOpen(Guid creatorId, TournamentKind kind, Modality? modality, string? sport, TournamentSettings settings)
    {
        var tournament = new Tournament(null, creatorId, kind, modality, modality is null ? Guard.Text(sport, "Esporte ou jogo", 40) : null);
        tournament.Configure(settings);
        tournament._organizers.Add(new TournamentOrganizer(creatorId));
        return tournament;
    }

    public void Configure(TournamentSettings settings)
    {
        EnsureRegistration();
        settings.Scoring.EnsureValid();
        Guard.InRange(settings.GroupCount, 2, 16, "Grupos");
        Guard.InRange(settings.QualifiersPerGroup, 1, 8, "Classificados por grupo");

        Name = Guard.Text(settings.Name, "Nome do campeonato");
        Description = string.IsNullOrWhiteSpace(settings.Description) ? null : Guard.Text(settings.Description, "Descrição", MaxDescriptionLength);
        IsPublic = settings.IsPublic && ClubId is null;
        AllowsDraw = Modality is { } modality ? ModalityRules.For(modality).AllowsDraw : settings.AllowsDraw;
        Format = settings.Format;
        Scoring = settings.Scoring;
        DoubleRound = settings.DoubleRound;
        GroupCount = settings.GroupCount;
        QualifiersPerGroup = settings.QualifiersPerGroup;
        Reschedule(settings.StartsOn, settings.EndsOn);
    }

    public const int MaxDescriptionLength = 1000;

    /// <summary>As datas podem mudar a qualquer momento, mesmo com os jogos sorteados.</summary>
    public void Reschedule(DateOnly startsOn, DateOnly endsOn)
    {
        Guard.Period(startsOn, endsOn);
        StartsOn = startsOn;
        EndsOn = endsOn;
    }

    /// <summary>Só vale para o campeonato aberto. No interno, quem organiza é a diretoria do clube.</summary>
    public bool IsOrganizer(Guid personId) => _organizers.Any(o => o.PersonId == personId);

    public void AddOrganizer(Guid personId)
    {
        EnsureOpen();
        Guard.Ensure(!IsOrganizer(personId), "Esta pessoa já é organizadora.");
        Guard.Ensure(_organizers.Count < 20, "O campeonato aceita até 20 organizadores.");
        _organizers.Add(new TournamentOrganizer(personId));
    }

    public void RemoveOrganizer(Guid personId)
    {
        Guard.Ensure(personId != CreatorId, "Quem criou o campeonato não pode sair da organização.");
        Guard.Ensure(_organizers.RemoveAll(o => o.PersonId == personId) > 0, "Esta pessoa não é organizadora.");
    }

    public Entrant GetEntrant(Guid entrantId) =>
        _entrants.Find(e => e.Id == entrantId) ?? throw new DomainException("Participante não encontrado.");

    public Entrant? FindByPerson(Guid personId) => _entrants.Find(e => e.PersonId == personId);

    public Entrant? FindByClub(Guid clubId) => _entrants.Find(e => e.ClubId == clubId);

    public IEnumerable<EntrantPlayer> PlayersOf(Guid entrantId) => _players.Where(p => p.EntrantId == entrantId);

    /// <summary>Convida uma pessoa (que joga por si ou monta uma equipe). Se ela já tinha pedido, entra na hora.</summary>
    public void InvitePerson(Guid personId)
    {
        EnsureOpen();
        Guard.Ensure(Kind != TournamentKind.Clubs, "Este campeonato é entre clubes: convide um clube.");
        Invite(FindByPerson(personId), () => new Entrant(EntrantStatus.Invited) { PersonId = personId });
    }

    public void InviteClub(Guid clubId)
    {
        EnsureOpen();
        Guard.Ensure(Kind == TournamentKind.Clubs, "Este campeonato não é entre clubes.");
        Invite(FindByClub(clubId), () => new Entrant(EntrantStatus.Invited) { ClubId = clubId });
    }

    /// <summary>A pessoa se inscreve: aceita o convite que recebeu ou pede para entrar. Quem organiza entra direto.</summary>
    /// <param name="team">Obrigatória no campeonato por equipes, em que a pessoa vira responsável pela equipe.</param>
    public Entrant Enter(Guid personId, TeamSheet? team)
    {
        EnsureOpen();
        Guard.Ensure(Kind != TournamentKind.Clubs, "Este campeonato é entre clubes.");
        var entrant = Enter(FindByPerson(personId), IsOrganizer(personId), () => new Entrant(EntrantStatus.Requested) { PersonId = personId });
        if (Kind == TournamentKind.Teams)
        {
            Apply(entrant, team ?? throw new DomainException("Informe a equipe."));
        }

        return entrant;
    }

    /// <summary>O clube se inscreve, pela diretoria dele.</summary>
    public Entrant EnterClub(Guid clubId, Guid byPersonId)
    {
        EnsureOpen();
        Guard.Ensure(Kind == TournamentKind.Clubs, "Este campeonato não é entre clubes.");
        return Enter(FindByClub(clubId), IsOrganizer(byPersonId), () => new Entrant(EntrantStatus.Requested) { ClubId = clubId });
    }

    /// <summary>O organizador coloca uma equipe direto, sem responsável.</summary>
    public Entrant AddTeam(TeamSheet team)
    {
        EnsureRegistration();
        Guard.Ensure(Kind == TournamentKind.Teams, "Este campeonato não é por equipes.");
        EnsureSpot();
        var entrant = new Entrant(EntrantStatus.Accepted);
        _entrants.Add(entrant);
        Apply(entrant, team);
        return entrant;
    }

    /// <summary>O organizador coloca um competidor sem conta, só pelo nome.</summary>
    public Entrant AddCompetitor(string name)
    {
        EnsureRegistration();
        Guard.Ensure(Kind == TournamentKind.Individual, "Este campeonato não é individual.");
        EnsureSpot();
        var text = Guard.Text(name, "Nome do competidor", 40);
        EnsureNewName(null, text);
        var entrant = new Entrant(EntrantStatus.Accepted) { Name = text };
        _entrants.Add(entrant);
        return entrant;
    }

    public void AcceptRequest(Guid entrantId)
    {
        EnsureRegistration();
        var entrant = GetEntrant(entrantId);
        Guard.Ensure(entrant.Status == EntrantStatus.Requested, "Não há pedido para aceitar.");
        EnsureSpot();
        entrant.Status = EntrantStatus.Accepted;
    }

    /// <summary>Nome, cor e jogadores da equipe podem mudar até o campeonato terminar.</summary>
    public void UpdateTeam(Guid entrantId, TeamSheet team)
    {
        Guard.Ensure(Status != TournamentStatus.Finished, "O campeonato já terminou.");
        Guard.Ensure(Kind == TournamentKind.Teams, "Este campeonato não é por equipes.");
        var entrant = GetEntrant(entrantId);
        Guard.Ensure(entrant.Status != EntrantStatus.Invited, "A equipe ainda não respondeu ao convite.");
        Apply(entrant, team);
    }

    /// <summary>Retira a inscrição, recusa o pedido ou desfaz o convite.</summary>
    public void RemoveEntrant(Guid entrantId)
    {
        EnsureRegistration();
        _entrants.Remove(GetEntrant(entrantId));
        _players.RemoveAll(p => p.EntrantId == entrantId);
    }

    /// <summary>Tira a pessoa da equipe em que ela joga, se houver. Os gols, as assistências e os cartões dela saem; os placares não mudam.</summary>
    public void RemovePlayer(Guid personId)
    {
        _stats.RemoveAll(g => _players.Exists(p => p.Id == g.PlayerId && p.PersonId == personId));
        _players.RemoveAll(p => p.PersonId == personId);
    }

    /// <summary>Só no interno há gente sem conta que depois é ligada a uma conta.</summary>
    public void ReplacePerson(Guid fromId, Guid toId)
    {
        if (_players.Exists(p => p.PersonId == toId))
        {
            RemovePlayer(fromId);
        }

        foreach (var player in _players.Where(p => p.PersonId == fromId))
        {
            player.PersonId = toId;
        }
    }

    /// <summary>Se ficaria sem ninguém para organizar, antes de terminar, caso a pessoa excluísse a conta.</summary>
    public bool DependsOn(Guid personId) => Status != TournamentStatus.Finished && _organizers.Count == 1 && IsOrganizer(personId);

    /// <summary>
    /// Tira quem excluiu a conta da organização e, com as inscrições abertas, também da disputa. Depois do sorteio, os jogos ficam
    /// como estão. O organizador mais antigo assume o lugar de quem criou; sem nenhum, o campeonato sai da busca.
    /// </summary>
    public void Forget(Guid personId)
    {
        if (DependsOn(personId))
        {
            IsPublic = false;
        }

        _organizers.RemoveAll(o => o.PersonId == personId);
        if (CreatorId == personId)
        {
            CreatorId = _organizers.OrderBy(o => o.Id).FirstOrDefault()?.PersonId;
        }

        if (Status == TournamentStatus.Registration)
        {
            RemovePlayer(personId);
            if (FindByPerson(personId) is { } entrant && (Kind == TournamentKind.Individual || entrant.Status != EntrantStatus.Accepted))
            {
                RemoveEntrant(entrant.Id);
            }
        }

        // A equipe continua, sem responsável: quem organiza cuida dela.
        if (Kind == TournamentKind.Teams && FindByPerson(personId) is { } team)
        {
            team.PersonId = null;
        }
    }

    /// <summary>Encerra as inscrições e gera os jogos. A ordem recebida é a do sorteio, com todos os <see cref="Competitors"/>.</summary>
    public void Start(IReadOnlyList<Guid> drawOrder)
    {
        EnsureRegistration();
        // Quem não respondeu até o sorteio fica de fora.
        _players.RemoveAll(p => GetEntrant(p.EntrantId).Status != EntrantStatus.Accepted);
        _entrants.RemoveAll(e => e.Status != EntrantStatus.Accepted);
        Guard.Ensure(_entrants.Count >= 2, "Inscreva pelo menos dois participantes.");
        Guard.Ensure(
            drawOrder.Count == _entrants.Count && _entrants.Select(e => e.Id).ToHashSet().SetEquals(drawOrder),
            "O sorteio precisa ter todos os participantes.");

        switch (Format)
        {
            case TournamentFormat.League:
                AddRounds(drawOrder, group: null);
                Status = TournamentStatus.Rounds;
                break;
            case TournamentFormat.Knockout:
                AddBracket(drawOrder);
                break;
            default:
                AddGroups(drawOrder);
                Status = TournamentStatus.Rounds;
                break;
        }
    }

    /// <summary>Com os grupos encerrados, monta o mata-mata: melhores colocados contra os piores classificados.</summary>
    public void StartKnockout()
    {
        Guard.Ensure(
            Format == TournamentFormat.GroupsAndKnockout && Status == TournamentStatus.Rounds,
            "O campeonato não está na fase de grupos.");
        Guard.Ensure(_fixtures.All(f => f.HasResult), "Ainda há jogos da fase de grupos sem resultado.");

        var standings = Enumerable.Range(1, GroupCount).Select(g => StandingsOf(g)).ToList();
        AddBracket([.. Enumerable.Range(0, QualifiersPerGroup).SelectMany(place => standings.Select(s => s[place].EntrantId))]);
    }

    public void Schedule(Guid fixtureId, DateTimeOffset? playsAt) => GetFixture(fixtureId).PlaysAt = playsAt;

    /// <summary>Registra ou corrige um placar. No mata-mata, empate exige pênaltis e o vencedor avança.</summary>
    /// <param name="stats">Gols, assistências e cartões, sem os gols do desempate. Opcional; substitui o que havia antes.</param>
    public void RegisterResult(
        Guid fixtureId, int homeScore, int awayScore, PenaltyScore? penalties = null, IReadOnlyCollection<PlayerStats>? stats = null)
    {
        var fixture = GetFixture(fixtureId);
        ModalityRules.EnsureScore(homeScore, awayScore, AllowsDraw);
        Guard.Ensure(
            fixture is { HomeId: not null, AwayId: not null }, "Os participantes deste jogo ainda não estão definidos.");
        EnsurePenalties(fixture.IsKnockout && homeScore == awayScore, penalties);
        EnsureCanChangeResult(fixture);
        SetStats(fixture, homeScore, awayScore, PlayerStats.Read(Modality, stats));

        (fixture.HomeScore, fixture.AwayScore) = (homeScore, awayScore);
        (fixture.HomePenalties, fixture.AwayPenalties) = (penalties?.Home, penalties?.Away);

        if (fixture.IsKnockout)
        {
            Advance(fixture);
        }
        else if (Format == TournamentFormat.League && _fixtures.All(f => f.HasResult))
        {
            ChampionId = StandingsOf(null)[0].EntrantId;
            Status = TournamentStatus.Finished;
        }
    }

    /// <summary>Classificação geral (nulo) ou de um grupo.</summary>
    public IReadOnlyList<StandingLine> StandingsOf(int? group) => TeamStandings.Calculate(
        Scoring,
        [.. Competitors.Where(e => e.Group == group).Select(e => e.Id)],
        _fixtures.Where(f => !f.IsKnockout && f.Group == group));

    private void SetStats(Fixture fixture, int homeScore, int awayScore, IReadOnlyDictionary<Guid, PlayerStats> byPlayer)
    {
        IEnumerable<PlayerStats> Of(Guid? entrantId) => PlayersOf(entrantId!.Value).Where(p => byPlayer.ContainsKey(p.Id)).Select(p => byPlayer[p.Id]);
        Guard.Ensure(
            Of(fixture.HomeId).Concat(Of(fixture.AwayId)).Count() == byPlayer.Count, "Só jogadores das duas equipes podem ter gols, assistências ou cartões.");
        PlayerStats.EnsureFit(Of(fixture.HomeId), homeScore);
        PlayerStats.EnsureFit(Of(fixture.AwayId), awayScore);

        _stats.RemoveAll(s => s.FixtureId == fixture.Id && !byPlayer.ContainsKey(s.PlayerId));
        foreach (var stats in byPlayer.Values)
        {
            var line = _stats.Find(s => s.FixtureId == fixture.Id && s.PlayerId == stats.PlayerId);
            if (line is null)
            {
                line = new FixtureStats(fixture.Id, stats.PlayerId);
                _stats.Add(line);
            }

            line.Set(stats);
        }
    }

    private static void EnsurePenalties(bool needed, PenaltyScore? penalties)
    {
        if (!needed)
        {
            Guard.Ensure(penalties is null, "O desempate só vale para empate no mata-mata.");
            return;
        }

        Guard.Ensure(
            penalties is { Home: >= 0, Away: >= 0 } && penalties.Home != penalties.Away,
            "Empate no mata-mata: informe o placar do desempate, com um vencedor.");
    }

    private void EnsureCanChangeResult(Fixture fixture)
    {
        if (fixture.IsKnockout)
        {
            Guard.Ensure(
                NextOf(fixture) is not { HasResult: true }, "O jogo seguinte já tem resultado; este placar não pode mais mudar.");
        }
        else
        {
            Guard.Ensure(!_fixtures.Any(f => f.IsKnockout), "O mata-mata já começou; a fase de grupos está encerrada.");
        }
    }

    private void AddGroups(IReadOnlyList<Guid> drawOrder)
    {
        // Cada grupo precisa de alguém eliminado; senão a fase de grupos não decide nada.
        var minimum = GroupCount * (QualifiersPerGroup + 1);
        Guard.Ensure(
            _entrants.Count >= minimum,
            $"São necessárias pelo menos {minimum} participantes para {GroupCount} grupos com {QualifiersPerGroup} classificados.");

        for (var i = 0; i < drawOrder.Count; i++)
        {
            _entrants.Single(e => e.Id == drawOrder[i]).Group = (i % GroupCount) + 1;
        }

        for (var group = 1; group <= GroupCount; group++)
        {
            AddRounds([.. drawOrder.Where((_, i) => i % GroupCount == group - 1)], group);
        }
    }

    private void AddRounds(IReadOnlyList<Guid> teams, int? group)
    {
        var rounds = FixtureGenerator.RoundRobin(teams);
        for (var leg = 0; leg < (DoubleRound ? 2 : 1); leg++)
        {
            for (var r = 0; r < rounds.Count; r++)
            {
                for (var slot = 0; slot < rounds[r].Count; slot++)
                {
                    var (first, second) = rounds[r][slot];
                    var (home, away) = leg == 0 ? (first, second) : (second, first);
                    _fixtures.Add(new Fixture(false, (leg * rounds.Count) + r + 1, slot, home, away, group));
                }
            }
        }
    }

    private void AddBracket(IReadOnlyList<Guid> seeds)
    {
        var groupOf = _entrants.ToDictionary(e => e.Id, e => e.Group);
        var firstRound = FixtureGenerator.Bracket(seeds, (a, b) => groupOf[a] is not null && groupOf[a] == groupOf[b]);

        for (var slot = 0; slot < firstRound.Count; slot++)
        {
            // Quem folga não tem jogo na primeira fase.
            if (firstRound[slot].Away is not null)
            {
                _fixtures.Add(new Fixture(true, 1, slot, firstRound[slot].Home, firstRound[slot].Away));
            }
        }

        for (int games = firstRound.Count / 2, round = 2; games >= 1; games /= 2, round++)
        {
            for (var slot = 0; slot < games; slot++)
            {
                _fixtures.Add(new Fixture(true, round, slot, null, null));
            }
        }

        for (var slot = 0; slot < firstRound.Count; slot++)
        {
            if (firstRound[slot].Away is null)
            {
                PlaceInNext(1, slot, firstRound[slot].Home);
            }
        }

        Status = TournamentStatus.Knockout;
    }

    private void Advance(Fixture fixture)
    {
        var winner = fixture.WinnerId!.Value;
        if (NextOf(fixture) is null)
        {
            ChampionId = winner;
            Status = TournamentStatus.Finished;
            return;
        }

        PlaceInNext(fixture.Round, fixture.Slot, winner);
    }

    private void PlaceInNext(int round, int slot, Guid teamId)
    {
        var next = _fixtures.Single(f => f.IsKnockout && f.Round == round + 1 && f.Slot == slot / 2);
        if (slot % 2 == 0)
        {
            next.HomeId = teamId;
        }
        else
        {
            next.AwayId = teamId;
        }
    }

    private Fixture? NextOf(Fixture fixture) =>
        _fixtures.Find(f => f.IsKnockout && f.Round == fixture.Round + 1 && f.Slot == fixture.Slot / 2);

    private Fixture GetFixture(Guid fixtureId) =>
        _fixtures.Find(f => f.Id == fixtureId) ?? throw new DomainException("Jogo não encontrado.");

    private void Invite(Entrant? existing, Func<Entrant> create)
    {
        EnsureRegistration();
        EnsureSpot();
        if (existing is null)
        {
            _entrants.Add(create());
            return;
        }

        Guard.Ensure(existing.Status == EntrantStatus.Requested, "Este participante já foi convidado ou já está inscrito.");
        existing.Status = EntrantStatus.Accepted;
    }

    private Entrant Enter(Entrant? existing, bool isOrganizer, Func<Entrant> create)
    {
        EnsureRegistration();
        if (existing is not null)
        {
            Guard.Ensure(existing.Status == EntrantStatus.Invited, "Já há uma inscrição ou um pedido em seu nome.");
            EnsureSpot();
            existing.Status = EntrantStatus.Accepted;
            return existing;
        }

        Guard.Ensure(IsPublic || isOrganizer, "Este campeonato é privado: só entra quem for convidado.");
        EnsureSpot();
        var entrant = create();
        entrant.Status = isOrganizer ? EntrantStatus.Accepted : EntrantStatus.Requested;
        _entrants.Add(entrant);
        return entrant;
    }

    private void Apply(Entrant entrant, TeamSheet team)
    {
        var name = Guard.Text(team.Name, "Nome da equipe", 40);
        EnsureNewName(entrant.Id, name);
        entrant.Name = name;
        entrant.Color = Guard.Color(team.Color);

        var ids = team.PersonIds.Distinct().ToHashSet();
        var guests = team.GuestNames.Select(n => Guard.Text(n, "Nome do jogador", 40)).Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();
        Guard.Ensure(ids.Count + guests.Count <= 60, "A equipe aceita até 60 jogadores.");
        Guard.Ensure(
            !_players.Exists(p => p.EntrantId != entrant.Id && p.PersonId is { } id && ids.Contains(id)), "Há jogador que já está em outra equipe deste campeonato.");
        bool Leaves(EntrantPlayer p) => p.EntrantId == entrant.Id && (p.PersonId is { } id ? !ids.Contains(id) : !guests.Contains(p.Name!));
        Guard.Ensure(
            !_stats.Exists(g => _players.Exists(p => p.Id == g.PlayerId && Leaves(p))),
            "Quem já tem gols, assistências ou cartões no campeonato não pode sair da equipe. Corrija antes os placares.");
        _players.RemoveAll(Leaves);
        _players.AddRange(ids.Where(id => !_players.Exists(p => p.PersonId == id)).Select(id => new EntrantPlayer(entrant.Id, id, null)));
        _players.AddRange(guests.Where(n => !PlayersOf(entrant.Id).Any(p => p.Name == n)).Select(n => new EntrantPlayer(entrant.Id, null, n)).ToList());
    }

    private void EnsureNewName(Guid? entrantId, string name) => Guard.Ensure(
        !_entrants.Exists(e => e.Id != entrantId && string.Equals(e.Name, name, StringComparison.CurrentCultureIgnoreCase)), "Já há um participante com este nome.");

    private void EnsureSpot() => Guard.Ensure(Competitors.Count() < MaxEntrants, $"O campeonato aceita até {MaxEntrants} participantes.");

    private void EnsureOpen() => Guard.Ensure(ClubId is null, "O campeonato interno é só para membros do clube.");

    private void EnsureRegistration() =>
        Guard.Ensure(Status == TournamentStatus.Registration, "As inscrições deste campeonato já foram encerradas.");
}
