using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;

namespace CadeAEscalacao.Domain.Bets;

/// <summary>
/// Aposta de um membro, em pontos fictícios do clube: no resultado de um amistoso ou em quem termina a temporada em 1º.
/// Cada pessoa tem uma aposta por disputa, que pode trocar enquanto as apostas estão abertas.
/// </summary>
public sealed class Wager
{
    private Wager(Guid clubId, Guid personId)
    {
        ClubId = clubId;
        PersonId = personId;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid ClubId { get; private init; }

    public Guid PersonId { get; private init; }

    public Guid? FriendlyId { get; private init; }

    public Guid? ChampionshipId { get; private init; }

    public Guid? SeasonId { get; private init; }

    /// <summary>Palpite no amistoso, do ponto de vista do clube.</summary>
    public GameOutcome? Outcome { get; private set; }

    /// <summary>Palpite na temporada: quem termina em 1º.</summary>
    public Guid? PickedPersonId { get; private set; }

    public int Amount { get; private set; }

    public static Wager OnFriendly(Club club, Friendly friendly, Guid personId, GameOutcome outcome, int amount, int available, DateTimeOffset now)
    {
        Guard.Ensure(BetRules.IsOpen(friendly, now), "As apostas deste amistoso estão fechadas.");
        var wager = new Wager(club.Id, personId) { FriendlyId = friendly.Id };
        wager.ChangeFriendly(club, friendly, outcome, amount, available, now);
        return wager;
    }

    public static Wager OnSeason(Club club, Championship championship, Season season, Guid personId, Guid pickedPersonId, int amount, int available, bool isOpen)
    {
        Guard.Ensure(championship.ClubId == club.Id, "Este campeonato não é do clube.");
        var wager = new Wager(club.Id, personId) { ChampionshipId = championship.Id, SeasonId = season.Id };
        wager.ChangeSeason(club, championship, pickedPersonId, amount, available, isOpen);
        return wager;
    }

    /// <param name="available">Saldo livre da pessoa, sem contar esta aposta.</param>
    public void ChangeFriendly(Club club, Friendly friendly, GameOutcome outcome, int amount, int available, DateTimeOffset now)
    {
        Guard.Ensure(BetRules.IsOpen(friendly, now), "As apostas deste amistoso estão fechadas.");
        Guard.Ensure(outcome != GameOutcome.Draw || ModalityRules.For(friendly.Modality).AllowsDraw, "Esta modalidade não tem empate.");
        Place(club, amount, available);
        Outcome = outcome;
    }

    public void ChangeSeason(Club club, Championship championship, Guid pickedPersonId, int amount, int available, bool isOpen)
    {
        Guard.Ensure(isOpen, "As apostas desta temporada estão fechadas.");
        Guard.Ensure(championship.FindPlayer(pickedPersonId) is not null, "Escolha alguém do elenco do campeonato.");
        Place(club, amount, available);
        PickedPersonId = pickedPersonId;
    }

    public void ReplacePerson(Guid fromId, Guid toId)
    {
        if (PickedPersonId == fromId)
        {
            PickedPersonId = toId;
        }
    }

    private void Place(Club club, int amount, int available)
    {
        Guard.Ensure(club.IsMember(PersonId), "Só membros do clube apostam.");
        Guard.Ensure(amount >= 1, "Aposte pelo menos 1 ponto.");
        Guard.Ensure(amount <= available, $"Você tem {available} pontos para apostar.");
        Amount = amount;
    }
}

/// <summary>Como as apostas abrem, fecham e pagam.</summary>
public static class BetRules
{
    /// <summary>Pontos com que cada membro começa em cada clube.</summary>
    public const int InitialBalance = 1000;

    /// <summary>Amistoso marcado, até a hora do jogo.</summary>
    public static bool IsOpen(Friendly friendly, DateTimeOffset now) => friendly.Status == FriendlyStatus.Scheduled && now < friendly.PlaysAt;

    /// <summary>Temporada que ainda não terminou e ainda não teve nenhum jogo encerrado.</summary>
    public static bool IsOpen(Season season, IEnumerable<GameDay> gameDays, DateOnly today) =>
        today <= season.EndsOn && !gameDays.Any(d => d.Status == GameDayStatus.Finished && season.Contains(d.Date));

    /// <summary>Resultado do amistoso visto pelo clube. Nulo enquanto não acabou.</summary>
    public static GameOutcome? OutcomeFor(Friendly friendly, Guid clubId)
    {
        if (friendly is not { Status: FriendlyStatus.Finished, Score: { } score, OpponentScore: { } opponent })
        {
            return null;
        }

        var difference = friendly.ClubId == clubId ? score - opponent : opponent - score;
        return difference > 0 ? GameOutcome.Win : difference < 0 ? GameOutcome.Loss : GameOutcome.Draw;
    }

    /// <summary>
    /// Divide o bolo da disputa entre quem acertou, na proporção do que cada um apostou (arredondado para baixo).
    /// Se ninguém acertou, cada um recebe o que apostou de volta.
    /// </summary>
    /// <returns>Quanto cada aposta recebe, pelo id dela.</returns>
    public static IReadOnlyDictionary<Guid, int> Payouts(IReadOnlyCollection<Wager> wagers, Func<Wager, bool> won)
    {
        var pool = wagers.Sum(w => (long)w.Amount);
        var winning = wagers.Where(won).Sum(w => (long)w.Amount);
        return winning == 0
            ? wagers.ToDictionary(w => w.Id, w => w.Amount)
            : wagers.ToDictionary(w => w.Id, w => won(w) ? (int)(w.Amount * pool / winning) : 0);
    }
}
