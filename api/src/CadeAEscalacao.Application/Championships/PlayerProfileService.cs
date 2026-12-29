using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.People;

namespace CadeAEscalacao.Application.Championships;

/// <summary>O que os companheiros veem de quem joga o campeonato. Quem não tem cadastro fica sem os dados pessoais.</summary>
/// <param name="Kind">Nulo para quem jogou, mas saiu do clube.</param>
/// <param name="Positions">Nas modalidades do clube ou, num campeonato, só na dele.</param>
/// <param name="PreferredFoot">Nulo também quando a modalidade não usa os pés.</param>
/// <param name="SeasonAverage">Média das médias de estrelas de cada jogo. Nula se ninguém deu estrelas à pessoa.</param>
/// <param name="RatedGames">Jogos que entram na <paramref name="SeasonAverage"/>.</param>
public sealed record PlayerProfile(
    PersonDto Person,
    PlayerKind? Kind,
    IReadOnlyList<SportPosition> Positions,
    int? Age,
    decimal? WeightKg,
    int? HeightCm,
    Laterality? PreferredFoot,
    Laterality? PreferredHand,
    decimal? SeasonAverage,
    int RatedGames);

/// <param name="HiddenGames">Jogos fora das médias porque eu ainda posso votar neles.</param>
public sealed record SeasonProfiles(string? SeasonName, bool UsesFeet, int HiddenGames, IReadOnlyList<PlayerProfile> Players);

/// <summary>Ficha dos jogadores conforme a modalidade e a temporada do campeonato.</summary>
public sealed class PlayerProfileService(
    ClubAccess access,
    IChampionshipRepository championships,
    IGameDayRepository gameDays,
    IGameBallotRepository ballots,
    IPersonRepository people,
    IImageStorage images,
    TimeProvider clock)
{
    /// <summary>Ficha dos membros do clube e de quem já jogou. Sem a temporada, vale a atual ou, fora de temporada, a mais recente.</summary>
    public async Task<SeasonProfiles> ListAsync(Guid championshipId, Guid? seasonId, CancellationToken ct)
    {
        var championship = await championships.GetAsync(championshipId, ct);
        var (club, me) = await access.MemberAsync(championship.ClubId, ct);
        var season = seasonId is null
            ? CurrentSeason(championship, clock.Today())
            : championship.Seasons.FirstOrDefault(s => s.Id == seasonId) ?? throw new NotFoundException("Temporada não encontrada.");

        return await BuildAsync(club, me, [(championship, season)], [championship.Modality], season?.Name, ct);
    }

    /// <summary>Ficha dos membros do clube. A média soma a temporada atual de todos os campeonatos individuais dele.</summary>
    public async Task<SeasonProfiles> ListByClubAsync(Guid clubId, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ct);
        var scopes = (await championships.ListByClubsAsync([clubId], ct)).Select(c => (c, CurrentSeason(c, clock.Today()))).ToList();
        return await BuildAsync(club, me, scopes, club.Modalities, null, ct);
    }

    private static Season? CurrentSeason(Championship championship, DateOnly today) =>
        championship.Seasons.FirstOrDefault(s => s.Contains(today)) ?? championship.Seasons.MaxBy(s => s.StartsOn);

    private async Task<SeasonProfiles> BuildAsync(
        Club club, Guid me, IReadOnlyList<(Championship Championship, Season? Season)> scopes, IReadOnlyList<Modality> modalities, string? seasonName, CancellationToken ct)
    {
        var usesFeet = modalities.Any(m => ModalityRules.For(m).UsesFeet);
        var today = clock.Today();
        var days = (await gameDays.ListByChampionshipsAsync([.. scopes.Select(s => s.Championship.Id)], ct)).ToLookup(d => d.ChampionshipId);
        var played = scopes
            .SelectMany(s => days[s.Championship.Id].Where(d => d.Status == GameDayStatus.Finished && s.Season?.Contains(d.Date) == true)).ToList();
        var byGame = (await ballots.ListByGamesAsync([.. played.Select(d => d.Id)], ct)).ToLookup(b => b.GameDayId);
        var hidden = played.Where(d => GameBallot.IsResultHiddenFrom(me, d, days[d.ChampionshipId], byGame[d.Id], today)).ToHashSet();
        var averages = played.Where(d => !hidden.Contains(d))
            .SelectMany(day => day.Entries
                .Where(e => e is { IsPlaying: true, PersonId: not null })
                .Select(e => (PersonId: e.PersonId!.Value, Average: GameBallot.AverageOf(byGame[day.Id], e.Id))))
            .Where(x => x.Average is not null)
            .ToLookup(x => x.PersonId, x => x.Average!.Value);

        var personIds = club.Members.Select(m => m.PersonId).Concat(days.SelectMany(g => g).SelectMany(d => d.Entries).Select(e => e.PersonId).OfType<Guid>());
        return new SeasonProfiles(seasonName, usesFeet, hidden.Count,
        [
            .. (await people.ListAsync([.. personIds.Distinct()], ct)).Select(person =>
            {
                var player = club.FindMember(person.Id);
                var games = averages[person.Id].ToList();
                return new PlayerProfile(
                    PersonDto.From(person, images), player?.Kind, player?.PositionsOf(person, modalities) ?? [],
                    person.AgeOn(today), person.WeightKg, person.HeightCm, usesFeet ? person.PreferredFoot : null, person.PreferredHand,
                    games.Count == 0 ? null : Math.Round(games.Average(), 1, MidpointRounding.AwayFromZero), games.Count);
            }),
        ]);
    }
}
