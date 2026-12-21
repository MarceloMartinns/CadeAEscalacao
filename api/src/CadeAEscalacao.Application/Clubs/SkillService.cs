using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Clubs;

namespace CadeAEscalacao.Application.Clubs;

/// <param name="Average">Média dos votos, ou nulo se ninguém votou.</param>
/// <param name="MyScore">A nota que eu dei. As notas dos outros nunca saem da API.</param>
public sealed record SkillAverage(Guid SkillId, decimal? Average, int Votes, int? MyScore);

public sealed record PersonSkills(PersonDto Person, IReadOnlyList<SkillAverage> Skills);

public sealed record SkillScore(Guid SkillId, int Score);

public sealed class SkillService(
    ClubAccess access, IPersonRepository people, IImageStorage images, ISkillVoteRepository votes, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<PersonSkills>> ListAsync(Guid clubId, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ct);
        var names = await people.NamesAsync(club.Members.Select(m => m.PersonId), images, ct);
        var byTarget = (await votes.ListByClubAsync(clubId, ct)).ToLookup(v => (v.TargetId, v.SkillId));

        return
        [
            .. names.Values.OrderBy(p => p.Name).Select(person => new PersonSkills(person,
            [
                .. club.Skills.Select(skill =>
                {
                    var received = byTarget[(person.Id, skill.Id)].ToList();
                    return new SkillAverage(
                        skill.Id,
                        received.Count == 0 ? null : Math.Round((decimal)received.Average(v => v.Score), 1, MidpointRounding.AwayFromZero),
                        received.Count,
                        received.Find(v => v.VoterId == me)?.Score);
                }),
            ])),
        ];
    }

    public async Task VoteAsync(Guid clubId, Guid targetId, IReadOnlyList<SkillScore> scores, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ct);
        var mine = (await votes.ListByClubAsync(clubId, ct)).Where(v => v.VoterId == me && v.TargetId == targetId).ToList();
        foreach (var score in scores.DistinctBy(s => s.SkillId))
        {
            if (mine.Find(v => v.SkillId == score.SkillId) is { } existing)
            {
                existing.Change(score.Score);
            }
            else
            {
                votes.Add(SkillVote.Cast(club, score.SkillId, me, targetId, score.Score));
            }
        }

        await unitOfWork.SaveAsync(ct);
    }
}
