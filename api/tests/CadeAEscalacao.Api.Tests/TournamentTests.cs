using System.Net;
using System.Net.Http.Json;
using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.Home;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Application.Tournaments;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Api.Tests;

/// <summary>Campeonatos internos do clube e os abertos, do pedido de inscrição até o campeão.</summary>
public sealed class TournamentTests : IDisposable
{
    private const string Color = "#6D28D9";

    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static object NewTournament(
        string kind = "Teams", string? modality = "Futsal", string? sport = null, bool isPublic = true, string format = "Knockout", string name = "Copa") => new
    {
        name, kind, modality, sport, isPublic, format, scoring = (object?)null, startsOn = "2026-08-01", endsOn = "2026-11-30", doubleRound = false, groupCount = 2, qualifiersPerGroup = 2,
    };

    private static ClubRequest NewClub(string name) => new(name, name, ["#166534"], "BR", null, [Modality.Futsal], IsPublic: true);

    private async Task<(ApiClient Client, Guid Id)> PersonAsync(string name)
    {
        var client = await _factory.SignUpAsync(name);
        return (client, (await client.GetAsync<MeResponse>("/api/me")).PersonId!.Value);
    }

    private static async Task<HttpStatusCode> PostStatusAsync(ApiClient client, string url, object? body = null) =>
        (await client.Http.PostAsJsonAsync(url, body ?? new { }, ApiFactory.JsonOptions)).StatusCode;

    private static async Task PlayAllAsync(ApiClient organizer, string url)
    {
        while ((await organizer.GetAsync<TournamentDetails>(url)).Fixtures.FirstOrDefault(f => f is { HomeScore: null, HomeId: not null, AwayId: not null }) is { } next)
        {
            await organizer.PutAsync($"{url}/fixtures/{next.Id}/result", new { homeScore = 1, awayScore = 1, penalties = new { home = 5, away = 4 } });
        }
    }

    [Fact]
    public async Task Internal_BoardBuildsTheTeamsOnlyWithMembers()
    {
        var (ana, anaId) = await PersonAsync("Ana");
        var (bia, biaId) = await PersonAsync("Bia");
        var (outsider, outsiderId) = await PersonAsync("Caio");
        var club = await ana.CreateAsync("/api/clubs", NewClub("Clube da Ana"));
        await ana.PostAsync($"/api/clubs/{club}/invitations", new { personId = biaId });
        await bia.PostAsync($"/api/clubs/{club}/invitations/answer", new { accept = true });
        var guest = await ana.CreateAsync($"/api/clubs/{club}/members", new { name = "Sem Conta" });
        Assert.Equal(HttpStatusCode.Forbidden, await PostStatusAsync(bia, $"/api/clubs/{club}/tournaments", NewTournament()));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await PostStatusAsync(ana, $"/api/clubs/{club}/tournaments", NewTournament(modality: null, sport: "Tênis")));

        var id = await ana.CreateAsync($"/api/clubs/{club}/tournaments", NewTournament());
        var url = $"/api/tournaments/{id}";
        object Team(string name, params Guid[] ids) => new { team = new { name, color = Color, personIds = ids } };
        await ana.PostAsync($"{url}/entrants", Team("Titulares", anaId, biaId));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await PostStatusAsync(ana, $"{url}/entrants", Team("De fora", outsiderId)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await PostStatusAsync(ana, $"{url}/entrants", Team("Repetido", biaId)));
        Assert.Equal(HttpStatusCode.Forbidden, await PostStatusAsync(bia, $"{url}/entrants", Team("Reservas", guest)));
        await ana.PostAsync($"{url}/entrants", Team("Reservas", guest));

        // A diretoria vê a idade para separar por faixa; o membro, não.
        var board = await ana.GetAsync<TournamentDetails>(url);
        Assert.Equal((3, 1), (board.Candidates.Count, board.Candidates.Count(c => c.Age is null)));
        Assert.Equal(("Clube da Ana", true, false), (board.Club!.Name, board.IsOrganizer, board.Settings.IsPublic));
        var member = await bia.GetAsync<TournamentDetails>(url);
        Assert.Equal((0, 2, false), (member.Candidates.Count, member.Entrants.Count, member.CanDelete));

