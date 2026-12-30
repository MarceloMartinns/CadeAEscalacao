using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.Moderation;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Application.Home;

/// <summary>O que esta pessoa precisa saber ou fazer no jogo.</summary>
public enum HomeGameAction
{
    None,
    AssignSides,
    ChooseSide,
}

public sealed record HomeGame(
    Guid Id, Guid ChampionshipId, string ChampionshipName, string ClubName, DateOnly Date, GameDayStatus Status, bool IsOnTheList, HomeGameAction Action);

public sealed record HomeChampionship(
    Guid Id, string Name, string ClubName, int? Place, int Points, int Games, decimal Performance, string? SeasonName);

/// <summary>Próximo amistoso de um dos meus clubes.</summary>
/// <param name="IsGoing">Minha resposta. Nula: ainda não respondi, e a tela avisa.</param>
/// <param name="IsWaiting">Estou na lista, mas esperando vaga.</param>
public sealed record HomeFriendly(
    Guid Id, Guid ClubId, string ClubName, string OpponentName, Modality Modality, DateTimeOffset PlaysAt, string? Location,
    FriendlyStatus Status, bool? IsGoing, bool IsWaiting, int GoingCount, int? MaxPlayers);

/// <param name="Kind">JoinRequest, Tournament (convite ou pedidos de um campeonato), FriendlyInvitation, ClubInvitation (convite para mim) ou ImageReport (fotos denunciadas que posso analisar).</param>
/// <param name="ClubId">Nulo no aviso de campeonato e no de fotos denunciadas, que não são de um clube só.</param>
/// <param name="Title">Nome do clube ou do campeonato.</param>
public sealed record HomeAlert(string Kind, Guid? ClubId, string Title, Guid? TournamentId, string Text);

public sealed record HomeResponse(
    IReadOnlyList<HomeGame> Games, IReadOnlyList<HomeFriendly> Friendlies, IReadOnlyList<HomeChampionship> Championships, IReadOnlyList<HomeAlert> Alerts);

