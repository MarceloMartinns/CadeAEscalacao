using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.Moderation;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Application.People;

/// <summary>O que a pessoa precisa saber antes de excluir a conta.</summary>
/// <param name="HasPassword">Quem só entra com o Google não tem senha para confirmar.</param>
/// <param name="ClubsToHandOver">Clubes em que precisa passar a presidência antes. Enquanto houver algum, a exclusão é recusada.</param>
/// <param name="ClubsLeftAlone">Clubes que ficam sem ninguém com acesso.</param>
/// <param name="TournamentsLeftAlone">Campeonatos abertos, ainda não terminados, que ficam sem organizador.</param>
public sealed record AccountDeletionInfo(
    bool HasPassword, IReadOnlyList<string> ClubsToHandOver, IReadOnlyList<string> ClubsLeftAlone, IReadOnlyList<string> TournamentsLeftAlone);

/// <summary>Exclusão da própria conta: apaga os dados pessoais e deixa os resultados antigos com "Jogador removido".</summary>
public sealed class AccountDeletionService(
    ICurrentUser user,
    IPersonRepository people,
    IPersonalDataRepository personalData,
    IPushDeviceRepository devices,
    ISkillVoteRepository votes,
    IImageReportRepository imageReports,
    IImageStorage images,
    IUnitOfWork unitOfWork)
{
    public async Task<AccountDeletionInfo> GetAsync(CancellationToken ct)
    {
        var account = await personalData.GetAccountAsync(user.UserId, ct);
        if (await people.FindByUserAsync(user.UserId, ct) is not { } person)
        {
            return new(account.HasPassword, [], [], []);
        }

        var data = await personalData.LoadAsync(person.Id, ct);
        var toHandOver = await ClubsToHandOverAsync(data, person.Id, ct);
        return new(
            account.HasPassword,
            toHandOver,
            [.. data.Clubs.Where(c => c.PresidentId == person.Id).Select(c => c.Name).Except(toHandOver).Order()],
            [.. data.Tournaments.Where(t => t.DependsOn(person.Id)).Select(t => t.Name).Order()]);
    }

    /// <summary>Exclui a conta de quem fez a requisição. A senha já foi conferida.</summary>
    public async Task DeleteAsync(CancellationToken ct)
    {
        string? photo = null;
        if (await people.FindByUserAsync(user.UserId, ct) is { } person)
        {
            var data = await personalData.LoadAsync(person.Id, ct);
            if (await ClubsToHandOverAsync(data, person.Id, ct) is { Count: > 0 } clubs)
            {
                throw new DomainException($"Passe a presidência ou exclua o clube antes: {string.Join(", ", clubs)}.");
            }

            Forget(data, person.Id);
            photo = person.Erase();
            await imageReports.RemoveOfImageAsync(photo, ct);
        }

        await personalData.RemoveAccountAsync(user.UserId, ct);
        await unitOfWork.SaveAsync(ct);
        if (photo is not null)
        {
            await images.DeleteAsync(photo, ct);
        }
    }

    private void Forget(PersonalData data, Guid personId)
    {
        foreach (var club in data.Clubs)
        {
            club.Forget(personId);
            foreach (var championship in data.Championships.Where(c => c.ClubId == club.Id))
            {
                championship.FollowMembers(club);
            }
        }

        foreach (var day in data.GameDays)
        {
            day.Forget(personId);
        }

        foreach (var friendly in data.Friendlies)
        {
            friendly.Forget(personId);
        }

        foreach (var tournament in data.Tournaments)
        {
            tournament.Forget(personId);
        }

        foreach (var topic in data.Topics)
        {
            topic.EraseTextsOf(personId);
        }

        foreach (var entry in data.Ledger)
        {
            entry.EraseNote();
        }

        // Os votos que a pessoa deu ficam, já sem ligação com ela, para as médias dos outros não mudarem.
        foreach (var vote in data.SkillVotesReceived)
        {
            votes.Remove(vote);
        }

        foreach (var report in data.ImageReportsMade)
        {
            report.ForgetReporter();
        }

        foreach (var device in data.Devices)
        {
            devices.Remove(device);
        }
    }

    private async Task<IReadOnlyList<string>> ClubsToHandOverAsync(PersonalData data, Guid personId, CancellationToken ct)
    {
        var presided = data.Clubs.Where(c => c.PresidentId == personId).ToList();
        var accounts = (await people.ByIdAsync(presided.SelectMany(c => c.Members).Select(m => m.PersonId), ct))
            .Values.Where(p => p.HasAccount).Select(p => p.Id).ToHashSet();
        return [.. presided.Where(c => c.NeedsSuccessorOf(personId, accounts)).Select(c => c.Name).Order()];
    }
}
