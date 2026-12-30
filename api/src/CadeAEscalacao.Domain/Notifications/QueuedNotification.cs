using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Notifications;

/// <summary>
/// Aviso esperando o envio. É gravado junto com a mudança que o causou: se a API cair, ele continua no banco e sai depois.
/// As datas são UTC.
/// </summary>
public sealed class QueuedNotification : AggregateRoot
{
    public const int MaxAttempts = 5;

    /// <summary>Quanto esperar depois de cada falha.</summary>
    private static readonly TimeSpan[] Delays = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30), TimeSpan.FromHours(2)];

    /// <summary>Depois disso, o assunto já passou.</summary>
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);

    private QueuedNotification(Guid personId, NotificationKind kind, string title, string body, string url, DateTime createdAt)
    {
        PersonId = personId;
        Kind = kind;
        Title = title;
        Body = body;
        Url = url;
        CreatedAt = createdAt;
        DueAt = createdAt;
    }

    public Guid PersonId { get; private init; }

    /// <summary>Nulo: vai para todos os aparelhos da pessoa. Com valor, é nova tentativa para o aparelho que falhou.</summary>
    public Guid? DeviceId { get; private init; }

    public NotificationKind Kind { get; private init; }

    public string Title { get; private init; }

    public string Body { get; private init; }

    /// <summary>Tela que abre ao tocar no aviso.</summary>
    public string Url { get; private init; }

    public DateTime CreatedAt { get; private init; }

    /// <summary>Não sai antes disso. Também segura o aviso enquanto alguém o envia, para não sair em dobro.</summary>
    public DateTime DueAt { get; private init; }

    /// <summary>Quantas vezes já foi pego para envio.</summary>
    public int Attempts { get; private init; }

    public static QueuedNotification Create(Guid personId, NotificationKind kind, string title, string body, string url, DateTime now) =>
        new(personId, kind, title, body, url, now);

    /// <summary>Passou do prazo ou das tentativas, por exemplo depois de a API ficar muito tempo desligada.</summary>
    public bool IsStale(DateTime now) => now - CreatedAt > Lifetime || Attempts > MaxAttempts;

    /// <summary>Nova tentativa só para o aparelho que falhou. Nulo quando acabaram as tentativas.</summary>
    public QueuedNotification? RetryFor(Guid deviceId, DateTime now) => Attempts >= MaxAttempts
        ? null
        : new QueuedNotification(PersonId, Kind, Title, Body, Url, CreatedAt)
        {
            DeviceId = deviceId, Attempts = Attempts, DueAt = now + Delays[Math.Max(0, Attempts - 1)],
        };
}
