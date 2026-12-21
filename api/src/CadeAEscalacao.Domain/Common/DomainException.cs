namespace CadeAEscalacao.Domain.Common;

/// <summary>Regra de negócio violada. A mensagem é mostrada para a pessoa na tela.</summary>
public sealed class DomainException(string message) : Exception(message);
