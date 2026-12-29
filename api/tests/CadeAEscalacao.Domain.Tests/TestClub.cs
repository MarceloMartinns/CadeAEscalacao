using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Tests;

/// <summary>Clube fictício com os membros que o teste precisa.</summary>
internal static class TestClub
{
    /// <summary>Clube com um presidente que é suplente e os mensalistas informados.</summary>
    public static Club WithRegulars(params Guid[] regulars)
    {
        var club = Club.Create(new("Clube de teste", "Teste", ["#111111"], "BR", null, [Modality.Futsal], IsPublic: true), Guid.NewGuid());
        foreach (var id in regulars)
        {
            club.AddMember(id);
        }

        club.SetRegulars(regulars);
        return club;
    }

    public static Guid Add(this Club club, PlayerKind kind)
    {
        var id = Guid.NewGuid();
        club.AddMember(id);
        club.UpdateMember(id, kind, [], null);
        return id;
    }
}
