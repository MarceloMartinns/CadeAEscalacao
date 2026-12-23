using System.Net;
using System.Net.Http.Json;
using CadeAEscalacao.Application.Championships;
using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.Finance;
using CadeAEscalacao.Application.GameDays;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.GameDays;

namespace CadeAEscalacao.Api.Tests;

/// <summary>Pagamentos do clube, das listas de jogo até o saldo.</summary>
public sealed class FinanceTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    /// <summary>Ana preside; Bia tem conta; os outros não. Todos são mensalistas, menos o Zeca.</summary>
    private sealed record Setup(ApiClient Ana, ApiClient Bia, Guid ClubId, Guid ChampionshipId, Dictionary<string, Guid> People);

    private async Task<Setup> SetupAsync(string seasonStart = "2026-01-01", string seasonEnd = "2026-12-20")
    {
        var ana = await _factory.SignUpAsync("Ana");
        var bia = await _factory.SignUpAsync("Bia");
        var clubId = await ana.CreateAsync("/api/clubs", new ClubRequest("Clube de teste", "Teste", ["#166534"], "BR", null, [Modality.Futsal], IsPublic: true));
        var people = new Dictionary<string, Guid>
        {
            ["Ana"] = (await ana.GetAsync<MeResponse>("/api/me")).PersonId!.Value,
            ["Bia"] = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value,
        };
        await ana.PostAsync($"/api/clubs/{clubId}/invitations", new { personId = people["Bia"] });
        await bia.PostAsync($"/api/clubs/{clubId}/invitations/answer", new { accept = true });
        foreach (var name in new[] { "Davi", "Enzo", "Fabi", "Zeca" })
        {
            people[name] = await ana.CreateAsync($"/api/clubs/{clubId}/members", new { name });
        }

        var championshipId = await ana.CreateAsync($"/api/clubs/{clubId}/championships", new CreateChampionshipRequest(
            new ChampionshipRequest("Domingo", Modality.Futsal, 3, DayOfWeek.Sunday, new TimeOnly(9, 0), null, ScoringRule.Default, new(SubstituteOrder.SignUp)),
            new SeasonRequest("Temporada", DateOnly.Parse(seasonStart), DateOnly.Parse(seasonEnd))));
        var roster = (await ana.GetAsync<ChampionshipDetails>($"/api/championships/{championshipId}")).Roster.Select(p => p.Person.Id).ToHashSet();
        foreach (var (name, id) in people.Where(p => p.Key != "Zeca"))
        {
            var body = new { personId = id, kind = "Regular", positions = Array.Empty<string>(), rating = (int?)null };
            await (roster.Contains(id) ? ana.PutAsync($"/api/championships/{championshipId}/players/{id}", body) : ana.PostAsync($"/api/championships/{championshipId}/players", body));
        }

        if (!roster.Contains(people["Zeca"]))
        {
            await ana.PostAsync($"/api/championships/{championshipId}/players", new { personId = people["Zeca"], kind = "OccasionalSubstitute" });
        }

        await ana.PostAsync($"/api/championships/{championshipId}/pairs", new { firstId = people["Ana"], secondId = people["Bia"] });
        return new Setup(ana, bia, clubId, championshipId, people);
    }

    /// <summary>Jogo de 13/12 encerrado: o Davi avisou antes da lista, o Enzo saiu fora do prazo e o Zeca jogou de avulso.</summary>
    private static async Task<Guid> PlayAsync(Setup s)
    {
        var dayId = await s.Ana.CreateAsync($"/api/championships/{s.ChampionshipId}/game-days",
            new { date = "2026-12-13", coachPersonId = s.People["Ana"], absentPersonIds = new[] { s.People["Davi"] } });
        var url = $"/api/game-days/{dayId}";
        var day = await s.Ana.GetAsync<GameDayDetails>(url);
        await s.Ana.DeleteAsync($"{url}/entries/{day.Playing.Single(e => e.Person?.Name == "Enzo").Id}");
        await s.Ana.PostAsync($"{url}/entries", new { personIds = new[] { s.People["Zeca"] } });
        await s.Ana.PostAsync($"{url}/close");
        day = await s.Ana.GetAsync<GameDayDetails>(url);
        var others = day.Playing.Select(e => e.Id).Where(id => id != day.CoachEntryId && id != day.PartnerEntryId).ToList();
        await s.Ana.PutAsync($"{url}/sides", new { sideA = others.Take(1), sideB = others.Skip(1) });
        await s.Ana.PutAsync($"{url}/choice", new { side = "A" });
        await s.Ana.PutAsync($"{url}/result", new { scoreA = 5, scoreB = 3 });
        return dayId;
    }

    [Fact]
    public async Task Finance_GameChargesComeFromTheList_AndMembersOnlySeeTheirOwn()
    {
        var s = await SetupAsync();
        var url = $"/api/clubs/{s.ClubId}/finance";
        var dayId = await PlayAsync(s);
        Assert.Null((await s.Ana.GetAsync<ClubFinance>(url)).Sheet);

        await s.Ana.PutAsync($"/api/championships/{s.ChampionshipId}/billing", new { startsOn = "2026-12-01", noticeDays = 2, regularPrice = 13, guestPrice = 15.5 });
        await s.Ana.PutAsync($"{url}/openings", new { date = "2026-12-01", items = new object[] { new { personId = s.People["Bia"], amount = -39 }, new { personId = s.People["Zeca"], amount = -20, note = "22/03 e 24/05" } } });
        var payment = await s.Ana.CreateAsync($"{url}/entries", new { personId = s.People["Bia"], kind = "Payment", amount = 65, date = "2026-12-05" });

        var all = await s.Ana.GetAsync<ClubFinance>($"{url}?month=2026-12");
        Assert.True(all.CanManage);
        Assert.Equal(-13, all.MyBalance);
        SheetRow Row(string name) => all.Sheet!.Rows.Single(r => r.Person.Name == name);
        Assert.Equal(["Ana", "Bia", "Davi", "Enzo", "Fabi"], all.Sheet!.Rows.Select(r => r.Person.Name));
        Assert.Equal((-39m, 65m, 13m, 0m), (Row("Bia").Opening, Row("Bia").Paid, Row("Bia").Closing, Row("Bia").Due));
        Assert.True(Assert.Single(Row("Enzo").Charges) is { Amount: 13, IsLate: true, IsManual: false });
        Assert.Equal((0m, 0m), (Assert.Single(Row("Davi").Charges).Amount, Row("Davi").Due));
        Assert.Equal(13, Row("Ana").Due);
        var zeca = Assert.Single(all.Guests);
        Assert.Equal(("Zeca", -35.5m, 20m), (zeca.Person.Name, zeca.Balance, zeca.Older));
        Assert.Equal([new DateOnly(2026, 12, 13)], zeca.OpenGames);
        Assert.Equal(2, all.Openings.Count);
        Assert.Equal(s.People.Where(p => p.Key != "Zeca").Select(p => p.Value).Order(), all.RegularIds.Order());

        // O mês seguinte começa com o que sobrou.
        Assert.Equal(13, (await s.Ana.GetAsync<ClubFinance>($"{url}?month=2027-01")).Sheet!.Rows.Single(r => r.Person.Name == "Bia").Opening);

        var mine = await s.Bia.GetAsync<ClubFinance>($"{url}?month=2026-12");
        Assert.True(mine is { CanManage: false, MyBalance: 13, Guests: [], RegularIds: [], Openings: [] });
        Assert.Equal("Bia", Assert.Single(mine.Sheet!.Rows).Person.Name);
        var statement = await s.Bia.GetAsync<Statement>($"{url}/people/{s.People["Bia"]}");
        Assert.Equal([("Jogo · Domingo", 13m), ("Pagamento", 26m), ("Saldo inicial", -39m)], statement.Lines.Select(l => (l.Description, l.Balance)));

        // Quem não é da diretoria não vê a conta dos outros nem muda nada.
        foreach (var refused in new[]
        {
            await s.Bia.Http.GetAsync($"{url}/people/{s.People["Zeca"]}"),
            await s.Bia.Http.GetAsync($"/api/game-days/{dayId}/charges"),
            await s.Bia.Http.DeleteAsync($"/api/ledger/{payment}"),
            await s.Bia.Http.PostAsJsonAsync($"{url}/entries", new { personId = s.People["Bia"], kind = "Payment", amount = 65, date = "2026-12-05" }, ApiFactory.JsonOptions),
            await s.Bia.Http.PutAsJsonAsync($"{url}/openings", new { date = "2026-12-01", items = Array.Empty<object>() }, ApiFactory.JsonOptions),
            await s.Bia.Http.PutAsJsonAsync($"/api/game-days/{dayId}/charges", new { charges = Array.Empty<object>() }, ApiFactory.JsonOptions),
            await s.Bia.Http.PutAsJsonAsync($"/api/championships/{s.ChampionshipId}/billing", new { startsOn = "2026-12-01", noticeDays = 2, regularPrice = 0, guestPrice = 0 }, ApiFactory.JsonOptions),
            await (await _factory.SignUpAsync("Caio")).Http.GetAsync(url),
        })
        {
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        }

        await s.Ana.DeleteAsync($"/api/ledger/{payment}");
        Assert.Equal(-52, (await s.Bia.GetAsync<ClubFinance>(url)).MyBalance);
    }

    [Fact]
    public async Task Finance_StatementListsTheGamesPlayed_EvenWithoutBilling()
    {
        var s = await SetupAsync();
        var dayId = await PlayAsync(s);
        var day = await s.Ana.GetAsync<GameDayDetails>($"/api/game-days/{dayId}");
        async Task<IReadOnlyList<PlayedGame>> GamesOf(string name) =>
            (await s.Ana.GetAsync<Statement>($"/api/clubs/{s.ClubId}/finance/people/{s.People[name]}")).Games;

        // Placar 5 x 3: cada um vê o do próprio time primeiro.
        foreach (var entry in day.Playing)
        {
            var game = Assert.Single(await GamesOf(entry.Person!.Name));
            var expected = entry.Side == Side.A ? (5, 3, 2) : (3, 5, -2);
            Assert.Equal((dayId, new DateOnly(2026, 12, 13), "Domingo"), (game.Id, game.Date, game.Championship));
            Assert.Equal(expected, (game.Score!.Value, game.Against!.Value, game.Difference));
        }

        // Quem avisou que não ia e quem saiu fora do prazo não jogaram, mesmo que paguem.
        await s.Ana.PutAsync($"/api/championships/{s.ChampionshipId}/billing", new { startsOn = "2026-12-01", noticeDays = 2, regularPrice = 13, guestPrice = 15 });
        Assert.Empty(await GamesOf("Davi"));
        Assert.Empty(await GamesOf("Enzo"));
        Assert.Single(await GamesOf("Zeca"));
    }

    [Fact]
    public async Task Finance_BoardDecidesWhoPaysAGame_AndTheNewPriceKeepsOldGames()
    {
        var s = await SetupAsync();
        var dayId = await PlayAsync(s);
        await s.Ana.PutAsync($"/api/championships/{s.ChampionshipId}/billing", new { startsOn = "2026-12-01", noticeDays = 2, regularPrice = 13, guestPrice = 15 });
        var url = $"/api/game-days/{dayId}/charges";

        await s.Ana.PutAsync(url, new { charges = new[] { new { personId = s.People["Enzo"], isCharged = false }, new { personId = s.People["Davi"], isCharged = true } } });
        var game = await s.Ana.GetAsync<GameCharges>(url);
        Assert.Equal([("Davi", true), ("Enzo", false)], game.People.Where(p => p.IsManual).Select(p => (p.Person.Name, p.IsCharged)));
        await s.Ana.PutAsync(url, new { charges = Array.Empty<object>() });
        Assert.DoesNotContain((await s.Ana.GetAsync<GameCharges>(url)).People, p => p.IsManual);

        await s.Ana.PutAsync($"/api/championships/{s.ChampionshipId}/billing", new { startsOn = "2026-12-01", noticeDays = 2, regularPrice = 20, guestPrice = 25, priceFrom = "2026-12-14" });
        Assert.Equal(13, (await s.Ana.GetAsync<GameCharges>(url)).People.First(p => p.IsRegular).Price);
    }

    [Fact]
    public async Task Finance_GuestGamesAddedByHand_AreNotChargedTwice()
    {
        var s = await SetupAsync();
        var url = $"/api/clubs/{s.ClubId}/finance";
        await PlayAsync(s);
        await s.Ana.PutAsync($"/api/championships/{s.ChampionshipId}/billing", new { startsOn = "2026-12-01", noticeDays = 2, regularPrice = 13, guestPrice = 15 });
        var body = new { personId = s.People["Zeca"], dates = new[] { "2026-11-22", "2026-11-15" }, amount = 14 };
        Assert.Equal(HttpStatusCode.Forbidden, (await s.Bia.Http.PostAsJsonAsync($"{url}/guest-games", body, ApiFactory.JsonOptions)).StatusCode);
        await s.Ana.PostAsync($"{url}/guest-games", body);

        var zeca = Assert.Single((await s.Ana.GetAsync<ClubFinance>(url)).Guests);
        Assert.Equal((-43m, 0m), (zeca.Balance, zeca.Older));
        Assert.Equal([new(2026, 11, 15), new(2026, 11, 22), new DateOnly(2026, 12, 13)], zeca.OpenGames);

        // O pagamento cobre o mais antigo primeiro.
        await s.Ana.PostAsync($"{url}/entries", new { personId = s.People["Zeca"], kind = "Payment", amount = 14, date = "2026-12-14" });
        Assert.Equal([new(2026, 11, 22), new DateOnly(2026, 12, 13)], Assert.Single((await s.Ana.GetAsync<ClubFinance>(url)).Guests).OpenGames);

        // Dia já cobrado pela lista, dia já anotado e nenhum dia.
        foreach (var dates in new string[][] { ["2026-12-13"], ["2026-10-04", "2026-11-22"], [] })
        {
            var refused = await s.Ana.Http.PostAsJsonAsync($"{url}/guest-games", new { personId = s.People["Zeca"], dates, amount = 14 }, ApiFactory.JsonOptions);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        }
    }

    [Fact]
    public async Task Finance_MonthAheadShowsWhatIsMissing()
    {
        var s = await SetupAsync("2090-01-01", "2090-12-31");
        await s.Ana.PutAsync($"/api/championships/{s.ChampionshipId}/billing", new { startsOn = "2090-01-01", noticeDays = 2, regularPrice = 13, guestPrice = 15 });
        var url = $"/api/clubs/{s.ClubId}/finance";
        await s.Ana.PostAsync($"{url}/entries", new { personId = s.People["Bia"], kind = "Payment", amount = 65, date = "2090-01-02" });
        await s.Ana.PostAsync($"{url}/entries", new { personId = s.People["Davi"], kind = "Adjustment", amount = 5, date = "2090-01-02", note = "Comprou a bola" });

        // Janeiro de 2090 tem cinco domingos.
        var sheet = (await s.Ana.GetAsync<ClubFinance>($"{url}?month=2090-01")).Sheet!;
        Assert.Equal(5, sheet.UpcomingGames);
        Assert.Equal([("Ana", 65m), ("Bia", 0m), ("Davi", 60m)], sheet.Rows.Take(3).Select(r => (r.Person.Name, r.Due)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await s.Ana.Http.GetAsync($"{url}?month=janeiro")).StatusCode);
    }

    [Fact]
    public async Task Finance_SplitIsSharedWithWhoIsInIt_AndTheAccountFollowsTheMerge()
    {
        var s = await SetupAsync();
        var url = $"/api/clubs/{s.ClubId}/finance";
        var body = new { title = "Churrasco", date = "2026-12-13", total = 100, personIds = new[] { s.People["Ana"], s.People["Bia"], s.People["Zeca"] } };
        Assert.Equal(HttpStatusCode.Forbidden, (await s.Bia.Http.PostAsJsonAsync($"{url}/splits", body, ApiFactory.JsonOptions)).StatusCode);
        var split = await s.Ana.CreateAsync($"{url}/splits", body);
        await s.Ana.CreateAsync($"{url}/splits", new { title = "Bola", date = "2026-12-14", total = 90, personIds = new[] { s.People["Zeca"] } });
        await s.Ana.PutAsync($"/api/splits/{split}/people/{s.People["Zeca"]}/paid", new { isPaid = true });
        await s.Ana.PutAsync($"{url}/openings", new { date = "2026-12-01", items = new[] { new { personId = s.People["Zeca"], amount = -15 } } });

        var seen = Assert.Single((await s.Bia.GetAsync<ClubFinance>(url)).Splits);
        Assert.Equal(("Churrasco", 100m, 3), (seen.Title, seen.Total, seen.People));
        Assert.Equal("Bia", Assert.Single(seen.Shares).Person.Name);

        // O Zeca cria a conta, e a diretoria liga ao registro dele.
        var zeca = await _factory.SignUpAsync("Zequinha");
        await zeca.PostAsync($"/api/clubs/{s.ClubId}/join-requests");
        var request = Assert.Single((await s.Ana.GetAsync<ClubDetails>($"/api/clubs/{s.ClubId}")).JoinRequests);
        await s.Ana.PostAsync($"/api/clubs/{s.ClubId}/join-requests/{request.Id}/approve", new { existingPersonId = s.People["Zeca"] });
        var his = await zeca.GetAsync<ClubFinance>(url);
        Assert.Equal((-15m, 2), (his.MyBalance, his.Splits.Count));
        Assert.True(his.Splits.Single(x => x.Id == split).Shares.Single().IsPaid);

        await s.Ana.DeleteAsync($"/api/splits/{split}");
        Assert.Empty((await s.Bia.GetAsync<ClubFinance>(url)).Splits);
    }
}
