using CadeAEscalacao.Application.Championships;
using CadeAEscalacao.Application.GameDays;
using CadeAEscalacao.Application.Tournaments;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Api.Endpoints;

internal sealed record AddPlayerRequest(Guid PersonId, PlayerKind Kind);

internal sealed record PairRequest(Guid FirstId, Guid SecondId);

internal sealed record RotationRequest(IReadOnlyList<Guid> PersonIds);

internal sealed record OpenGameDayRequest(DateOnly Date, Guid CoachPersonId, IReadOnlyList<Guid> AbsentPersonIds);

internal sealed record GameDateRequest(DateOnly Date);

internal sealed record SignUpRequest(IReadOnlyList<Guid>? PersonIds = null);

internal sealed record EntryIdRequest(Guid EntryId);

internal sealed record SidesRequest(IReadOnlyList<Guid> SideA, IReadOnlyList<Guid> SideB);

internal sealed record ChooseSideRequest(Side Side);

internal sealed record ReplaceRequest(Guid EntryId, Guid PersonId);

internal sealed record ScoreRequest(int ScoreA, int ScoreB);

internal sealed record BallotRequest(IReadOnlyList<EntryScore> Scores, Guid? BestEntryId, Guid? WorstEntryId);

internal sealed record ScheduleRequest(DateTimeOffset? PlaysAt);

internal sealed record FixtureResultRequest(int HomeScore, int AwayScore, PenaltyScore? Penalties = null);

internal static class ChampionshipEndpoints
{
    public static void MapChampionshipEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/clubs/{clubId:guid}/championships", (Guid clubId, ChampionshipService service, CancellationToken ct) =>
            service.ListAsync(clubId, ct));
        api.MapPost("/clubs/{clubId:guid}/championships",
            async (Guid clubId, CreateChampionshipRequest request, ChampionshipService service, CancellationToken ct) =>
                new CreatedId(await service.CreateAsync(clubId, request, ct)));

        var one = api.MapGroup("/championships/{id:guid}");
        one.MapGet("/", (Guid id, ChampionshipService service, CancellationToken ct) => service.GetAsync(id, ct));
        one.MapPut("/", (Guid id, ChampionshipRequest request, ChampionshipService service, CancellationToken ct) =>
            service.ConfigureAsync(id, request, ct));
        one.MapGet("/ranking", (Guid id, Guid? seasonId, ChampionshipService service, CancellationToken ct) =>
            service.RankingAsync(id, seasonId, ct));
        one.MapGet("/history", (Guid id, Guid? seasonId, ChampionshipService service, CancellationToken ct) =>
            service.HistoryAsync(id, seasonId, ct));
        one.MapGet("/awards", (Guid id, Guid? seasonId, GameVotingService service, CancellationToken ct) => service.AwardsAsync(id, seasonId, ct));

        one.MapGet("/profiles", (Guid id, Guid? seasonId, PlayerProfileService service, CancellationToken ct) =>
            service.ListAsync(id, seasonId, ct));
        one.MapPost("/players", (Guid id, AddPlayerRequest request, ChampionshipService service, CancellationToken ct) =>
            service.AddPlayerAsync(id, request.PersonId, request.Kind, ct));
        one.MapPut("/players/{personId:guid}", (Guid id, Guid personId, PlayerRequest request, ChampionshipService service, CancellationToken ct) =>
            service.UpdatePlayerAsync(id, personId, request, ct));
        one.MapDelete("/players/{personId:guid}", (Guid id, Guid personId, ChampionshipService service, CancellationToken ct) =>
            service.RemovePlayerAsync(id, personId, ct));

        one.MapPost("/pairs", (Guid id, PairRequest request, ChampionshipService service, CancellationToken ct) =>
            service.CreatePairAsync(id, request.FirstId, request.SecondId, ct));
        one.MapDelete("/pairs/{pairId:guid}", (Guid id, Guid pairId, ChampionshipService service, CancellationToken ct) =>
            service.DissolvePairAsync(id, pairId, ct));
        one.MapPut("/rotation", (Guid id, RotationRequest request, ChampionshipService service, CancellationToken ct) =>
            service.ReorderRotationAsync(id, request.PersonIds, ct));

        one.MapPost("/seasons", (Guid id, SeasonRequest request, ChampionshipService service, CancellationToken ct) =>
            service.AddSeasonAsync(id, request, ct));
        one.MapPut("/seasons/{seasonId:guid}", (Guid id, Guid seasonId, SeasonRequest request, ChampionshipService service, CancellationToken ct) =>
            service.UpdateSeasonAsync(id, seasonId, request, ct));
        one.MapDelete("/seasons/{seasonId:guid}", (Guid id, Guid seasonId, ChampionshipService service, CancellationToken ct) =>
            service.RemoveSeasonAsync(id, seasonId, ct));

        one.MapGet("/game-days", (Guid id, GameDayService service, CancellationToken ct) => service.ListAsync(id, ct));
        one.MapPost("/game-days", async (Guid id, OpenGameDayRequest request, GameDayService service, CancellationToken ct) =>
            new CreatedId(await service.OpenAsync(id, request.Date, request.CoachPersonId, request.AbsentPersonIds, ct)));
    }
}

