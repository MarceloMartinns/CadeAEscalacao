namespace CadeAEscalacao.Domain.Common;

/// <summary>
/// Quantos gols um jogador fez num jogo. É opcional: o que faltar para completar o placar fica sem autor, como o gol contra.
/// </summary>
/// <param name="PlayerId">O nome na lista do jogo ou o jogador da equipe do campeonato.</param>
public sealed record PlayerGoals(Guid PlayerId, int Goals)
{
    /// <summary>Confere e organiza os gols por jogador. Sem os zerados.</summary>
    internal static IReadOnlyDictionary<Guid, int> Read(Modality? modality, IReadOnlyCollection<PlayerGoals>? goals)
    {
        var scored = (goals ?? []).Where(g => g.Goals != 0).ToList();
        Guard.Ensure(
            scored.Count == 0 || (modality is { } known && ModalityRules.For(known).HasScorers), "Esta modalidade não registra quem fez os gols.");
        Guard.Ensure(scored.TrueForAll(g => g.Goals is > 0 and <= 300), "Gols por jogador: use um valor de 0 a 300.");
        Guard.Ensure(scored.DistinctBy(g => g.PlayerId).Count() == scored.Count, "Há jogador repetido nos gols.");
        return scored.ToDictionary(g => g.PlayerId, g => g.Goals);
    }

    internal static void EnsureFit(IEnumerable<int> goals, int score) =>
        Guard.Ensure(goals.Sum() <= score, "Os gols dos jogadores passam do placar do time.");
}
