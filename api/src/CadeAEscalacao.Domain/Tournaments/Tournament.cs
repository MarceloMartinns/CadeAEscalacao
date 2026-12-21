using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Tournaments;

/// <summary>
/// Campeonato por equipe. Um clube organiza e convida outros; cada clube pode inscrever várias equipes,
/// que podem se enfrentar (ex.: Aurora Roxo x Aurora Verde).
/// </summary>
public sealed class Tournament : AggregateRoot
{
    private readonly List<ClubInvitation> _invitations = [];
    private readonly List<TournamentTeam> _teams = [];
    private readonly List<Fixture> _fixtures = [];

    private Tournament(Guid organizerClubId, Modality modality)
    {
        OrganizerClubId = organizerClubId;
        Modality = modality;
    }

    public Guid OrganizerClubId { get; private init; }

    public Modality Modality { get; private init; }

    public string Name { get; private set; } = "";

    public TournamentFormat Format { get; private set; }

    public ScoringRule Scoring { get; private set; } = ScoringRule.Default;

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public bool DoubleRound { get; private set; }

    public int GroupCount { get; private set; }

    public int QualifiersPerGroup { get; private set; }

    public TournamentStatus Status { get; private set; }

    public Guid? ChampionTeamId { get; private set; }

    public IReadOnlyList<ClubInvitation> Invitations => _invitations;

    public IReadOnlyList<TournamentTeam> Teams => _teams;

    public IReadOnlyList<Fixture> Fixtures => _fixtures;

    public static Tournament Create(Guid organizerClubId, Modality modality, TournamentSettings settings)
    {
        var tournament = new Tournament(organizerClubId, modality);
        tournament.Configure(settings);
        tournament._invitations.Add(new ClubInvitation(organizerClubId, InvitationStatus.Accepted));
        return tournament;
    }

    public void Configure(TournamentSettings settings)
    {
        EnsureRegistration();
        settings.Scoring.EnsureValid();
        Guard.InRange(settings.GroupCount, 2, 16, "Grupos");
        Guard.InRange(settings.QualifiersPerGroup, 1, 8, "Classificados por grupo");

        Name = Guard.Text(settings.Name, "Nome do campeonato");
        Format = settings.Format;
        Scoring = settings.Scoring;
        DoubleRound = settings.DoubleRound;
        GroupCount = settings.GroupCount;
        QualifiersPerGroup = settings.QualifiersPerGroup;
        Reschedule(settings.StartsOn, settings.EndsOn);
    }

    /// <summary>As datas podem mudar a qualquer momento, mesmo com os jogos sorteados.</summary>
    public void Reschedule(DateOnly startsOn, DateOnly endsOn)
    {
        Guard.Period(startsOn, endsOn);
        StartsOn = startsOn;
        EndsOn = endsOn;
    }

    public bool IsParticipant(Guid clubId) =>
        _invitations.Any(i => i.ClubId == clubId && i.Status == InvitationStatus.Accepted);

    public void Invite(Guid clubId)
    {
        EnsureRegistration();
        var existing = _invitations.Find(i => i.ClubId == clubId);
        Guard.Ensure(existing is null or { Status: InvitationStatus.Declined }, "Este clube já foi convidado.");
        if (existing is null)
        {
            _invitations.Add(new ClubInvitation(clubId, InvitationStatus.Pending));
        }
        else
        {
            existing.Status = InvitationStatus.Pending;
        }
    }

    public void AnswerInvitation(Guid clubId, bool accept)
    {
        EnsureRegistration();
        var invitation = _invitations.Find(i => i.ClubId == clubId && i.Status == InvitationStatus.Pending)
            ?? throw new DomainException("Não há convite pendente para este clube.");
        invitation.Status = accept ? InvitationStatus.Accepted : InvitationStatus.Declined;
    }

    public void RegisterTeam(Team team)
    {
        EnsureRegistration();
        Guard.Ensure(IsParticipant(team.ClubId), "O clube precisa aceitar o convite antes de inscrever equipes.");
        Guard.Ensure(team.Modality == Modality, "A equipe é de outra modalidade.");
        Guard.Ensure(_teams.All(t => t.TeamId != team.Id), "Esta equipe já está inscrita.");
        Guard.Ensure(_teams.Count < 64, "O campeonato aceita até 64 equipes.");
        _teams.Add(new TournamentTeam(team.Id, team.ClubId));
    }