internal static class GameDayEndpoints
{
    public static void MapGameDayEndpoints(this IEndpointRouteBuilder api)
    {
        var day = api.MapGroup("/game-days/{id:guid}");
        day.MapGet("/", (Guid id, GameDayService service, CancellationToken ct) => service.GetAsync(id, ct));
        day.MapDelete("/", (Guid id, GameDayService service, CancellationToken ct) => service.DeleteAsync(id, ct));
        day.MapPut("/date", (Guid id, GameDateRequest request, GameDayService service, CancellationToken ct) =>
            service.RescheduleAsync(id, request.Date, ct));
        day.MapPost("/entries", (Guid id, SignUpRequest request, GameDayService service, CancellationToken ct) =>
            service.SignUpAsync(id, request.PersonIds, ct));
        day.MapDelete("/entries/{entryId:guid}", (Guid id, Guid entryId, GameDayService service, CancellationToken ct) =>
            service.WithdrawAsync(id, entryId, ct));
        day.MapPost("/hired-goalkeepers", (Guid id, GameDayService service, CancellationToken ct) => service.AddHiredGoalkeeperAsync(id, ct));
        day.MapPost("/close", (Guid id, GameDayService service, CancellationToken ct) => service.CloseListAsync(id, ct));
        day.MapPost("/reopen", (Guid id, GameDayService service, CancellationToken ct) => service.ReopenListAsync(id, ct));
        day.MapPost("/cancel", (Guid id, GameDayService service, CancellationToken ct) => service.CancelAsync(id, ct));
        day.MapPut("/coach", (Guid id, EntryIdRequest request, GameDayService service, CancellationToken ct) =>
            service.SetCoachAsync(id, request.EntryId, ct));
        day.MapPut("/partner", (Guid id, EntryIdRequest request, GameDayService service, CancellationToken ct) =>
            service.SetPartnerAsync(id, request.EntryId, ct));
        day.MapPut("/sides", (Guid id, SidesRequest request, GameDayService service, CancellationToken ct) =>
            service.AssignSidesAsync(id, request.SideA, request.SideB, ct));
        day.MapPut("/choice", (Guid id, ChooseSideRequest request, GameDayService service, CancellationToken ct) =>
            service.ChooseSideAsync(id, request.Side, ct));
        day.MapPost("/replacements", (Guid id, ReplaceRequest request, GameDayService service, CancellationToken ct) =>
            service.ReplacePlayerAsync(id, request.EntryId, request.PersonId, ct));
        day.MapPut("/result", (Guid id, ScoreRequest request, GameDayService service, CancellationToken ct) =>
            service.RegisterResultAsync(id, request.ScoreA, request.ScoreB, ct));
        day.MapGet("/voting", (Guid id, GameVotingService service, CancellationToken ct) => service.GetAsync(id, ct));
        day.MapPost("/ballot", (Guid id, BallotRequest request, GameVotingService service, CancellationToken ct) =>
            service.VoteAsync(id, request.Scores, request.BestEntryId, request.WorstEntryId, ct));
    }
}

