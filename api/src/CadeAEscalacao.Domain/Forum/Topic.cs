using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Forum;

/// <summary>Opção de uma enquete.</summary>
public sealed class PollOption
{
    internal PollOption(string text, int order)
    {
        Text = text;
        Order = order;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public string Text { get; internal set; }

    public int Order { get; private set; }
}

/// <summary>Voto de um membro numa enquete. Cada um tem um voto, que pode trocar.</summary>
public sealed class PollVote
{
    internal PollVote(Guid personId, Guid optionId)
    {
        PersonId = personId;
        OptionId = optionId;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid PersonId { get; internal set; }

    public Guid OptionId { get; internal set; }
}

public sealed class TopicComment
{
    internal TopicComment(Guid authorId, string text, DateTimeOffset createdAt)
    {
        AuthorId = authorId;
        Text = text;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid AuthorId { get; private set; }

    public string Text { get; internal set; }

    public DateTimeOffset CreatedAt { get; private set; }
}

/// <summary>Curtida no tópico ou, com <see cref="CommentId"/>, num comentário dele.</summary>
public sealed class TopicLike
{
    internal TopicLike(Guid personId, Guid? commentId)
    {
        PersonId = personId;
        CommentId = commentId;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid PersonId { get; internal set; }

    public Guid? CommentId { get; private set; }
}

/// <summary>Assunto da resenha do clube: um texto ou uma enquete, com comentários e curtidas dos membros.</summary>
public sealed class Topic : AggregateRoot
{
    public const int MaxBodyLength = 4000;

    public const int MaxCommentLength = 2000;

    /// <summary>O que aparece no lugar do texto de quem excluiu a conta.</summary>
    public const string RemovedText = "Mensagem removida";

    private readonly List<PollOption> _options = [];
    private readonly List<PollVote> _votes = [];
    private readonly List<TopicComment> _comments = [];
    private readonly List<TopicLike> _likes = [];

    private Topic(Guid clubId, Guid authorId, string title, string? body, DateTimeOffset createdAt)
    {
        ClubId = clubId;
        AuthorId = authorId;
        Title = title;
        Body = body;
        CreatedAt = createdAt;
        LastActivityAt = createdAt;
    }

    public Guid ClubId { get; private init; }

    public Guid AuthorId { get; private set; }

    public string Title { get; private set; }

    /// <summary>Texto opcional; numa enquete, a explicação dela.</summary>
    public string? Body { get; private set; }

    public DateTimeOffset CreatedAt { get; private init; }

    /// <summary>Criação ou último comentário: a resenha mostra primeiro o que está movimentado.</summary>
    public DateTimeOffset LastActivityAt { get; private set; }

    public IReadOnlyList<PollOption> Options => _options;

    public IReadOnlyList<PollVote> Votes => _votes;

    public IReadOnlyList<TopicComment> Comments => _comments;

    public IReadOnlyList<TopicLike> Likes => _likes;

    public bool IsPoll => _options.Count > 0;

    /// <param name="options">Vazia: tópico sem enquete. Com opções, de 2 a 10, sem repetir.</param>
    public static Topic Create(Club club, Guid authorId, string title, string? body, IReadOnlyList<string> options, DateTimeOffset now)
    {
        EnsureMember(club, authorId);
        var text = string.IsNullOrWhiteSpace(body) ? null : Guard.Text(body, "Texto", MaxBodyLength);
        var choices = options.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => Guard.Text(o, "Opção")).ToList();
        Guard.Ensure(choices.Count != 1, "A enquete precisa de pelo menos duas opções.");
        Guard.Ensure(choices.Count <= 10, "A enquete pode ter no máximo 10 opções.");
        Guard.Ensure(choices.Distinct(StringComparer.OrdinalIgnoreCase).Count() == choices.Count, "A enquete tem opções repetidas.");

        var topic = new Topic(club.Id, authorId, Guard.Text(title, "Título", 120), text, now);
        topic._options.AddRange(choices.Select((c, i) => new PollOption(c, i)));
        return topic;
    }

    /// <summary>Quem escreveu e a diretoria apagam o tópico e os comentários.</summary>
    public static bool CanModerate(Club club, Guid personId, Guid authorId) => authorId == personId || club.IsBoard(personId);

    public Guid Comment(Club club, Guid personId, string text, DateTimeOffset now)
    {
        EnsureMember(club, personId);
        var comment = new TopicComment(personId, Guard.Text(text, "Comentário", MaxCommentLength), now);
        _comments.Add(comment);
        LastActivityAt = now;
        return comment.Id;
    }

    public void RemoveComment(Club club, Guid personId, Guid commentId)
    {
        var comment = _comments.Find(c => c.Id == commentId) ?? throw new DomainException("Comentário não encontrado.");
        Guard.Ensure(CanModerate(club, personId, comment.AuthorId), "Só quem escreveu e a diretoria apagam este comentário.");
        _comments.Remove(comment);
        _likes.RemoveAll(l => l.CommentId == commentId);
    }

    /// <param name="commentId">Nulo: o próprio tópico.</param>
    public void Like(Club club, Guid personId, Guid? commentId, bool liked)
    {
        EnsureMember(club, personId);
        Guard.Ensure(commentId is null || _comments.Exists(c => c.Id == commentId), "Comentário não encontrado.");
        var existing = _likes.Find(l => l.PersonId == personId && l.CommentId == commentId);
        if (liked && existing is null)
        {
            _likes.Add(new TopicLike(personId, commentId));
        }
        else if (!liked && existing is not null)
        {
            _likes.Remove(existing);
        }
    }

    public void Vote(Club club, Guid personId, Guid optionId)
    {
        EnsureMember(club, personId);
        Guard.Ensure(IsPoll, "Este tópico não tem enquete.");
        Guard.Ensure(_options.Exists(o => o.Id == optionId), "Opção não encontrada.");
        if (_votes.Find(v => v.PersonId == personId) is { } vote)
        {
            vote.OptionId = optionId;
        }
        else
        {
            _votes.Add(new PollVote(personId, optionId));
        }
    }

    /// <summary>Apaga os textos de quem excluiu a conta. As respostas dos outros, os votos e as curtidas continuam.</summary>
    public void EraseTextsOf(Guid personId)
    {
        if (AuthorId == personId)
        {
            (Title, Body) = (RemovedText, null);
            _options.ForEach(o => o.Text = $"Opção {o.Order + 1}");
        }

        foreach (var comment in _comments.Where(c => c.AuthorId == personId))
        {
            comment.Text = RemovedText;
        }
    }

    private static void EnsureMember(Club club, Guid personId) =>
        Guard.Ensure(club.IsMember(personId), "Só membros do clube participam da resenha.");
}
