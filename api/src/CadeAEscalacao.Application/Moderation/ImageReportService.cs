using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Moderation;

namespace CadeAEscalacao.Application.Moderation;

public interface IImageReportRepository : IRepository<ImageReport>
{
    /// <summary>Denúncias esperando análise: as das fotos destas pessoas ou, com nulo, todas.</summary>
    Task<IReadOnlyList<ImageReport>> ListOpenAsync(IReadOnlyCollection<Guid>? personIds, CancellationToken ct);

    /// <summary>Todas as denúncias de uma imagem, também as já analisadas.</summary>
    Task<IReadOnlyList<ImageReport>> ListByImageAsync(string imagePath, CancellationToken ct);
}

/// <summary>Só um dos dois: a pessoa da foto ou o clube do escudo.</summary>
public sealed record ImageReportRequest(Guid? PersonId, Guid? ClubId, ImageReportReason Reason);

/// <summary>Uma imagem denunciada, com todas as denúncias dela juntas.</summary>
/// <param name="Id">Uma das denúncias; serve para responder a todas.</param>
/// <param name="Name">Nome da pessoa ou do clube.</param>
/// <param name="IsCrest">É o escudo de um clube, e não a foto de uma pessoa.</param>
public sealed record ReportedImage(
    Guid Id, string Name, bool IsCrest, string? ImageUrl, int Reports, IReadOnlyList<ImageReportReason> Reasons, DateTimeOffset FirstReportedAt);

/// <summary>
/// Denúncia de fotos e escudos. A diretoria decide sobre as fotos dos membros do clube dela que não são da diretoria.
/// O administrador do sistema decide sobre qualquer imagem: escudos, fotos da diretoria e de quem não tem clube.
/// </summary>
public sealed class ImageReportService(
    ClubAccess access,
    ICurrentUser user,
    IPersonRepository people,
    IClubRepository clubs,
    IImageReportRepository reports,
    IImageStorage images,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task ReportAsync(ImageReportRequest request, CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        var now = clock.GetUtcNow();
        var report = request switch
        {
            { PersonId: { } personId, ClubId: null } =>
                ImageReport.OfPhoto(personId, (await people.GetAsync(personId, ct)).PhotoPath, me, request.Reason, now),
            { PersonId: null, ClubId: { } clubId } =>
                ImageReport.OfCrest(clubId, (await clubs.GetAsync(clubId, ct)).CrestPath, me, request.Reason, now),
            _ => throw new DomainException("Escolha a foto ou o escudo que quer denunciar."),
        };
        if ((await reports.ListByImageAsync(report.ImagePath, ct)).Any(r => r.ReporterId == me))
        {
            throw new DomainException("Você já denunciou esta imagem.");
        }

        reports.Add(report);
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>As imagens que esta pessoa pode analisar, das denúncias mais antigas para as mais novas.</summary>
    public async Task<IReadOnlyList<ReportedImage>> ListAsync(CancellationToken ct)
    {
        var open = await reports.ListOpenAsync(await ReviewableAsync(ct), ct);
        var persons = await people.ByIdAsync(open.Select(r => r.PersonId).OfType<Guid>(), ct);
        var owners = (await clubs.ListAsync([.. open.Select(r => r.ClubId).OfType<Guid>().Distinct()], ct)).ToDictionary(c => c.Id);
        return
        [
            .. open.GroupBy(r => r.ImagePath).Select(group => (First: group.MinBy(r => r.CreatedAt)!, All: group.ToList()))
                .OrderBy(g => g.First.CreatedAt)
                .Select(g => new ReportedImage(
                    g.First.Id,
                    g.First.PersonId is { } personId ? persons[personId].DisplayName : owners[g.First.ClubId!.Value].Name,
                    g.First.ClubId is not null, images.UrlOf(g.First.ImagePath), g.All.Count,
                    [.. g.All.Select(r => r.Reason).Distinct().Order()], g.First.CreatedAt)),
        ];
    }

    /// <summary>Tira a imagem do sistema.</summary>
    public async Task RemoveImageAsync(Guid id, CancellationToken ct)
    {
        var (report, all) = await LoadAsync(id, ct);
        if (report.PersonId is { } personId)
        {
            (await people.GetAsync(personId, ct)).ChangePhoto(null);
        }
        else
        {
            (await clubs.GetAsync(report.ClubId!.Value, ct)).ChangeCrest(null);
        }

        foreach (var other in all)
        {
            reports.Remove(other);
        }

        await unitOfWork.SaveAsync(ct);
        await images.DeleteAsync(report.ImagePath, ct);
    }

    /// <summary>A imagem não tem problema: ela continua e as denúncias saem da lista.</summary>
    public async Task KeepImageAsync(Guid id, CancellationToken ct)
    {
        foreach (var report in (await LoadAsync(id, ct)).All)
        {
            report.Dismiss();
        }

        await unitOfWork.SaveAsync(ct);
    }

    private async Task<(ImageReport Report, IReadOnlyList<ImageReport> All)> LoadAsync(Guid id, CancellationToken ct)
    {
        var reviewable = await ReviewableAsync(ct);
        var report = await reports.GetAsync(id, ct);
        if (reviewable is not null && (report.PersonId is not { } personId || !reviewable.Contains(personId)))
        {
            throw new ForbiddenException("Você não pode analisar esta imagem.");
        }

        return report.IsDismissed
            ? throw new NotFoundException("Esta denúncia já foi resolvida.")
            : (report, await reports.ListByImageAsync(report.ImagePath, ct));
    }

    /// <summary>Pessoas cujas fotos posso analisar. Nulo: sou o administrador e analiso tudo.</summary>
    private async Task<IReadOnlyCollection<Guid>?> ReviewableAsync(CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        return user.IsAdmin
            ? null
            : (await clubs.ListByMemberAsync(me, ct)).Where(c => c.IsBoard(me))
                .SelectMany(c => c.Members.Where(m => !c.IsBoard(m.PersonId))).Select(m => m.PersonId).ToHashSet();
    }
}

/// <summary>A imagem saiu do sistema: as denúncias dela não têm mais o que analisar.</summary>
public static class ImageReportCleanup
{
    public static async Task RemoveOfImageAsync(this IImageReportRepository reports, string? imagePath, CancellationToken ct)
    {
        foreach (var report in imagePath is null ? [] : await reports.ListByImageAsync(imagePath, ct))
        {
            reports.Remove(report);
        }
    }
}
