using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Clubs;

public sealed class TeamPlayer
{
    internal TeamPlayer(Guid personId) => PersonId = personId;

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid PersonId { get; internal set; }
}

/// <summary>
/// Equipe de um clube em uma modalidade (ex.: Aurora Roxo). Um clube pode ter várias,
/// e elas podem se enfrentar.
/// </summary>
public sealed class Team : AggregateRoot
{
    private readonly List<TeamPlayer> _players = [];

    private Team(Guid clubId, string name, Modality modality, string color)
    {
        ClubId = clubId;
        Name = name;
        Modality = modality;
        Color = color;
    }

    public Guid ClubId { get; private init; }

    public string Name { get; private set; }

    public Modality Modality { get; private init; }

    /// <summary>Cor da camisa em hexadecimal (#RRGGBB).</summary>
    public string Color { get; private set; }

    public IReadOnlyList<TeamPlayer> Players => _players;

    public static Team Create(Guid clubId, string name, Modality modality, string color) =>
        new(clubId, Guard.Text(name, "Nome da equipe"), modality, ValidColor(color));

    public void Update(string name, string color)
    {
        Name = Guard.Text(name, "Nome da equipe");
        Color = ValidColor(color);
    }

    public void SetPlayers(Club club, IReadOnlyCollection<Guid> personIds)
    {
        Guard.Ensure(personIds.All(club.IsMember), "Só membros do clube podem entrar na equipe.");
        _players.RemoveAll(p => !personIds.Contains(p.PersonId));
        _players.AddRange(personIds.Distinct().Where(id => _players.All(p => p.PersonId != id)).Select(id => new TeamPlayer(id)));
    }

    public void RemovePlayer(Guid personId) => _players.RemoveAll(p => p.PersonId == personId);

    public void ReplacePerson(Guid fromId, Guid toId)
    {
        foreach (var player in _players.Where(p => p.PersonId == fromId))
        {
            player.PersonId = toId;
        }
    }

    private static string ValidColor(string color)
    {
        Guard.Ensure(
            color is { Length: 7 } && color[0] == '#' && color.Skip(1).All(char.IsAsciiHexDigit), "Cor inválida. Use o formato #RRGGBB.");
        return color.ToUpperInvariant();
    }
}
