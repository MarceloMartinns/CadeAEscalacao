using CadeAEscalacao.Application.Finance;

namespace CadeAEscalacao.Api.Endpoints;

/// <summary>Pagamentos do clube: saldo dos mensalistas, dívida dos avulsos e rateios.</summary>
internal static class FinanceEndpoints
{
    public static void MapFinanceEndpoints(this IEndpointRouteBuilder api)
    {
        var club = api.MapGroup("/clubs/{clubId:guid}/finance");
        club.MapGet("/", (Guid clubId, Guid? championshipId, string? month, FinanceService service, CancellationToken ct) =>
            service.GetAsync(clubId, championshipId, month, ct));
        club.MapGet("/people/{personId:guid}", (Guid clubId, Guid personId, FinanceService service, CancellationToken ct) =>
            service.StatementAsync(clubId, personId, ct));
        club.MapPut("/openings", (Guid clubId, OpeningRequest request, FinanceService service, CancellationToken ct) =>
            service.SetOpeningsAsync(clubId, request, ct));
        club.MapPost("/entries", async (Guid clubId, LedgerRequest request, FinanceService service, CancellationToken ct) =>
            new CreatedId(await service.AddEntryAsync(clubId, request, ct)));
        club.MapPost("/guest-games", (Guid clubId, GuestGamesRequest request, FinanceService service, CancellationToken ct) =>
            service.AddGuestGamesAsync(clubId, request, ct));
        club.MapPost("/splits", async (Guid clubId, SplitRequest request, FinanceService service, CancellationToken ct) =>
            new CreatedId(await service.CreateSplitAsync(clubId, request, ct)));

        api.MapDelete("/ledger/{entryId:guid}", (Guid entryId, FinanceService service, CancellationToken ct) => service.RemoveEntryAsync(entryId, ct));
        api.MapPut("/championships/{id:guid}/billing", (Guid id, BillingRequest request, FinanceService service, CancellationToken ct) =>
            service.ConfigureAsync(id, request, ct));
        api.MapGet("/game-days/{id:guid}/charges", (Guid id, FinanceService service, CancellationToken ct) => service.GameAsync(id, ct));
        api.MapPut("/game-days/{id:guid}/charges", (Guid id, GameChargesRequest request, FinanceService service, CancellationToken ct) =>
            service.DecideGameAsync(id, request, ct));

        var split = api.MapGroup("/splits/{splitId:guid}");
        split.MapPut("/", (Guid splitId, SplitRequest request, FinanceService service, CancellationToken ct) => service.UpdateSplitAsync(splitId, request, ct));
        split.MapDelete("/", (Guid splitId, FinanceService service, CancellationToken ct) => service.RemoveSplitAsync(splitId, ct));
        split.MapPut("/people/{personId:guid}/paid", (Guid splitId, Guid personId, PaidRequest request, FinanceService service, CancellationToken ct) =>
            service.SetSharePaidAsync(splitId, personId, request.IsPaid, ct));
    }
}
