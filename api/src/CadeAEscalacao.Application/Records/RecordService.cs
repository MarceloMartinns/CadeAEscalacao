using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Records;

namespace CadeAEscalacao.Application.Records;

public sealed record RecordRequest(string Title);

/// <param name="SeasonId">Nula: a marca conta só no total.</param>
public sealed record MarkRequest(Guid PersonId, int Value, Guid? SeasonId = null, DateOnly? Date = null);

/// <summary>Temporada de um campeonato do clube, para o filtro e para as marcas.</summary>
public sealed record RecordSeason(Guid ChampionshipId, string ChampionshipName, Guid SeasonId, string SeasonName, DateOnly StartsOn);

public sealed record MarkDto(Guid Id, PersonDto Person, int Value, Guid? SeasonId, DateOnly? Date);

/// <param name="Marks">Todas as marcas, da maior para a menor. A tela escolhe as que valem no filtro.</param>
public sealed record RecordDto(Guid Id, string Title, IReadOnlyList<MarkDto> Marks);

/// <param name="Seasons">Da mais recente para a mais antiga.</param>
public sealed record ClubRecords(bool CanManage, IReadOnlyList<RecordSeason> Seasons, IReadOnlyList<RecordDto> Records);

/// <summary>Recordes do clube: a diretoria cria e lança as marcas; todos os membros veem.</summary>
public sealed class RecordService(
    ClubAccess access, IClubRecordRepository records, IChampionshipRepository championships, IPersonRepository people, IImageStorage images,
    IUnitOfWork unitOfWork)
{
    public async Task<ClubRecords> ListAsync(Guid clubId, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ClubSection.Records, ct);
        var list = await records.ListByClubAsync(clubId, ct);
        var names = await people.NamesAsync(list.SelectMany(r => r.Marks).Select(m => m.PersonId), images, ct);
        return new ClubRecords(
            club.IsBoard(me),
            await SeasonsAsync(clubId, ct),
            [
                .. list.OrderBy(r => r.Id).Select(r => new RecordDto(
                    r.Id, r.Title,
                    [.. r.Marks.OrderByDescending(m => m.Value).ThenBy(m => m.Date).Select(m => new MarkDto(m.Id, names[m.PersonId], m.Value, m.SeasonId, m.Date))])),
            ]);
    }

    public async Task<Guid> CreateAsync(Guid clubId, string title, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ClubSection.Records, ct);
        var record = ClubRecord.Create(club, title);
        records.Add(record);
        await unitOfWork.SaveAsync(ct);
        return record.Id;
    }

    public Task RenameAsync(Guid recordId, string title, CancellationToken ct) => ManageAsync(recordId, (record, _) => record.Rename(title), ct);

    public async Task DeleteAsync(Guid recordId, CancellationToken ct)
    {
        var record = await records.GetAsync(recordId, ct);
        await access.BoardAsync(record.ClubId, ClubSection.Records, ct);
        records.Remove(record);
        await unitOfWork.SaveAsync(ct);
    }

    public async Task<Guid> AddMarkAsync(Guid recordId, MarkRequest request, CancellationToken ct)
    {
        var id = Guid.Empty;
        await ManageAsync(recordId, async (record, club) => id = record.AddMark(club, await DataAsync(club, request, ct)), ct);
        return id;
    }

    public Task UpdateMarkAsync(Guid recordId, Guid markId, MarkRequest request, CancellationToken ct) =>
        ManageAsync(recordId, async (record, club) => record.UpdateMark(club, markId, await DataAsync(club, request, ct)), ct);

    public Task RemoveMarkAsync(Guid recordId, Guid markId, CancellationToken ct) => ManageAsync(recordId, (record, _) => record.RemoveMark(markId), ct);

    private async Task<IReadOnlyList<RecordSeason>> SeasonsAsync(Guid clubId, CancellationToken ct) =>
    [
        .. (await championships.ListByClubsAsync([clubId], ct))
            .SelectMany(c => c.Seasons.Select(s => new RecordSeason(c.Id, c.Name, s.Id, s.Name, s.StartsOn)))
            .OrderByDescending(s => s.StartsOn).ThenBy(s => s.ChampionshipName),
    ];

    private async Task<MarkData> DataAsync(Club club, MarkRequest request, CancellationToken ct)
    {
        if (request.SeasonId is not { } seasonId)
        {
            return new MarkData(request.PersonId, request.Value, null, null, request.Date);
        }

        var season = (await SeasonsAsync(club.Id, ct)).FirstOrDefault(s => s.SeasonId == seasonId)
            ?? throw new DomainException("Temporada não encontrada nos campeonatos do clube.");
        return new MarkData(request.PersonId, request.Value, season.ChampionshipId, seasonId, request.Date);
    }

    private Task ManageAsync(Guid recordId, Action<ClubRecord, Club> change, CancellationToken ct) =>
        ManageAsync(recordId, (record, club) =>
        {
            change(record, club);
            return Task.CompletedTask;
        }, ct);

    private async Task ManageAsync(Guid recordId, Func<ClubRecord, Club, Task> change, CancellationToken ct)
    {
        var record = await records.GetAsync(recordId, ct);
        var (club, _) = await access.BoardAsync(record.ClubId, ClubSection.Records, ct);
        await change(record, club);
        await unitOfWork.SaveAsync(ct);
    }
}
