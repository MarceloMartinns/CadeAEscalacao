using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Moderation;

public enum ImageReportReason
{
    Nudity,
    Violence,
    Offensive,

    /// <summary>Usa a foto de outra pessoa.</summary>
    Impersonation,

    Other,
}

/// <summary>
/// Denúncia da foto de uma pessoa ou do escudo de um clube. Vale para aquela imagem: se o dono trocar ou tirar, ela é apagada.
/// Quem denunciou nunca aparece nas telas.
/// </summary>
public sealed class ImageReport : AggregateRoot
{
    private ImageReport(string imagePath, ImageReportReason reason, DateTimeOffset createdAt)
    {
        ImagePath = imagePath;
        Reason = reason;
        CreatedAt = createdAt;
    }

    /// <summary>Dono da foto. Nulo quando a imagem é um escudo.</summary>
    public Guid? PersonId { get; private init; }

    /// <summary>Dono do escudo. Nulo quando a imagem é uma foto.</summary>
    public Guid? ClubId { get; private init; }

    /// <summary>Quem denunciou. Fica nulo se a pessoa excluir a conta: a denúncia continua valendo.</summary>
    public Guid? ReporterId { get; private set; }

    public string ImagePath { get; private init; }

    public ImageReportReason Reason { get; private init; }

    public DateTimeOffset CreatedAt { get; private init; }

    /// <summary>Alguém analisou e manteve a imagem. A denúncia fica guardada para a mesma pessoa não repetir.</summary>
    public bool IsDismissed { get; private set; }

    public static ImageReport OfPhoto(Guid personId, string? photoPath, Guid reporterId, ImageReportReason reason, DateTimeOffset now)
    {
        Guard.Ensure(personId != reporterId, "Para tirar a sua própria foto, use Meu cadastro.");
        return new ImageReport(Existing(photoPath), Known(reason), now) { PersonId = personId, ReporterId = reporterId };
    }

    public static ImageReport OfCrest(Guid clubId, string? crestPath, Guid reporterId, ImageReportReason reason, DateTimeOffset now) =>
        new(Existing(crestPath), Known(reason), now) { ClubId = clubId, ReporterId = reporterId };

    public void Dismiss() => IsDismissed = true;

    public void ForgetReporter() => ReporterId = null;

    private static string Existing(string? path)
    {
        Guard.Ensure(path is not null, "Esta imagem já foi retirada.");
        return path!;
    }

    private static ImageReportReason Known(ImageReportReason reason)
    {
        Guard.Ensure(Enum.IsDefined(reason), "Escolha o motivo.");
        return reason;
    }
}
