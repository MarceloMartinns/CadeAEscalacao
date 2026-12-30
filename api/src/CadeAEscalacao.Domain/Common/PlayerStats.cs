namespace CadeAEscalacao.Domain.Common;

/// <summary>
/// O que um jogador fez num jogo. É opcional: o que faltar para completar o placar fica sem autor, como o gol contra.
/// </summary>
/// <param name="PlayerId">O nome na lista do jogo ou o jogador da equipe do campeonato.</param>
/// <param name="Assists">Passes para gol.</param>
public sealed record PlayerStats(Guid PlayerId, int Goals = 0, int Assists = 0, int YellowCards = 0, int RedCards = 0)
{
    private bool IsEmpty => this is { Goals: 0, Assists: 0, YellowCards: 0, RedCards: 0 };

    /// <summary>Confere e organiza por jogador. Sem quem ficou com tudo zerado.</summary>
    internal static IReadOnlyDictionary<Guid, PlayerStats> Read(Modality? modality, IReadOnlyCollection<PlayerStats>? stats)
    {
        var filled = (stats ?? []).Where(s => !s.IsEmpty).ToList();
        Guard.Ensure(
            filled.Count == 0 || (modality is { } known && ModalityRules.For(known).HasPlayerStats),
            "Esta modalidade não registra gols, assistências e cartões.");
        Guard.Ensure(filled.TrueForAll(s => s.Goals is >= 0 and <= 300), "Gols por jogador: use um valor de 0 a 300.");
        Guard.Ensure(filled.TrueForAll(s => s.Assists is >= 0 and <= 300), "Assistências por jogador: use um valor de 0 a 300.");
        Guard.Ensure(filled.TrueForAll(s => s.YellowCards is >= 0 and <= 2), "Cartões amarelos por jogador: no máximo 2.");
        Guard.Ensure(filled.TrueForAll(s => s.RedCards is 0 or 1), "Cartão vermelho por jogador: no máximo 1.");
        Guard.Ensure(filled.DistinctBy(s => s.PlayerId).Count() == filled.Count, "Há jogador repetido nas estatísticas.");
        return filled.ToDictionary(s => s.PlayerId);
    }

    /// <summary>Confere os jogadores de um time com o placar dele. Ninguém dá assistência para o próprio gol.</summary>
    internal static void EnsureFit(IEnumerable<PlayerStats> team, int score)
    {
        var players = team.ToList();
        Guard.Ensure(players.Sum(p => p.Goals) <= score, "Os gols dos jogadores passam do placar do time.");
        Guard.Ensure(players.Sum(p => p.Assists) <= score, "As assistências dos jogadores passam do placar do time.");
        Guard.Ensure(players.TrueForAll(p => p.Goals + p.Assists <= score), "Um jogador não dá assistência para o próprio gol.");
    }
}
