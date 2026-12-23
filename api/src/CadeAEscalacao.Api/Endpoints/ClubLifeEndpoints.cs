using CadeAEscalacao.Application.Bets;
using CadeAEscalacao.Application.Forum;
using CadeAEscalacao.Application.Records;

namespace CadeAEscalacao.Api.Endpoints;

/// <summary>Resenha, apostas e recordes: a vida do clube fora dos jogos.</summary>
internal static class ClubLifeEndpoints
{
    public static void MapClubLifeEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/clubs/{clubId:guid}/topics", (Guid clubId, ForumService service, CancellationToken ct) => service.ListAsync(clubId, ct));
        api.MapPost("/clubs/{clubId:guid}/topics", async (Guid clubId, TopicRequest request, ForumService service, CancellationToken ct) =>
            new CreatedId(await service.CreateAsync(clubId, request, ct)));
        var topic = api.MapGroup("/topics/{topicId:guid}");
        topic.MapGet("/", (Guid topicId, ForumService service, CancellationToken ct) => service.GetAsync(topicId, ct));
        topic.MapDelete("/", (Guid topicId, ForumService service, CancellationToken ct) => service.DeleteAsync(topicId, ct));
        topic.MapPut("/like", (Guid topicId, LikeRequest request, ForumService service, CancellationToken ct) =>
            service.LikeAsync(topicId, null, request.Liked, ct));
        topic.MapPut("/vote", (Guid topicId, PollVoteRequest request, ForumService service, CancellationToken ct) =>
            service.VoteAsync(topicId, request.OptionId, ct));
        topic.MapPost("/comments", async (Guid topicId, CommentRequest request, ForumService service, CancellationToken ct) =>
            new CreatedId(await service.CommentAsync(topicId, request.Text, ct)));
        topic.MapDelete("/comments/{commentId:guid}", (Guid topicId, Guid commentId, ForumService service, CancellationToken ct) =>
            service.RemoveCommentAsync(topicId, commentId, ct));
        topic.MapPut("/comments/{commentId:guid}/like", (Guid topicId, Guid commentId, LikeRequest request, ForumService service, CancellationToken ct) =>
            service.LikeAsync(topicId, commentId, request.Liked, ct));

        var bets = api.MapGroup("/clubs/{clubId:guid}/bets");
        bets.MapGet("/", (Guid clubId, BetService service, CancellationToken ct) => service.ListAsync(clubId, ct));
        bets.MapPut("/friendlies/{friendlyId:guid}", (Guid clubId, Guid friendlyId, WagerRequest request, BetService service, CancellationToken ct) =>
            service.BetOnFriendlyAsync(clubId, friendlyId, request, ct));
        bets.MapDelete("/friendlies/{friendlyId:guid}", (Guid clubId, Guid friendlyId, BetService service, CancellationToken ct) =>
            service.CancelFriendlyBetAsync(clubId, friendlyId, ct));
        bets.MapPut("/seasons/{seasonId:guid}", (Guid clubId, Guid seasonId, WagerRequest request, BetService service, CancellationToken ct) =>
            service.BetOnSeasonAsync(clubId, seasonId, request, ct));
        bets.MapDelete("/seasons/{seasonId:guid}", (Guid clubId, Guid seasonId, BetService service, CancellationToken ct) =>
            service.CancelSeasonBetAsync(clubId, seasonId, ct));

        api.MapGet("/clubs/{clubId:guid}/records", (Guid clubId, RecordService service, CancellationToken ct) => service.ListAsync(clubId, ct));
        api.MapPost("/clubs/{clubId:guid}/records", async (Guid clubId, RecordRequest request, RecordService service, CancellationToken ct) =>
            new CreatedId(await service.CreateAsync(clubId, request.Title, ct)));
        var record = api.MapGroup("/records/{recordId:guid}");
        record.MapPut("/", (Guid recordId, RecordRequest request, RecordService service, CancellationToken ct) =>
            service.RenameAsync(recordId, request.Title, ct));
        record.MapDelete("/", (Guid recordId, RecordService service, CancellationToken ct) => service.DeleteAsync(recordId, ct));
        record.MapPost("/marks", async (Guid recordId, MarkRequest request, RecordService service, CancellationToken ct) =>
            new CreatedId(await service.AddMarkAsync(recordId, request, ct)));
        record.MapPut("/marks/{markId:guid}", (Guid recordId, Guid markId, MarkRequest request, RecordService service, CancellationToken ct) =>
            service.UpdateMarkAsync(recordId, markId, request, ct));
        record.MapDelete("/marks/{markId:guid}", (Guid recordId, Guid markId, RecordService service, CancellationToken ct) =>
            service.RemoveMarkAsync(recordId, markId, ct));
    }
}
