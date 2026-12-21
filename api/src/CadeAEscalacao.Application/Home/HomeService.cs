using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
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

public sealed record HomeAlert(string Kind, Guid ClubId, string ClubName, Guid? TournamentId, string Text);

public sealed record HomeResponse(
    IReadOnlyList<HomeGame> Games, IReadOnlyList<HomeChampionship> Championships, IReadOnlyList<HomeAlert> Alerts);

/// <summary>Resumo da tela inicial: próximos jogos, posição em cada campeonato e pendências da diretoria.</summary>
public sealed class HomeService(
    ClubAccess access,
    IClubRepository clubs,
    IChampionshipRepository championships,
    IGameDayRepository gameDays,
    ITournamentRepository tournaments,
    TimeProvider clock)
{
    public async Task<HomeResponse> GetAsync(CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        var myClubs = (await clubs.ListByMemberAsync(me, ct)).ToDictionary(c => c.Id);
        var mine = (await championships.ListByClubsAsync([.. myClubs.Keys], ct)).Where(c => c.FindPlayer(me) is not null).ToList();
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
            var line = IndividualRanking.Calculate(c.Scoring, days[c.Id].Where(d => season is null || season.Contains(d.Date)))
                .FirstOrDefault(l => l.PersonId == me);
            return new HomeChampionship(
                c.Id, c.Name, myClubs[c.ClubId].Name, line?.Place, line?.Points ?? 0, line?.Games ?? 0, line?.Performance ?? 0, season?.Name);
        });

        return new HomeResponse([.. games], [.. positions.OrderBy(c => c.Name)], await AlertsAsync(myClubs, me, ct));
    }

    private async Task<IReadOnlyList<HomeAlert>> AlertsAsync(
        Dictionary<Guid, Domain.Clubs.Club> myClubs, Guid me, CancellationToken ct)
    {
        var board = myClubs.Values.Where(c => c.IsBoard(me)).ToList();
        var alerts = board.Where(c => c.JoinRequests.Count > 0).Select(c => new HomeAlert(
            "JoinRequest", c.Id, c.Name, null,
            c.JoinRequests.Count == 1 ? "1 pessoa pediu para entrar no clube." : $"{c.JoinRequests.Count} pessoas pediram para entrar no clube.")).ToList();

        foreach (var tournament in await tournaments.ListByClubsAsync([.. board.Select(c => c.Id)], ct))
        {
            alerts.AddRange(tournament.Invitations
                .Where(i => i.Status == InvitationStatus.Pending && board.Exists(c => c.Id == i.ClubId))
                .Select(i => new HomeAlert("Invitation", i.ClubId, myClubs[i.ClubId].Name, tournament.Id, $"Convite para disputar {tournament.Name}.")));
        }

        return alerts;
    }
}
