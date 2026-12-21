using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.Home;
using CadeAEscalacao.Application.People;

namespace CadeAEscalacao.Api.Endpoints;

/// <summary>Id do que acabou de ser criado.</summary>
internal sealed record CreatedId(Guid Id);

internal sealed record NameRequest(string Name);

internal sealed record PersonIdRequest(Guid PersonId);

internal sealed record VicePresidentRequest(bool IsVicePresident);

internal sealed record ApproveJoinRequest(Guid? ExistingPersonId = null);

internal sealed record VoteRequest(IReadOnlyList<SkillScore> Scores);

internal sealed record AnswerRequest(bool Accept);

internal sealed record FriendlyResultRequest(int Score, int OpponentScore);

internal static class ProfileEndpoints
{
    public static void MapProfileEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/me", (ProfileService service, CancellationToken ct) => service.GetAsync(ct));
        api.MapPut("/me", (ProfileRequest request, ProfileService service, CancellationToken ct) => service.SaveAsync(request, ct));
        api.MapGet("/home", (HomeService service, CancellationToken ct) => service.GetAsync(ct));
    }
}

internal static class ClubEndpoints
{
    public static void MapClubEndpoints(this IEndpointRouteBuilder api)
    {
        var clubs = api.MapGroup("/clubs");
        clubs.MapGet("/", (ClubService service, CancellationToken ct) => service.ListMineAsync(ct));
        clubs.MapGet("/search", (string text, ClubService service, CancellationToken ct) => service.SearchAsync(text, ct));
        clubs.MapPost("/", async (NameRequest request, ClubService service, CancellationToken ct) =>
            new CreatedId(await service.CreateAsync(request.Name, ct)));

        var club = clubs.MapGroup("/{clubId:guid}");
        club.MapGet("/", (Guid clubId, ClubService service, CancellationToken ct) => service.GetAsync(clubId, ct));
        club.MapPut("/", (Guid clubId, NameRequest request, ClubService service, CancellationToken ct) =>
            service.RenameAsync(clubId, request.Name, ct));
        club.MapDelete("/", (Guid clubId, ClubService service, CancellationToken ct) => service.DeleteAsync(clubId, ct));

        club.MapPost("/members", async (Guid clubId, NameRequest request, ClubService service, CancellationToken ct) =>
            new CreatedId(await service.AddPersonWithoutAccountAsync(clubId, request.Name, ct)));
        club.MapDelete("/members/{personId:guid}", (Guid clubId, Guid personId, ClubService service, CancellationToken ct) =>
            service.RemoveMemberAsync(clubId, personId, ct));
        club.MapPut("/members/{personId:guid}/vice-president",
            (Guid clubId, Guid personId, VicePresidentRequest request, ClubService service, CancellationToken ct) =>
                service.SetVicePresidentAsync(clubId, personId, request.IsVicePresident, ct));
        club.MapPut("/president", (Guid clubId, PersonIdRequest request, ClubService service, CancellationToken ct) =>
            service.TransferPresidencyAsync(clubId, request.PersonId, ct));

        club.MapPost("/join-requests", (Guid clubId, ClubService service, CancellationToken ct) => service.RequestToJoinAsync(clubId, ct));
        club.MapPost("/join-requests/{requestId:guid}/approve",
            (Guid clubId, Guid requestId, ApproveJoinRequest request, ClubService service, CancellationToken ct) =>
                service.ApproveJoinRequestAsync(clubId, requestId, request.ExistingPersonId, ct));
        club.MapDelete("/join-requests/{requestId:guid}", (Guid clubId, Guid requestId, ClubService service, CancellationToken ct) =>
            service.RejectJoinRequestAsync(clubId, requestId, ct));

        club.MapPost("/skills", (Guid clubId, NameRequest request, ClubService service, CancellationToken ct) =>
            service.AddSkillAsync(clubId, request.Name, ct));
        club.MapDelete("/skills/{skillId:guid}", (Guid clubId, Guid skillId, ClubService service, CancellationToken ct) =>
            service.RemoveSkillAsync(clubId, skillId, ct));
        club.MapGet("/votes", (Guid clubId, SkillService service, CancellationToken ct) => service.ListAsync(clubId, ct));
        club.MapPut("/votes/{personId:guid}", (Guid clubId, Guid personId, VoteRequest request, SkillService service, CancellationToken ct) =>
            service.VoteAsync(clubId, personId, request.Scores, ct));
    }
}

internal static class TeamEndpoints
{
    public static void MapTeamEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/clubs/{clubId:guid}/teams", (Guid clubId, TeamService service, CancellationToken ct) => service.ListAsync(clubId, ct));
        api.MapPost("/clubs/{clubId:guid}/teams", async (Guid clubId, TeamRequest request, TeamService service, CancellationToken ct) =>
            new CreatedId(await service.CreateAsync(clubId, request, ct)));
        api.MapPut("/teams/{teamId:guid}", (Guid teamId, TeamRequest request, TeamService service, CancellationToken ct) =>
            service.UpdateAsync(teamId, request, ct));

        api.MapGet("/clubs/{clubId:guid}/friendlies", (Guid clubId, TeamService service, CancellationToken ct) =>
            service.ListFriendliesAsync(clubId, ct));
        api.MapPost("/friendlies", async (FriendlyRequest request, TeamService service, CancellationToken ct) =>
            new CreatedId(await service.CreateFriendlyAsync(request, ct)));
        api.MapPost("/friendlies/{id:guid}/answer", (Guid id, AnswerRequest request, TeamService service, CancellationToken ct) =>
            service.AnswerFriendlyAsync(id, request.Accept, ct));
        api.MapPut("/friendlies/{id:guid}/result", (Guid id, FriendlyResultRequest request, TeamService service, CancellationToken ct) =>
            service.RegisterFriendlyResultAsync(id, request.Score, request.OpponentScore, ct));
        api.MapPost("/friendlies/{id:guid}/cancel", (Guid id, TeamService service, CancellationToken ct) => service.CancelFriendlyAsync(id, ct));
    }
}
