using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Forum;

namespace CadeAEscalacao.Application.Forum;

/// <param name="Options">Vazia ou ausente: tópico sem enquete.</param>
public sealed record TopicRequest(string Title, string? Body, IReadOnlyList<string>? Options = null);

public sealed record CommentRequest(string Text);

public sealed record LikeRequest(bool Liked);

public sealed record PollVoteRequest(Guid OptionId);

/// <summary>Tópico na lista da resenha.</summary>
public sealed record TopicSummary(
    Guid Id, string Title, PersonDto Author, DateTimeOffset CreatedAt, DateTimeOffset LastActivityAt, bool IsPoll, int Comments, int Likes, bool LikedByMe);

public sealed record PollOptionDto(Guid Id, string Text, int Votes);

public sealed record CommentDto(Guid Id, PersonDto Author, string Text, DateTimeOffset CreatedAt, int Likes, bool LikedByMe, bool CanDelete);

/// <param name="MyOptionId">Meu voto na enquete. Nulo: não votei.</param>
public sealed record TopicDetails(
    Guid Id,
    string Title,
    string? Body,
    PersonDto Author,
    DateTimeOffset CreatedAt,
    int Likes,
    bool LikedByMe,
    bool CanDelete,
    IReadOnlyList<PollOptionDto> Options,
    Guid? MyOptionId,
    IReadOnlyList<CommentDto> Comments);

/// <summary>Resenha do clube: tópicos e enquetes que qualquer membro cria, comenta e curte.</summary>
public sealed class ForumService(
    ClubAccess access, ITopicRepository topics, IPersonRepository people, IImageStorage images, IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<TopicSummary>> ListAsync(Guid clubId, CancellationToken ct)
    {
        var (_, me) = await access.MemberAsync(clubId, ClubSection.Forum, ct);
        var list = await topics.ListByClubAsync(clubId, ct);
        var names = await people.NamesAsync(list.Select(t => t.AuthorId), images, ct);
        return
        [
            .. list.OrderByDescending(t => t.LastActivityAt).Select(t =>
            {
                var likes = t.Likes.Where(l => l.CommentId is null).ToList();
                return new TopicSummary(
                    t.Id, t.Title, names[t.AuthorId], t.CreatedAt, t.LastActivityAt, t.IsPoll, t.Comments.Count, likes.Count,
                    likes.Exists(l => l.PersonId == me));
            }),
        ];
    }

    public async Task<Guid> CreateAsync(Guid clubId, TopicRequest request, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ClubSection.Forum, ct);
        var topic = Topic.Create(club, me, request.Title, request.Body, request.Options ?? [], clock.GetUtcNow());
        topics.Add(topic);
        await unitOfWork.SaveAsync(ct);
        return topic.Id;
    }

    public async Task<TopicDetails> GetAsync(Guid topicId, CancellationToken ct)
    {
        var (topic, club, me) = await LoadAsync(topicId, ct);
        var names = await people.NamesAsync([topic.AuthorId, .. topic.Comments.Select(c => c.AuthorId)], images, ct);
        var likes = topic.Likes.ToLookup(l => l.CommentId);
        return new TopicDetails(
            topic.Id, topic.Title, topic.Body, names[topic.AuthorId], topic.CreatedAt,
            likes[null].Count(), likes[null].Any(l => l.PersonId == me), Topic.CanModerate(club, me, topic.AuthorId),
            [.. topic.Options.OrderBy(o => o.Order).Select(o => new PollOptionDto(o.Id, o.Text, topic.Votes.Count(v => v.OptionId == o.Id)))],
            topic.Votes.FirstOrDefault(v => v.PersonId == me)?.OptionId,
            [
                .. topic.Comments.OrderBy(c => c.CreatedAt).Select(c => new CommentDto(
                    c.Id, names[c.AuthorId], c.Text, c.CreatedAt, likes[c.Id].Count(), likes[c.Id].Any(l => l.PersonId == me),
                    Topic.CanModerate(club, me, c.AuthorId))),
            ]);
    }

    public async Task DeleteAsync(Guid topicId, CancellationToken ct)
    {
        var (topic, club, me) = await LoadAsync(topicId, ct);
        if (!Topic.CanModerate(club, me, topic.AuthorId))
        {
            throw new ForbiddenException("Só quem escreveu e a diretoria apagam este tópico.");
        }

        topics.Remove(topic);
        await unitOfWork.SaveAsync(ct);
    }

    public async Task<Guid> CommentAsync(Guid topicId, string text, CancellationToken ct)
    {
        var (topic, club, me) = await LoadAsync(topicId, ct);
        var id = topic.Comment(club, me, text, clock.GetUtcNow());
        await unitOfWork.SaveAsync(ct);
        return id;
    }

    public Task RemoveCommentAsync(Guid topicId, Guid commentId, CancellationToken ct) =>
        ChangeAsync(topicId, (topic, club, me) => topic.RemoveComment(club, me, commentId), ct);

    public Task LikeAsync(Guid topicId, Guid? commentId, bool liked, CancellationToken ct) =>
        ChangeAsync(topicId, (topic, club, me) => topic.Like(club, me, commentId, liked), ct);

    public Task VoteAsync(Guid topicId, Guid optionId, CancellationToken ct) =>
        ChangeAsync(topicId, (topic, club, me) => topic.Vote(club, me, optionId), ct);

    private async Task ChangeAsync(Guid topicId, Action<Topic, Domain.Clubs.Club, Guid> change, CancellationToken ct)
    {
        var (topic, club, me) = await LoadAsync(topicId, ct);
        change(topic, club, me);
        await unitOfWork.SaveAsync(ct);
    }

    private async Task<(Topic Topic, Domain.Clubs.Club Club, Guid Me)> LoadAsync(Guid topicId, CancellationToken ct)
    {
        var topic = await topics.GetAsync(topicId, ct);
        var (club, me) = await access.MemberAsync(topic.ClubId, ClubSection.Forum, ct);
        return (topic, club, me);
    }
}