internal static class TournamentEndpoints
{
    public static void MapTournamentEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/clubs/{clubId:guid}/tournaments", (Guid clubId, TournamentService service, CancellationToken ct) =>
            service.ListInternalAsync(clubId, ct));
        api.MapPost("/clubs/{clubId:guid}/tournaments", async (Guid clubId, TournamentRequest request, TournamentService service, CancellationToken ct) =>
            new CreatedId(await service.CreateInternalAsync(clubId, request, ct)));

        var all = api.MapGroup("/tournaments");
        all.MapGet("/", (TournamentService service, CancellationToken ct) => service.ListMineAsync(ct));
        all.MapGet("/public", (string? text, TournamentService service, CancellationToken ct) => service.SearchAsync(text, ct));
        all.MapGet("/people", (string text, TournamentService service, CancellationToken ct) => service.SearchPeopleAsync(text, ct));
        all.MapPost("/", async (TournamentRequest request, TournamentService service, CancellationToken ct) =>
            new CreatedId(await service.CreateOpenAsync(request, ct)));

        var one = all.MapGroup("/{id:guid}");
        one.MapGet("/", (Guid id, TournamentService service, CancellationToken ct) => service.GetAsync(id, ct));
        one.MapPut("/", (Guid id, TournamentRequest request, TournamentService service, CancellationToken ct) => service.ConfigureAsync(id, request, ct));
        one.MapDelete("/", (Guid id, TournamentService service, CancellationToken ct) => service.DeleteAsync(id, ct));
        one.MapPut("/period", (Guid id, PeriodRequest request, TournamentService service, CancellationToken ct) => service.RescheduleAsync(id, request, ct));
        one.MapPut("/organizers/{personId:guid}", (Guid id, Guid personId, TournamentService service, CancellationToken ct) =>
            service.AddOrganizerAsync(id, personId, ct));
        one.MapDelete("/organizers/{personId:guid}", (Guid id, Guid personId, TournamentService service, CancellationToken ct) =>
            service.RemoveOrganizerAsync(id, personId, ct));
        one.MapPost("/invitations", (Guid id, InviteRequest request, TournamentService service, CancellationToken ct) => service.InviteAsync(id, request, ct));
        one.MapPost("/entry", (Guid id, EnterRequest request, TournamentService service, CancellationToken ct) => service.EnterAsync(id, request, ct));
        one.MapPost("/entrants", async (Guid id, NewEntrantRequest request, TournamentService service, CancellationToken ct) =>
            new CreatedId(await service.AddEntrantAsync(id, request, ct)));
        one.MapPut("/entrants/{entrantId:guid}", (Guid id, Guid entrantId, TeamSheetRequest request, TournamentService service, CancellationToken ct) =>
            service.UpdateTeamAsync(id, entrantId, request, ct));
        one.MapPost("/entrants/{entrantId:guid}/accept", (Guid id, Guid entrantId, TournamentService service, CancellationToken ct) =>
            service.AcceptRequestAsync(id, entrantId, ct));
        one.MapDelete("/entrants/{entrantId:guid}", (Guid id, Guid entrantId, TournamentService service, CancellationToken ct) =>
            service.RemoveEntrantAsync(id, entrantId, ct));
        one.MapDelete("/players/me", (Guid id, TournamentService service, CancellationToken ct) => service.LeaveTeamAsync(id, ct));
        one.MapPost("/start", (Guid id, TournamentService service, CancellationToken ct) => service.StartAsync(id, ct));
        one.MapPost("/knockout", (Guid id, TournamentService service, CancellationToken ct) => service.StartKnockoutAsync(id, ct));
        one.MapPut("/fixtures/{fixtureId:guid}/schedule", (Guid id, Guid fixtureId, ScheduleRequest request, TournamentService service, CancellationToken ct) =>
            service.ScheduleAsync(id, fixtureId, request.PlaysAt, ct));
        one.MapPut("/fixtures/{fixtureId:guid}/result",
            (Guid id, Guid fixtureId, FixtureResultRequest request, TournamentService service, CancellationToken ct) =>
                service.RegisterResultAsync(id, fixtureId, request.HomeScore, request.AwayScore, request.Penalties, ct));
    }
}