        // O interno não aparece fora do clube.
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.Http.GetAsync(url)).StatusCode);
        Assert.Empty(await outsider.GetAsync<List<TournamentSummary>>("/api/tournaments/public"));
        Assert.Empty(await ana.GetAsync<List<TournamentSummary>>("/api/tournaments"));
        Assert.Equal(2, Assert.Single(await bia.GetAsync<List<TournamentSummary>>($"/api/clubs/{club}/tournaments")).Competitors);

        // Quem sai do clube sai da equipe.
        await ana.DeleteAsync($"/api/clubs/{club}/members/{biaId}");
        Assert.Equal(["Ana"], (await ana.GetAsync<TournamentDetails>(url)).Entrants.Single(e => e.Name == "Titulares").Players.Select(p => p.Name));

        await ana.PostAsync($"{url}/start");
        await PlayAllAsync(ana, url);

        // Lança os gols e depois corrige: sobe o de um jogador e tira o do outro.
        var played = await ana.GetAsync<TournamentDetails>(url);
        var players = played.Entrants.SelectMany(e => e.Players).Select(p => p.Id).ToList();
        foreach (var stats in new object[][] { [.. players.Select(p => new { playerId = p, goals = 1 })], [new { playerId = players[0], goals = 2, redCards = 1 }] })
        {
            await ana.PutAsync($"{url}/fixtures/{played.Fixtures[0].Id}/result", new { homeScore = 2, awayScore = 2, penalties = new { home = 5, away = 4 }, stats });
        }

        Assert.Equal(new PlayerStats(players[0], 2, RedCards: 1), Assert.Single((await ana.GetAsync<TournamentDetails>(url)).Fixtures[0].Stats));
        var final = await ana.GetAsync<TournamentDetails>(url);
        Assert.Equal(TournamentStatus.Finished, final.Status);
        Assert.Contains(final.Entrants, e => e.Id == final.ChampionId);
        await ana.DeleteAsync(url);
        Assert.Empty(await ana.GetAsync<List<TournamentSummary>>($"/api/clubs/{club}/tournaments"));
    }

    [Fact]
    public async Task Open_TeamsAskToEnter_AndEveryOrganizerDecides()
    {
        var (ana, _) = await PersonAsync("Ana");
        var (bia, biaId) = await PersonAsync("Bia");
        var (caio, caioId) = await PersonAsync("Caio");
        var (davi, daviId) = await PersonAsync("Davi");
        var id = await ana.CreateAsync("/api/tournaments", NewTournament());
        var url = $"/api/tournaments/{id}";
        Assert.Equal("Copa", Assert.Single(await caio.GetAsync<List<TournamentSummary>>("/api/tournaments/public?text=cop")).Name);

        await ana.PutAsync($"{url}/organizers/{biaId}", new { });
        var team = new { name = "Raios", color = Color, personIds = new[] { caioId, daviId }, guestNames = new[] { "Zeca" } };
        await caio.PostAsync($"{url}/entry", new { team });

        // O pedido é visto por quem organiza e por quem pediu.
        Assert.Equal(EntrantStatus.Requested, Assert.Single((await caio.GetAsync<TournamentDetails>(url)).Entrants).Status);
        var (eva, _) = await PersonAsync("Eva");
        Assert.Empty((await eva.GetAsync<TournamentDetails>(url)).Entrants);
        var alert = Assert.Single((await bia.GetAsync<HomeResponse>("/api/home")).Alerts);
        Assert.Equal(("Tournament", "Copa", id), (alert.Kind, alert.Title, alert.TournamentId!.Value));

        var entrant = Assert.Single((await bia.GetAsync<TournamentDetails>(url)).Entrants).Id;
        Assert.Equal(HttpStatusCode.Forbidden, await PostStatusAsync(caio, $"{url}/entrants/{entrant}/accept"));
        await bia.PostAsync($"{url}/entrants/{entrant}/accept");
        var seen = Assert.Single((await eva.GetAsync<TournamentDetails>(url)).Entrants);
        Assert.Equal(("Raios", "Caio", false), (seen.Name, seen.Captain!.Name, seen.IsMine));
        Assert.Equal(["Caio", "Davi", "Zeca"], seen.Players.Select(p => p.Name));

        // O responsável muda a equipe; quem foi posto nela pode sair; os outros não mexem.
        var changed = new { name = "Raios FC", color = Color, personIds = new[] { caioId, daviId } };
        await caio.PutAsync($"{url}/entrants/{entrant}", changed);
        Assert.Equal(HttpStatusCode.Forbidden, (await davi.Http.PutAsJsonAsync($"{url}/entrants/{entrant}", changed, ApiFactory.JsonOptions)).StatusCode);
        await davi.DeleteAsync($"{url}/players/me");
        Assert.Equal(["Caio"], Assert.Single((await ana.GetAsync<TournamentDetails>(url)).Entrants).Players.Select(p => p.Name));

        // Só quem criou exclui.
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.DeleteAsync(url)).StatusCode);
        await ana.DeleteAsync(url);
        Assert.Empty(await caio.GetAsync<List<TournamentSummary>>("/api/tournaments"));
    }

    [Fact]
    public async Task Open_PrivateIndividual_IsSeenOnlyByWhoIsInvited()
    {
        var (ana, _) = await PersonAsync("Ana");
        var (bia, biaId) = await PersonAsync("Bia");
        var (caio, _) = await PersonAsync("Caio");
        var id = await ana.CreateAsync("/api/tournaments", NewTournament("Individual", null, "Tênis", isPublic: false));
        var url = $"/api/tournaments/{id}";
        Assert.Empty(await caio.GetAsync<List<TournamentSummary>>("/api/tournaments/public"));
        Assert.Equal(HttpStatusCode.Forbidden, (await caio.Http.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await PostStatusAsync(caio, $"{url}/entry"));

        await ana.PostAsync($"{url}/invitations", new { personId = biaId });
        Assert.Equal(TournamentRole.Invited, Assert.Single(await bia.GetAsync<List<TournamentSummary>>("/api/tournaments")).MyRole);
        Assert.Contains("convidado", Assert.Single((await bia.GetAsync<HomeResponse>("/api/home")).Alerts).Text);
        await bia.PostAsync($"{url}/entry", new { });
        await ana.PostAsync($"{url}/entrants", new { name = "Zeca" });
        await ana.PostAsync($"{url}/start");
        await PlayAllAsync(ana, url);

        var final = await bia.GetAsync<TournamentDetails>(url);
        Assert.Equal((TournamentStatus.Finished, "Tênis", (string?)null), (final.Status, final.Settings.Sport, final.Club?.Name));
        Assert.Equal(["Bia", "Zeca"], final.Entrants.Select(e => e.Name));
    }

    [Fact]
    public async Task Open_BetweenClubs_TheBoardAnswers_AndMembersFollow()
    {
        var (ana, _) = await PersonAsync("Ana");
        var (bia, _) = await PersonAsync("Bia");
        var (caio, caioId) = await PersonAsync("Caio");
        var club = await bia.CreateAsync("/api/clubs", NewClub("Clube da Bia"));
        await bia.PostAsync($"/api/clubs/{club}/invitations", new { personId = caioId });
        await caio.PostAsync($"/api/clubs/{club}/invitations/answer", new { accept = true });
        var id = await ana.CreateAsync("/api/tournaments", NewTournament("Clubs", isPublic: false));
        var url = $"/api/tournaments/{id}";
        await ana.PostAsync($"{url}/invitations", new { clubId = club });
        Assert.Contains("Clube da Bia", Assert.Single((await bia.GetAsync<HomeResponse>("/api/home")).Alerts).Text);
        Assert.Equal(HttpStatusCode.Forbidden, (await caio.Http.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, await PostStatusAsync(caio, $"{url}/entry", new { clubId = club }));

        await bia.PostAsync($"{url}/entry", new { clubId = club });

        Assert.Equal("Clube da Bia", Assert.Single((await caio.GetAsync<TournamentDetails>(url)).Entrants).Name);
        // Não vira campeonato do clube, mas impede excluir o clube.
        Assert.Empty(await bia.GetAsync<List<TournamentSummary>>($"/api/clubs/{club}/tournaments"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await bia.Http.DeleteAsync($"/api/clubs/{club}")).StatusCode);
    }

    [Fact]
    public async Task Internal_GuestLinkedToAnAccount_StaysInTheTeam()
    {
        var (ana, _) = await PersonAsync("Ana");
        var club = await ana.CreateAsync("/api/clubs", NewClub("Clube da Ana"));
        var guest = await ana.CreateAsync($"/api/clubs/{club}/members", new { name = "Zeca" });
        var id = await ana.CreateAsync($"/api/clubs/{club}/tournaments", NewTournament());
        await ana.PostAsync($"/api/tournaments/{id}/entrants", new { team = new { name = "Titulares", color = Color, personIds = new[] { guest } } });

        var (zeca, zecaId) = await PersonAsync("Zequinha");
        await zeca.PostAsync($"/api/clubs/{club}/join-requests");
        var request = Assert.Single((await ana.GetAsync<ClubDetails>($"/api/clubs/{club}")).JoinRequests);
        await ana.PostAsync($"/api/clubs/{club}/join-requests/{request.Id}/approve", new { existingPersonId = guest });

        var player = Assert.Single(Assert.Single((await zeca.GetAsync<TournamentDetails>($"/api/tournaments/{id}")).Entrants).Players);
        Assert.Equal(zecaId, player.Person!.Id);
    }
}
