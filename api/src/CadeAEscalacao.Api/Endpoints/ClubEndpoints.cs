using CadeAEscalacao.Application.Championships;
using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.Home;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Api.Endpoints;

/// <summary>Id do que acabou de ser criado.</summary>
internal sealed record CreatedId(Guid Id);

internal sealed record NameRequest(string Name);

internal sealed record NewPlayerRequest(string Name, PlayerKind Kind = PlayerKind.OccasionalSubstitute);

internal sealed record RegularsRequest(IReadOnlyList<Guid> PersonIds);

internal sealed record PersonIdRequest(Guid PersonId);

internal sealed record VicePresidentRequest(bool IsVicePresident);

internal sealed record VicePresidentsRequest(IReadOnlyList<Guid> PersonIds);

internal sealed record ApproveJoinRequest(Guid? ExistingPersonId = null);

/// <param name="Joined">A pessoa já tinha pedido para entrar e entrou na hora.</param>
internal sealed record InvitationResponse(bool Joined);

internal sealed record VoteRequest(IReadOnlyList<SkillScore> Scores);

internal sealed record SectionRequest(bool Enabled);

internal sealed record AnswerRequest(bool Accept);

internal sealed record FriendlyResultRequest(int Score, int OpponentScore);

/// <param name="PersonIds">Nulo ou vazio: a própria pessoa.</param>
internal sealed record AttendanceRequest(bool IsGoing, IReadOnlyList<Guid>? PersonIds = null);

internal static class ProfileEndpoints
{
    public static void MapProfileEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/me", (ProfileService service, CancellationToken ct) => service.GetAsync(ct));
        api.MapPut("/me", (ProfileRequest request, ProfileService service, CancellationToken ct) => service.SaveAsync(request, ct));
        // O corpo é a própria imagem.
        api.MapPut("/me/photo", (Stream image, ProfileService service, CancellationToken ct) => service.SetPhotoAsync(image, ct));
        api.MapDelete("/me/photo", (ProfileService service, CancellationToken ct) => service.RemovePhotoAsync(ct));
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
        clubs.MapPost("/", async (ClubRequest request, ClubService service, CancellationToken ct) =>
            new CreatedId(await service.CreateAsync(request, ct)));

        var club = clubs.MapGroup("/{clubId:guid}");
        club.MapGet("/", (Guid clubId, ClubService service, CancellationToken ct) => service.GetAsync(clubId, ct));
        club.MapPut("/", (Guid clubId, ClubRequest request, ClubService service, CancellationToken ct) =>
            service.UpdateAsync(clubId, request, ct));
        club.MapDelete("/", (Guid clubId, ClubService service, CancellationToken ct) => service.DeleteAsync(clubId, ct));
        club.MapPut("/contact", (Guid clubId, ClubContact request, ClubService service, CancellationToken ct) => service.UpdateContactAsync(clubId, request, ct));
        club.MapPut("/sections/{section}", (Guid clubId, ClubSection section, SectionRequest request, ClubService service, CancellationToken ct) =>
            service.SetSectionAsync(clubId, section, request.Enabled, ct));
        // O corpo é a própria imagem.
        club.MapPut("/crest", (Guid clubId, Stream image, ClubService service, CancellationToken ct) => service.SetCrestAsync(clubId, image, ct));
        club.MapDelete("/crest", (Guid clubId, ClubService service, CancellationToken ct) => service.RemoveCrestAsync(clubId, ct));

        club.MapPost("/members", async (Guid clubId, NewPlayerRequest request, ClubService service, CancellationToken ct) =>
            new CreatedId(await service.AddPersonWithoutAccountAsync(clubId, request.Name, request.Kind, ct)));
        club.MapPut("/members/{personId:guid}", (Guid clubId, Guid personId, MemberRequest request, ClubService service, CancellationToken ct) =>
            service.UpdateMemberAsync(clubId, personId, request, ct));
        club.MapGet("/profiles", (Guid clubId, PlayerProfileService service, CancellationToken ct) => service.ListByClubAsync(clubId, ct));
        club.MapPut("/regulars", (Guid clubId, RegularsRequest request, ClubService service, CancellationToken ct) =>
            service.SetRegularsAsync(clubId, request.PersonIds, ct));
        club.MapDelete("/members/{personId:guid}", (Guid clubId, Guid personId, ClubService service, CancellationToken ct) =>
            service.RemoveMemberAsync(clubId, personId, ct));
        club.MapPut("/members/{personId:guid}/vice-president",
            (Guid clubId, Guid personId, VicePresidentRequest request, ClubService service, CancellationToken ct) =>
                service.SetVicePresidentAsync(clubId, personId, request.IsVicePresident, ct));
        club.MapPut("/vice-presidents", (Guid clubId, VicePresidentsRequest request, ClubService service, CancellationToken ct) =>
            service.SetVicePresidentsAsync(clubId, request.PersonIds, ct));
        club.MapPut("/president", (Guid clubId, PersonIdRequest request, ClubService service, CancellationToken ct) =>
            service.TransferPresidencyAsync(clubId, request.PersonId, ct));

