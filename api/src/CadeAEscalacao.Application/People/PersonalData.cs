using CadeAEscalacao.Domain.Bets;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Finance;
using CadeAEscalacao.Domain.Forum;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.Moderation;
using CadeAEscalacao.Domain.Notifications;
using CadeAEscalacao.Domain.Records;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Application.People;

/// <summary>Dados da conta de login, sem a senha.</summary>
public sealed record AccountInfo(string Email, bool HasPassword, bool UsesGoogle, DateTimeOffset? PrivacyAcceptedAt, string? PrivacyVersion);

/// <summary>
/// Tudo que cita uma pessoa. É a lista única para excluir a conta e para baixar os dados: uma tabela nova que guarde
/// pessoas precisa entrar aqui.
/// </summary>
/// <param name="Clubs">Clubes de que a pessoa é ou foi membro, pediu para entrar ou foi convidada.</param>
/// <param name="Championships">Os dos clubes acima e os dos jogos em que ela aparece.</param>
/// <param name="Ballots">Votos que ela deu nos jogos.</param>
/// <param name="Topics">Os que ela criou, comentou, curtiu ou em que votou.</param>
/// <param name="ImageReportsMade">Denúncias que ela fez. As recebidas somem junto com a foto.</param>
public sealed record PersonalData(
    IReadOnlyList<Club> Clubs,
    IReadOnlyList<Championship> Championships,
    IReadOnlyList<GameDay> GameDays,
    IReadOnlyList<GameBallot> Ballots,
    IReadOnlyList<Friendly> Friendlies,
    IReadOnlyList<Tournament> Tournaments,
    IReadOnlyList<Topic> Topics,
    IReadOnlyList<LedgerEntry> Ledger,
    IReadOnlyList<ExpenseSplit> Splits,
    IReadOnlyList<SkillVote> SkillVotesGiven,
    IReadOnlyList<SkillVote> SkillVotesReceived,
    IReadOnlyList<Wager> Wagers,
    IReadOnlyList<ClubRecord> Records,
    IReadOnlyList<PushDevice> Devices,
    IReadOnlyList<ImageReport> ImageReportsMade);

public interface IPersonalDataRepository
{
    Task<PersonalData> LoadAsync(Guid personId, CancellationToken ct);

    Task<AccountInfo> GetAccountAsync(Guid userId, CancellationToken ct);

    /// <summary>Marca a conta de login para ser apagada junto com a próxima gravação, tudo ou nada.</summary>
    Task RemoveAccountAsync(Guid userId, CancellationToken ct);
}
