using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Records;

/// <summary>Marca de um jogador num recorde.</summary>
/// <param name="SeasonId">Temporada em que a marca foi feita. Nula: fora das temporadas, conta só no total.</param>
/// <param name="Date">Dia do feito, quando a marca é de um jogo.</param>
public sealed record MarkData(Guid PersonId, int Value, Guid? ChampionshipId, Guid? SeasonId, DateOnly? Date);

public sealed class RecordMark
{
    /// <summary>Usado pelo banco.</summary>
    private RecordMark()
    {
    }

    internal RecordMark(MarkData data) => Set(data);

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid PersonId { get; internal set; }

    public int Value { get; private set; }

    public Guid? ChampionshipId { get; private set; }

    public Guid? SeasonId { get; private set; }

    public DateOnly? Date { get; private set; }

    internal void Set(MarkData data)
    {
        Guard.InRange(data.Value, 0, 100_000, "Valor");
        Guard.Ensure(data.SeasonId is null == data.ChampionshipId is null, "Informe o campeonato junto com a temporada.");
        PersonId = data.PersonId;
        Value = data.Value;
        ChampionshipId = data.ChampionshipId;
        SeasonId = data.SeasonId;
        Date = data.Date;
    }
}

/// <summary>Recorde do clube, como "Gols em 1 jogo". Vale a maior marca, por temporada ou de todos os tempos.</summary>
public sealed class ClubRecord : AggregateRoot
{
    private readonly List<RecordMark> _marks = [];

    private ClubRecord(Guid clubId, string title)
    {
        ClubId = clubId;
        Title = title;
    }

    public Guid ClubId { get; private init; }

    public string Title { get; private set; }

    public IReadOnlyList<RecordMark> Marks => _marks;

    public static ClubRecord Create(Club club, string title) => new(club.Id, Guard.Text(title, "Recorde"));

    public void Rename(string title) => Title = Guard.Text(title, "Recorde");

    public Guid AddMark(Club club, MarkData data)
    {
        Guard.Ensure(club.IsMember(data.PersonId), "O recorde é de um membro do clube.");
        var mark = new RecordMark(data);
        _marks.Add(mark);
        return mark.Id;
    }

    /// <summary>Quem saiu do clube continua com as marcas que já tinha.</summary>
    public void UpdateMark(Club club, Guid markId, MarkData data)
    {
        var mark = Find(markId);
        Guard.Ensure(mark.PersonId == data.PersonId || club.IsMember(data.PersonId), "O recorde é de um membro do clube.");
        mark.Set(data);
    }

    public void RemoveMark(Guid markId) => _marks.Remove(Find(markId));

    public void ReplacePerson(Guid fromId, Guid toId)
    {
        foreach (var mark in _marks.Where(m => m.PersonId == fromId))
        {
            mark.PersonId = toId;
        }
    }

    private RecordMark Find(Guid markId) => _marks.Find(m => m.Id == markId) ?? throw new DomainException("Marca não encontrada.");
}