        club.MapPost("/join-requests", (Guid clubId, ClubService service, CancellationToken ct) => service.RequestToJoinAsync(clubId, ct));
        club.MapPost("/join-requests/{requestId:guid}/approve",
            (Guid clubId, Guid requestId, ApproveJoinRequest request, ClubService service, CancellationToken ct) =>
                service.ApproveJoinRequestAsync(clubId, requestId, request.ExistingPersonId, ct));
        club.MapDelete("/join-requests/{requestId:guid}", (Guid clubId, Guid requestId, ClubService service, CancellationToken ct) =>
            service.RejectJoinRequestAsync(clubId, requestId, ct));

        club.MapGet("/people", (Guid clubId, string? text, ClubService service, CancellationToken ct) =>
            service.SearchPeopleAsync(clubId, text ?? "", ct));
        club.MapPost("/invitations", async (Guid clubId, PersonIdRequest request, ClubService service, CancellationToken ct) =>
            new InvitationResponse(await service.InviteAsync(clubId, request.PersonId, ct)));
        club.MapDelete("/invitations/{invitationId:guid}", (Guid clubId, Guid invitationId, ClubService service, CancellationToken ct) =>
            service.CancelInvitationAsync(clubId, invitationId, ct));
        club.MapPost("/invitations/answer", (Guid clubId, AnswerRequest request, ClubService service, CancellationToken ct) =>
            service.AnswerInvitationAsync(clubId, request.Accept, ct));

        club.MapPost("/skills", (Guid clubId, NameRequest request, ClubService service, CancellationToken ct) =>
            service.AddSkillAsync(clubId, request.Name, ct));
        club.MapDelete("/skills/{skillId:guid}", (Guid clubId, Guid skillId, ClubService service, CancellationToken ct) =>
            service.RemoveSkillAsync(clubId, skillId, ct));
        club.MapGet("/votes", (Guid clubId, SkillService service, CancellationToken ct) => service.ListAsync(clubId, ct));
        club.MapPut("/votes/{personId:guid}", (Guid clubId, Guid personId, VoteRequest request, SkillService service, CancellationToken ct) =>
            service.VoteAsync(clubId, personId, request.Scores, ct));
    }
}

internal static class FriendlyEndpoints
{
    public static void MapFriendlyEndpoints(this IEndpointRouteBuilder api)
    {
        var club = api.MapGroup("/clubs/{clubId:guid}/friendlies");
        club.MapGet("/", (Guid clubId, FriendlyService service, CancellationToken ct) => service.ListAsync(clubId, ct));
        club.MapPost("/", async (Guid clubId, FriendlyRequest request, FriendlyService service, CancellationToken ct) =>
            new CreatedId(await service.CreateAsync(clubId, request, ct)));
        club.MapPut("/{id:guid}/attendance", (Guid clubId, Guid id, AttendanceRequest request, FriendlyService service, CancellationToken ct) =>
            service.SetAttendanceAsync(clubId, id, request.PersonIds, request.IsGoing, ct));

        var one = api.MapGroup("/friendlies/{id:guid}");
        one.MapPut("/", (Guid id, FriendlyRequest request, FriendlyService service, CancellationToken ct) => service.UpdateAsync(id, request, ct));
        one.MapPost("/answer", (Guid id, AnswerRequest request, FriendlyService service, CancellationToken ct) =>
            service.AnswerAsync(id, request.Accept, ct));
        one.MapPut("/result", (Guid id, FriendlyResultRequest request, FriendlyService service, CancellationToken ct) =>
            service.RegisterResultAsync(id, request.Score, request.OpponentScore, ct));
        one.MapPost("/cancel", (Guid id, FriendlyService service, CancellationToken ct) => service.CancelAsync(id, ct));
    }
}