/// <summary>Resumo da tela inicial: próximos jogos, posição em cada campeonato e pendências da diretoria.</summary>
public sealed class HomeService(
    ClubAccess access,
    IClubRepository clubs,
    IChampionshipRepository championships,
    IGameDayRepository gameDays,
    ITournamentRepository tournaments,
    IFriendlyRepository friendlies,
    ImageReportService imageReports,
    TimeProvider clock)
{
    public async Task<HomeResponse> GetAsync(CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        var myClubs = (await clubs.ListByMemberAsync(me, ct)).ToDictionary(c => c.Id);
        var mine = await championships.ListByClubsAsync([.. myClubs.Keys], ct);
        var days = (await gameDays.ListByChampionshipsAsync([.. mine.Select(c => c.Id)], ct)).ToLookup(d => d.ChampionshipId);
        var today = clock.Today();

        var games = mine
            .SelectMany(c => days[c.Id]
                .Where(d => d.Status is not (GameDayStatus.Finished or GameDayStatus.Cancelled))
                .Select(d =>
                {
                    var entry = d.FindByPerson(me);
                    var action = entry is null ? HomeGameAction.None
                        : d.Status == GameDayStatus.Drafting && d.CoachEntryId == entry.Id ? HomeGameAction.AssignSides
                        : d.Status == GameDayStatus.WaitingPartnerChoice && d.PartnerEntryId == entry.Id ? HomeGameAction.ChooseSide
                        : HomeGameAction.None;
                    return new HomeGame(d.Id, c.Id, c.Name, myClubs[c.ClubId].Name, d.Date, d.Status, entry is { IsOut: false }, action);
                }))
            .OrderBy(g => g.Date);

        var positions = mine.Select(c =>
        {
            var season = c.Seasons.FirstOrDefault(s => s.Contains(today));
            var line = IndividualRanking.Calculate(c.Scoring, c.RankingFor(season, today), days[c.Id].Where(d => season is null || season.Contains(d.Date)))
                .FirstOrDefault(l => l.PersonId == me);
            return new HomeChampionship(
                c.Id, c.Name, myClubs[c.ClubId].Name, line?.Place, line?.Points ?? 0, line?.Games ?? 0, line?.Performance ?? 0, season?.Name);
        });

        var now = clock.GetUtcNow();
        var upcoming = (await friendlies.ListByClubsAsync([.. myClubs.Keys], ct)).Where(f => f.IsOpen && f.PlaysAt > now).OrderBy(f => f.PlaysAt).ToList();
        var opponents = (await clubs.ListAsync([.. upcoming.SelectMany(f => new[] { f.ClubId, f.OpponentClubId ?? f.ClubId }).Distinct()], ct))
            .ToDictionary(c => c.Id, c => c.Name);
        string OpponentOf(Friendly f, Guid clubId) =>
            clubId != f.ClubId ? opponents[f.ClubId] : f.OpponentClubId is { } id ? opponents[id] : f.OpponentName!;

        var friendlyCards =
            from f in upcoming
            from club in myClubs.Values
            let answer = f.FindEntry(me)
            // Quem é dos dois clubes e já joga por um não é chamado pelo outro.
            where f.HasListFor(club.Id) && (answer is not { IsGoing: true } || answer.ClubId == club.Id)
            let list = f.ListOf(club.Id)
            select new HomeFriendly(
                f.Id, club.Id, club.Name, OpponentOf(f, club.Id), f.Modality, f.PlaysAt, f.Location, f.Status,
                answer?.ClubId == club.Id ? answer.IsGoing : null, list.Waiting.Contains(me), list.Going.Count, f.MaxPlayers);

        var alerts = await AlertsAsync(myClubs, me, ct);
        var invitations =
            from f in upcoming
            where f.Status == FriendlyStatus.Proposed && f.OpponentClubId is not null
            join club in myClubs.Values on f.OpponentClubId equals club.Id
            where club.IsBoard(me)
            select new HomeAlert("FriendlyInvitation", club.Id, club.Name, null, $"{opponents[f.ClubId]} convidou o clube para um amistoso.");

        var invitedTo = (await clubs.ListInvitingAsync(me, ct)).OrderBy(c => c.Name)
            .Select(c => new HomeAlert("ClubInvitation", c.Id, c.Name, null, "Você foi convidado para entrar no clube."));

        var reported = (await imageReports.ListAsync(ct)).Count;
        HomeAlert[] toReview = reported == 0 ? [] : [new HomeAlert(
            "ImageReport", null, "Fotos denunciadas", null, reported == 1 ? "1 imagem espera a sua análise." : $"{reported} imagens esperam a sua análise.")];

        return new HomeResponse([.. games], [.. friendlyCards], [.. positions.OrderBy(c => c.Name)], [.. toReview, .. invitedTo, .. alerts, .. invitations]);
    }

    private async Task<IReadOnlyList<HomeAlert>> AlertsAsync(
        Dictionary<Guid, Domain.Clubs.Club> myClubs, Guid me, CancellationToken ct)
    {
        var board = myClubs.Values.Where(c => c.IsBoard(me)).ToList();
        var alerts = board.Where(c => c.JoinRequests.Count > 0).Select(c => new HomeAlert(
            "JoinRequest", c.Id, c.Name, null,
            c.JoinRequests.Count == 1 ? "1 pessoa pediu para entrar no clube." : $"{c.JoinRequests.Count} pessoas pediram para entrar no clube.")).ToList();

        foreach (var tournament in (await tournaments.ListOpenOfAsync(me, [.. board.Select(c => c.Id)], ct)).Where(t => t.Status == TournamentStatus.Registration).OrderBy(t => t.Name))
        {
            HomeAlert Alert(string text) => new("Tournament", null, tournament.Name, tournament.Id, text);
            alerts.AddRange(tournament.Entrants.Where(e => e.Status == EntrantStatus.Invited)
                .Where(e => e.PersonId == me || board.Exists(c => c.Id == e.ClubId))
                .Select(e => Alert(e.ClubId is { } clubId ? $"{myClubs[clubId].Name} foi convidado para o campeonato." : "Você foi convidado para o campeonato.")));

            var requests = tournament.Entrants.Count(e => e.Status == EntrantStatus.Requested);
            if (requests > 0 && tournament.IsOrganizer(me))
            {
                alerts.Add(Alert(requests == 1 ? "1 pedido de inscrição para responder." : $"{requests} pedidos de inscrição para responder."));
            }
        }

        return alerts;
    }
}
