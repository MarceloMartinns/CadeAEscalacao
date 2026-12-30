using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Finance;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.Moderation;
using CadeAEscalacao.Domain.Notifications;
using CadeAEscalacao.Domain.People;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Application.People;

/// <summary>
/// Cópia dos dados da própria pessoa, num JSON com os nomes em português para qualquer um entender.
/// Votos secretos que ela recebeu entram só como média, e a nota da diretoria não entra: as telas também não mostram.
/// </summary>
public sealed class DataExportService(
    ICurrentUser user, IPersonRepository people, IClubRepository clubs, IPersonalDataRepository personalData, IImageStorage images, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Readable = new()
    {
        WriteIndented = true,
        // O arquivo é baixado, nunca colocado numa página: os acentos podem ficar legíveis.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public async Task<byte[]> ExportAsync(CancellationToken ct)
    {
        var account = await personalData.GetAccountAsync(user.UserId, ct);
        var file = new JsonObject
        {
            ["geradoEm"] = Moment(clock.GetUtcNow()),
            ["conta"] = new JsonObject
            {
                ["email"] = account.Email,
                ["entraComSenha"] = account.HasPassword,
                ["entraComGoogle"] = account.UsesGoogle,
                ["politicaDePrivacidadeAceitaEm"] = account.PrivacyAcceptedAt is { } acceptedAt ? Moment(acceptedAt) : null,
                ["versaoDaPolitica"] = account.PrivacyVersion,
            },
        };

        if (await people.FindByUserAsync(user.UserId, ct) is { } person)
        {
            await AddPersonAsync(file, person, ct);
        }

        return JsonSerializer.SerializeToUtf8Bytes(file, Readable);
    }

    private async Task AddPersonAsync(JsonObject file, Person person, CancellationToken ct)
    {
        var me = person.Id;
        var data = await personalData.LoadAsync(me, ct);
        var clubsById = (await clubs.ListAsync(
        [
            .. data.Clubs.Select(c => c.Id).Concat(data.Championships.Select(c => c.ClubId))
                .Concat(data.Friendlies.SelectMany(f => new[] { f.ClubId, f.OpponentClubId }.OfType<Guid>()))
                .Concat(data.Topics.Select(t => t.ClubId)).Concat(data.Ledger.Select(e => e.ClubId)).Concat(data.Splits.Select(s => s.ClubId))
                .Concat(data.Wagers.Select(w => w.ClubId)).Concat(data.Records.Select(r => r.ClubId))
                .Concat(data.SkillVotesGiven.Concat(data.SkillVotesReceived).Select(v => v.ClubId)).Distinct(),
        ], ct)).ToDictionary(c => c.Id);
        var championships = data.Championships.ToDictionary(c => c.Id);
        var days = data.GameDays.ToDictionary(d => d.Id);
        var names = (await people.ByIdAsync(
            data.SkillVotesGiven.Select(v => v.TargetId)
                .Concat(data.Wagers.Select(w => w.PickedPersonId).OfType<Guid>())
                .Concat(data.Ballots.SelectMany(b => days[b.GameDayId].Entries).Select(e => e.PersonId).OfType<Guid>()), ct))
            .ToDictionary(p => p.Key, p => p.Value.DisplayName);

        string Club(Guid id) => clubsById[id].Name;
        string Championship(Guid id) => championships[id].Name;
        string Skill(Guid clubId, Guid skillId) => clubsById[clubId].Skills.FirstOrDefault(s => s.Id == skillId)?.Name ?? "Habilidade excluída";
        string? Player(GameDay day, Guid? entryId) =>
            entryId is not { } id ? null : day.GetEntry(id).PersonId is { } personId ? names[personId] : "Goleiro de aluguel";

        file["cadastro"] = new JsonObject
        {
            ["nome"] = person.FirstName,
            ["sobrenome"] = person.LastName,
            ["apelido"] = person.Nickname,
            ["nascimento"] = person.BirthDate is { } birth ? Day(birth) : null,
            ["pesoKg"] = person.WeightKg,
            ["alturaCm"] = person.HeightCm,
            ["pePreferido"] = Label(person.PreferredFoot),
            ["maoPreferida"] = Label(person.PreferredHand),
            ["modalidades"] = List(person.Modalities, m => Label(m)),
            ["posicoes"] = List(person.Positions, Position),
            ["foto"] = person.PhotoPath is { } photo ? images.UrlOf(photo) : null,
        };
        file["avisosNoCelular"] = new JsonObject
        {
            ["desligados"] = List(person.MutedNotifications, k => Label(k)),
            ["aparelhos"] = List(data.Devices, d => d.Endpoint),
        };
        file["clubes"] = List(data.Clubs.OrderBy(c => c.Name), c => ClubOf(c, me));
        file["jogos"] = List(data.GameDays.OrderBy(d => d.Date), d => GameOf(d, d.FindByPerson(me)!, championships[d.ChampionshipId], Club));
        file["votosQueDeiNosJogos"] = List(data.Ballots.OrderBy(b => days[b.GameDayId].Date), b => new JsonObject
        {
            ["campeonato"] = Championship(days[b.GameDayId].ChampionshipId),
            ["data"] = Day(days[b.GameDayId].Date),
            ["craque"] = Player(days[b.GameDayId], b.BestEntryId),
            ["pereba"] = Player(days[b.GameDayId], b.WorstEntryId),
            ["estrelas"] = List(b.Scores, s => new JsonObject { ["jogador"] = Player(days[b.GameDayId], s.EntryId), ["nota"] = s.Score }),
        });
        file["amistosos"] = List(data.Friendlies.OrderBy(f => f.PlaysAt), f =>
        {
            var entry = f.FindEntry(me)!;
            return new JsonObject
            {
                ["data"] = Moment(f.PlaysAt),
                ["clube"] = Club(entry.ClubId),
                ["adversario"] = f.OpponentClubId is { } opponent ? Club(entry.ClubId == f.ClubId ? opponent : f.ClubId) : f.OpponentName,
                ["situacao"] = Label(f.Status),
                ["resposta"] = entry.IsGoing ? "Vou" : "Não vou",
            };
        });
        file["campeonatosComTabela"] = List(data.Tournaments.OrderBy(t => t.StartsOn), t => TournamentOf(t, me));
        file["resenha"] = new JsonObject
        {
            ["topicos"] = List(data.Topics.Where(t => t.AuthorId == me).OrderBy(t => t.CreatedAt), t => new JsonObject
            {
                ["clube"] = Club(t.ClubId),
                ["data"] = Moment(t.CreatedAt),
                ["titulo"] = t.Title,
                ["texto"] = t.Body,
                ["opcoesDaEnquete"] = List(t.Options.OrderBy(o => o.Order), o => o.Text),
            }),
            ["comentarios"] = List(data.Topics.SelectMany(t => t.Comments.Where(c => c.AuthorId == me).Select(c => (Topic: t, Comment: c))).OrderBy(x => x.Comment.CreatedAt), x => new JsonObject
            {
                ["clube"] = Club(x.Topic.ClubId),
                ["topico"] = x.Topic.Title,
                ["data"] = Moment(x.Comment.CreatedAt),
                ["texto"] = x.Comment.Text,
            }),
            ["votosEmEnquetes"] = List(data.Topics.SelectMany(t => t.Votes.Where(v => v.PersonId == me).Select(v => (Topic: t, v.OptionId))), x => new JsonObject
            {
                ["topico"] = x.Topic.Title,
                ["opcao"] = x.Topic.Options.First(o => o.Id == x.OptionId).Text,
            }),
            ["curtidasEm"] = List(data.Topics.Where(t => t.Likes.Any(l => l.PersonId == me)), t => t.Title),
        };
        file["denunciasDeFotosQueFiz"] = List(data.ImageReportsMade.OrderBy(r => r.CreatedAt), r => new JsonObject
        {
            ["data"] = Moment(r.CreatedAt),
            ["imagem"] = r.ClubId is null ? "Foto de uma pessoa" : "Escudo de um clube",
            ["motivo"] = Label(r.Reason),
        });
        file["palpites"] = List(data.Wagers.OrderBy(w => w.Id), w => new JsonObject
        {
            ["clube"] = Club(w.ClubId),
            ["palpite"] = w.Outcome is { } outcome ? $"Amistoso: {Label(outcome)}" : $"Campeão da temporada: {names[w.PickedPersonId!.Value]}",
            ["pontos"] = w.Amount,
        });
        file["recordes"] = List(data.Records.SelectMany(r => r.Marks.Where(m => m.PersonId == me).Select(m => (Record: r, Mark: m))), x => new JsonObject
        {
            ["clube"] = Club(x.Record.ClubId),
            ["recorde"] = x.Record.Title,
            ["valor"] = x.Mark.Value,
            ["data"] = x.Mark.Date is { } date ? Day(date) : null,
        });
        file["pagamentos"] = new JsonObject
        {
            ["lancamentos"] = List(data.Ledger.OrderBy(e => e.Date), e => new JsonObject
            {
                ["clube"] = Club(e.ClubId),
                ["data"] = Day(e.Date),
                ["tipo"] = Label(e.Kind),
                ["valor"] = e.Amount,
                ["anotacao"] = e.Note,
            }),
            ["rateios"] = List(data.Splits.OrderBy(s => s.Date), s =>
            {
                var share = s.Shares.First(x => x.PersonId == me);
                return new JsonObject
                {
                    ["clube"] = Club(s.ClubId),
                    ["data"] = Day(s.Date),
                    ["motivo"] = s.Title,
                    ["valor"] = share.Amount,
                    ["pago"] = share.IsPaid,
                };
            }),
        };
        file["habilidades"] = new JsonObject
        {
            ["minhasMedias"] = List(data.SkillVotesReceived.GroupBy(v => (v.ClubId, v.SkillId)), g => new JsonObject
            {
                ["clube"] = Club(g.Key.ClubId),
                ["habilidade"] = Skill(g.Key.ClubId, g.Key.SkillId),
                ["media"] = Math.Round((decimal)g.Average(v => v.Score), 1, MidpointRounding.AwayFromZero),
                ["votos"] = g.Count(),
            }),
            ["notasQueDei"] = List(data.SkillVotesGiven, v => new JsonObject
            {
                ["clube"] = Club(v.ClubId),
                ["jogador"] = names[v.TargetId],
                ["habilidade"] = Skill(v.ClubId, v.SkillId),
                ["nota"] = v.Score,
            }),
        };
    }

    private static JsonObject ClubOf(Club club, Guid me)
    {
        if (club.FindMember(me) is { } member)
        {
            return new JsonObject
            {
                ["nome"] = club.Name,
                ["situacao"] = Label(member.Role),
                ["tipo"] = Label(member.Kind),
                ["posicoes"] = List(member.Positions, Position),
            };
        }

        return club.FormerMembers.FirstOrDefault(f => f.PersonId == me) is { } former
            ? new JsonObject
            {
                ["nome"] = club.Name,
                ["situacao"] = "Saiu do clube",
                ["tipo"] = Label(former.Kind),
                ["posicoes"] = List(former.Positions, Position),
            }
            : new JsonObject { ["nome"] = club.Name, ["situacao"] = club.IsInvited(me) ? "Recebeu convite" : "Pediu para entrar" };
    }

    private static JsonObject GameOf(GameDay day, GameEntry entry, Championship championship, Func<Guid, string> clubName) => new()
    {
        ["clube"] = clubName(championship.ClubId),
        ["campeonato"] = championship.Name,
        ["data"] = Day(day.Date),
        ["situacao"] = Label(day.Status),
        ["tipo"] = entry.Kind is { } kind ? Label(kind) : null,
        ["jogou"] = entry.IsPlaying,
        ["tirouONome"] = entry.IsOut,
        ["saldoDoMeuTime"] = day.Status == GameDayStatus.Finished && entry.Side is { } side ? day.DifferenceFor(side) : null,
        ["gols"] = entry.Goals,
        ["assistencias"] = entry.Assists,
        ["cartoesAmarelos"] = entry.YellowCards,
        ["cartoesVermelhos"] = entry.RedCards,
    };

    private static JsonObject TournamentOf(Tournament tournament, Guid me)
    {
        var player = tournament.Players.FirstOrDefault(p => p.PersonId == me);
        var entrant = tournament.FindByPerson(me);
        var stats = tournament.Stats.Where(s => s.PlayerId == player?.Id).ToList();
        return new JsonObject
        {
            ["nome"] = tournament.Name,
            ["inicio"] = Day(tournament.StartsOn),
            ["criei"] = tournament.CreatorId == me,
            ["organizo"] = tournament.IsOrganizer(me),
            ["inscricao"] = entrant is null ? null : Label(entrant.Status),
            ["equipe"] = player is null ? entrant?.Name : tournament.GetEntrant(player.EntrantId).Name,
            ["gols"] = stats.Sum(s => s.Goals),
            ["assistencias"] = stats.Sum(s => s.Assists),
            ["cartoesAmarelos"] = stats.Sum(s => s.YellowCards),
            ["cartoesVermelhos"] = stats.Sum(s => s.RedCards),
        };
    }

    private static JsonArray List<T>(IEnumerable<T> items, Func<T, JsonNode?> convert) => new([.. items.Select(convert)]);

    private static string Day(DateOnly date) => $"{date:dd/MM/yyyy}";

    private static string Moment(DateTimeOffset time) => $"{time.InBrasilia():dd/MM/yyyy HH:mm}";

    private static JsonNode Position(SportPosition position) => $"{Label(position.Modality)}: {Label(position.Position)}";

    private static string? Label(Laterality? value) => value switch
    {
        Laterality.Right => "Destro",
        Laterality.Left => "Canhoto",
        Laterality.Both => "Ambidestro",
        _ => null,
    };

    private static string Label(Modality value) => value switch
    {
        Modality.Football11 => "Futebol 11",
        Modality.Football7 => "Futebol 7",
        Modality.Futsal => "Futsal",
        Modality.Volleyball => "Vôlei",
        Modality.Basketball => "Basquete",
        _ => value.ToString(),
    };

    private static string Label(Position value) => value switch
    {
        Domain.Common.Position.Goalkeeper => "Goleiro",
        Domain.Common.Position.Fixo => "Fixo",
        Domain.Common.Position.RightAla => "Ala direito",
        Domain.Common.Position.LeftAla => "Ala esquerdo",
        Domain.Common.Position.Pivo => "Pivô",
        Domain.Common.Position.CenterBack => "Zagueiro",
        Domain.Common.Position.RightBack => "Lateral direito",
        Domain.Common.Position.LeftBack => "Lateral esquerdo",
        Domain.Common.Position.DefensiveMidfielder => "Volante",
        Domain.Common.Position.Midfielder => "Meio-campista",
        Domain.Common.Position.AttackingMidfielder => "Meia-atacante",
        Domain.Common.Position.RightMidfielder => "Meia direito",
        Domain.Common.Position.LeftMidfielder => "Meia esquerdo",
        Domain.Common.Position.RightWinger => "Ponta direita",
        Domain.Common.Position.LeftWinger => "Ponta esquerda",
        Domain.Common.Position.SecondStriker => "Segundo atacante",
        Domain.Common.Position.Forward => "Atacante",
        Domain.Common.Position.CenterForward => "Centroavante",
        Domain.Common.Position.Setter => "Levantador",
        Domain.Common.Position.OutsideHitter => "Ponteiro",
        Domain.Common.Position.Opposite => "Oposto",
        Domain.Common.Position.MiddleBlocker => "Central",
        Domain.Common.Position.Libero => "Líbero",
        Domain.Common.Position.PointGuard => "Armador",
        Domain.Common.Position.ShootingGuard => "Ala-armador",
        Domain.Common.Position.SmallForward => "Ala",
        Domain.Common.Position.PowerForward => "Ala-pivô",
        Domain.Common.Position.Center => "Pivô",
        _ => value.ToString(),
    };

    private static string Label(ImageReportReason value) => value switch
    {
        ImageReportReason.Nudity => "Nudez ou conteúdo sexual",
        ImageReportReason.Violence => "Violência",
        ImageReportReason.Offensive => "Ofensa ou preconceito",
        ImageReportReason.Impersonation => "Usa a foto de outra pessoa",
        _ => "Outro motivo",
    };

    private static string Label(NotificationKind value) => value switch
    {
        NotificationKind.GameListOpened => "Lista do jogo aberta",
        NotificationKind.ClubMembership => "Convites de clube",
        NotificationKind.VotingOpened => "Votação aberta",
        _ => value.ToString(),
    };

    private static string Label(ClubRole value) => value switch
    {
        ClubRole.President => "Presidente",
        ClubRole.VicePresident => "Vice-presidente",
        _ => "Membro",
    };

    private static string Label(PlayerKind value) => value switch
    {
        PlayerKind.Regular => "Mensalista",
        PlayerKind.FixedSubstitute => "Suplente fixo",
        _ => "Suplente esporádico",
    };

    private static string Label(GameDayStatus value) => value switch
    {
        GameDayStatus.ListOpen => "Lista aberta",
        GameDayStatus.Drafting => "Montando os times",
        GameDayStatus.WaitingPartnerChoice => "Dupla escolhendo o time",
        GameDayStatus.LineupReady => "Escalação pronta",
        GameDayStatus.Finished => "Encerrado",
        _ => "Cancelado",
    };

    private static string Label(FriendlyStatus value) => value switch
    {
        FriendlyStatus.Proposed => "Aguardando resposta",
        FriendlyStatus.Scheduled => "Marcado",
        FriendlyStatus.Declined => "Recusado",
        FriendlyStatus.Finished => "Encerrado",
        _ => "Cancelado",
    };

    private static string Label(EntrantStatus value) => value switch
    {
        EntrantStatus.Requested => "Pediu para entrar",
        EntrantStatus.Invited => "Recebeu convite",
        _ => "Inscrito",
    };

    private static string Label(LedgerKind value) => value switch
    {
        LedgerKind.Opening => "Saldo inicial",
        LedgerKind.Payment => "Pagamento",
        LedgerKind.Adjustment => "Acerto",
        _ => "Jogo avulso",
    };

    private static string Label(GameOutcome value) => value switch
    {
        GameOutcome.Win => "vitória",
        GameOutcome.Draw => "empate",
        _ => "derrota",
    };
}
