namespace CadeAEscalacao.Domain.Common;

/// <summary>
/// Raiz de agregado: a única porta de entrada para mudar o que está dentro dele.
/// </summary>
public abstract class AggregateRoot
{
    public Guid Id { get; protected init; } = Guid.CreateVersion7();

    /// <summary>
    /// Sobe a cada gravação. Se duas pessoas mudam o mesmo agregado ao mesmo tempo
    /// (ex.: duas inscrições na última vaga), a segunda gravação é recusada.
    /// </summary>
    public int Version { get; private set; }
}
