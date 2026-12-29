using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.People;

namespace CadeAEscalacao.Application.Common;

public sealed class NotFoundException(string message) : Exception(message);

public sealed class ForbiddenException(string message) : Exception(message);

/// <summary>Como a pessoa aparece nas listas. Os dados físicos só saem na ficha do campeonato; o e-mail e o nascimento, nunca.</summary>
/// <param name="Name">Apelido ou, sem ele, nome completo.</param>
/// <param name="FullName">Nulo quando não há cadastro ou quando já é o <paramref name="Name"/>.</param>
public sealed record PersonDto(Guid Id, string Name, string? FullName, string? PhotoUrl, bool HasAccount)
{
    public static PersonDto From(Person person, IImageStorage images) => new(
        person.Id,
        person.DisplayName,
        person.FirstName is null || person.Nickname is null ? null : $"{person.FirstName} {person.LastName}",
        person.PhotoPath is { } path ? images.UrlOf(path) : null,
        person.HasAccount);
}

/// <summary>Quem está agindo e o que pode fazer em cada clube.</summary>
public sealed class ClubAccess(ICurrentUser user, IPersonRepository people, IClubRepository clubs)
{
    public async Task<Guid> MyIdAsync(CancellationToken ct) =>
        (await people.FindByUserAsync(user.UserId, ct) ?? throw new ForbiddenException("Complete seu cadastro para continuar.")).Id;

    public async Task<(Club Club, Guid Me)> MemberAsync(Guid clubId, CancellationToken ct)
    {
        var me = await MyIdAsync(ct);
        var club = await clubs.GetAsync(clubId, ct);
        return club.IsMember(me) ? (club, me) : throw new ForbiddenException("Só membros do clube têm acesso.");
    }

    public async Task<(Club Club, Guid Me)> BoardAsync(Guid clubId, CancellationToken ct)
    {
        var (club, me) = await MemberAsync(clubId, ct);
        return club.IsBoard(me) ? (club, me) : throw new ForbiddenException("Só o presidente e os vices podem fazer isso.");
    }

    /// <summary>Membro numa seção que a diretoria pode desligar.</summary>
    public async Task<(Club Club, Guid Me)> MemberAsync(Guid clubId, ClubSection section, CancellationToken ct) =>
        EnsureSection(await MemberAsync(clubId, ct), section);

    public async Task<(Club Club, Guid Me)> BoardAsync(Guid clubId, ClubSection section, CancellationToken ct) =>
        EnsureSection(await BoardAsync(clubId, ct), section);

    private static (Club Club, Guid Me) EnsureSection((Club Club, Guid Me) access, ClubSection section) =>
        access.Club.HasSection(section) ? access : throw new ForbiddenException("Esta seção está desligada neste clube.");

    public async Task<(Club Club, Guid Me)> PresidentAsync(Guid clubId, CancellationToken ct)
    {
        var (club, me) = await MemberAsync(clubId, ct);
        return club.PresidentId == me ? (club, me) : throw new ForbiddenException("Só o presidente pode fazer isso.");
    }
}

/// <summary>Busca os nomes e as fotos de várias pessoas de uma vez.</summary>
public static class PeopleLookup
{
    public static async Task<IReadOnlyDictionary<Guid, Person>> ByIdAsync(this IPersonRepository people, IEnumerable<Guid> ids, CancellationToken ct) =>
        (await people.ListAsync([.. ids.Distinct()], ct)).ToDictionary(p => p.Id);

    public static async Task<IReadOnlyDictionary<Guid, PersonDto>> NamesAsync(
        this IPersonRepository people, IEnumerable<Guid> ids, IImageStorage images, CancellationToken ct) =>
        (await people.ListAsync([.. ids.Distinct()], ct)).ToDictionary(p => p.Id, p => PersonDto.From(p, images));
}
