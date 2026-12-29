namespace CadeAEscalacao.Domain.Common;

/// <summary>Como o membro joga os campeonatos individuais do clube.</summary>
public enum PlayerKind
{
    /// <summary>Mensalista: já entra na lista de cada jogo e participa do rodízio de quem escala.</summary>
    Regular,
    FixedSubstitute,
    OccasionalSubstitute,
}