    public void UnregisterTeam(Guid teamId)
    {
        EnsureRegistration();
        _teams.RemoveAll(t => t.TeamId == teamId);
    }

    /// <summary>Encerra as inscrições e gera os jogos. A ordem recebida é a do sorteio.</summary>
    public void Start(IReadOnlyList<Guid> drawOrder)
    {
        EnsureRegistration();
        Guard.Ensure(_teams.Count >= 2, "Inscreva pelo menos duas equipes.");
        Guard.Ensure(
            drawOrder.Count == _teams.Count && _teams.Select(t => t.TeamId).ToHashSet().SetEquals(drawOrder),
            "O sorteio precisa ter todas as equipes.");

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
        AddBracket([.. Enumerable.Range(0, QualifiersPerGroup).SelectMany(place => standings.Select(s => s[place].TeamId))]);
    }

    public void Schedule(Guid fixtureId, DateTimeOffset? playsAt) => GetFixture(fixtureId).PlaysAt = playsAt;

    /// <summary>Registra ou corrige um placar. No mata-mata, empate exige pênaltis e o vencedor avança.</summary>
    public void RegisterResult(Guid fixtureId, int homeScore, int awayScore, PenaltyScore? penalties = null)
    {
        var fixture = GetFixture(fixtureId);
        ModalityRules.For(Modality).EnsureScore(homeScore, awayScore);
        Guard.Ensure(
            fixture is { HomeTeamId: not null, AwayTeamId: not null }, "As equipes deste jogo ainda não estão definidas.");
        EnsurePenalties(fixture.IsKnockout && homeScore == awayScore, penalties);
        EnsureCanChangeResult(fixture);

        (fixture.HomeScore, fixture.AwayScore) = (homeScore, awayScore);
        (fixture.HomePenalties, fixture.AwayPenalties) = (penalties?.Home, penalties?.Away);

        if (fixture.IsKnockout)
        {
            Advance(fixture);
        }
        else if (Format == TournamentFormat.League && _fixtures.All(f => f.HasResult))
        {
            ChampionTeamId = StandingsOf(null)[0].TeamId;
            Status = TournamentStatus.Finished;
        }
    }

    /// <summary>Classificação geral (nulo) ou de um grupo.</summary>
    public IReadOnlyList<StandingLine> StandingsOf(int? group) => TeamStandings.Calculate(
        Scoring,
        [.. _teams.Where(t => t.Group == group).Select(t => t.TeamId)],
        _fixtures.Where(f => !f.IsKnockout && f.Group == group));

    private static void EnsurePenalties(bool needed, PenaltyScore? penalties)
    {
        if (!needed)
        {
            Guard.Ensure(penalties is null, "Pênaltis só valem para empate no mata-mata.");
            return;
        }

        Guard.Ensure(
            penalties is { Home: >= 0, Away: >= 0 } && penalties.Home != penalties.Away,
            "Empate no mata-mata: informe o placar dos pênaltis, com um vencedor.");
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
            _teams.Count >= minimum,
            $"São necessárias pelo menos {minimum} equipes para {GroupCount} grupos com {QualifiersPerGroup} classificados.");

        for (var i = 0; i < drawOrder.Count; i++)
        {
            _teams.Single(t => t.TeamId == drawOrder[i]).Group = (i % GroupCount) + 1;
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
        var groupOf = _teams.ToDictionary(t => t.TeamId, t => t.Group);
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
            ChampionTeamId = winner;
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
            next.HomeTeamId = teamId;
        }
        else
        {
            next.AwayTeamId = teamId;
        }
    }

    private Fixture? NextOf(Fixture fixture) =>
        _fixtures.Find(f => f.IsKnockout && f.Round == fixture.Round + 1 && f.Slot == fixture.Slot / 2);

    private Fixture GetFixture(Guid fixtureId) =>
        _fixtures.Find(f => f.Id == fixtureId) ?? throw new DomainException("Jogo não encontrado.");

    private void EnsureRegistration() =>
        Guard.Ensure(Status == TournamentStatus.Registration, "As inscrições deste campeonato já foram encerradas.");
}
