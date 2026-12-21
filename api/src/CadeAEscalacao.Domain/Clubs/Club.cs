using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Clubs;

public enum ClubRole
{
    Member,
    VicePresident,
    President,
}

public sealed class ClubMember
{
    internal ClubMember(Guid personId, ClubRole role)
    {
        PersonId = personId;
        Role = role;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid PersonId { get; internal set; }

    public ClubRole Role { get; internal set; }
}

/// <summary>Aspecto avaliado por votação no clube (velocidade, passe, arremesso...).</summary>
public sealed class ClubSkill
{
    internal ClubSkill(string name) => Name = name;

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public string Name { get; private set; }
}

/// <summary>Pedido de alguém com conta para entrar no clube.</summary>
public sealed class JoinRequest
{
    internal JoinRequest(Guid personId) => PersonId = personId;

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid PersonId { get; internal set; }
}

/// <summary>
/// Clube: um presidente, vários vices e os membros. O presidente e os vices formam a diretoria.
/// Só o presidente mexe no poder: elege e remove vices e passa a presidência.
/// </summary>
public sealed class Club : AggregateRoot
{
    private static readonly string[] DefaultSkills = ["Velocidade", "Passe", "Finalização", "Força", "Marcação"];

    private readonly List<ClubMember> _members = [];
    private readonly List<ClubSkill> _skills = [];
    private readonly List<JoinRequest> _joinRequests = [];

    private Club(string name) => Name = name;

    public string Name { get; private set; }

    public IReadOnlyList<ClubMember> Members => _members;

    public IReadOnlyList<ClubSkill> Skills => _skills;

    public IReadOnlyList<JoinRequest> JoinRequests => _joinRequests;

    public Guid PresidentId => _members.Single(m => m.Role == ClubRole.President).PersonId;

    public static Club Create(string name, Guid presidentId)
    {
        var club = new Club(Guard.Text(name, "Nome do clube"));
        club._members.Add(new ClubMember(presidentId, ClubRole.President));
        club._skills.AddRange(DefaultSkills.Select(skill => new ClubSkill(skill)));
        return club;
    }

    public ClubRole? RoleOf(Guid personId) => Find(personId)?.Role;

    public bool IsMember(Guid personId) => Find(personId) is not null;

    public bool IsPresident(Guid personId) => RoleOf(personId) is ClubRole.President;

    public bool IsBoard(Guid personId) => RoleOf(personId) is ClubRole.President or ClubRole.VicePresident;

    public void Rename(string name) => Name = Guard.Text(name, "Nome do clube");

    public void AddMember(Guid personId)
    {
        Guard.Ensure(!IsMember(personId), "Esta pessoa já é membro do clube.");
        _members.Add(new ClubMember(personId, ClubRole.Member));
        _joinRequests.RemoveAll(r => r.PersonId == personId);
    }

    public void RemoveMember(Guid personId)
    {
        var member = Get(personId);
        Guard.Ensure(member.Role != ClubRole.President, "Passe a presidência antes de sair do clube.");
        _members.Remove(member);
    }

    public void ElectVicePresident(Guid personId)
    {
        var member = Get(personId);
        Guard.Ensure(member.Role == ClubRole.Member, "Esta pessoa já faz parte da diretoria.");
        member.Role = ClubRole.VicePresident;
    }

    public void DismissVicePresident(Guid personId)
    {
        var member = Get(personId);
        Guard.Ensure(member.Role == ClubRole.VicePresident, "Esta pessoa não é vice-presidente.");
        member.Role = ClubRole.Member;
    }

    /// <summary>Passa a presidência. Quem era presidente vira vice.</summary>
    public void TransferPresidency(Guid newPresidentId)
    {
        var successor = Get(newPresidentId);
        Guard.Ensure(successor.Role != ClubRole.President, "Esta pessoa já é presidente.");
        Get(PresidentId).Role = ClubRole.VicePresident;
        successor.Role = ClubRole.President;
    }

    public void RequestToJoin(Guid personId)
    {
        Guard.Ensure(!IsMember(personId), "Você já é membro deste clube.");
        Guard.Ensure(_joinRequests.All(r => r.PersonId != personId), "Seu pedido já está em análise.");
        _joinRequests.Add(new JoinRequest(personId));
    }

    public JoinRequest GetJoinRequest(Guid requestId) =>
        _joinRequests.Find(r => r.Id == requestId) ?? throw new DomainException("Pedido não encontrado.");

    public void ApproveJoinRequest(Guid requestId) => AddMember(GetJoinRequest(requestId).PersonId);

    public void RejectJoinRequest(Guid requestId) => _joinRequests.Remove(GetJoinRequest(requestId));

    public void AddSkill(string name)
    {
        var text = Guard.Text(name, "Habilidade", 40);
        Guard.Ensure(_skills.Count < 20, "Use no máximo 20 habilidades.");
        Guard.Ensure(
            _skills.All(s => !s.Name.Equals(text, StringComparison.CurrentCultureIgnoreCase)), "Esta habilidade já existe.");
        _skills.Add(new ClubSkill(text));
    }

    public void RemoveSkill(Guid skillId) => _skills.RemoveAll(s => s.Id == skillId);

    /// <summary>Troca o registro sem conta pelo da pessoa cadastrada, que assume o lugar dele.</summary>
    public void ReplacePerson(Guid fromId, Guid toId)
    {
        var member = Get(fromId);
        Guard.Ensure(!IsMember(toId), "Esta pessoa já é membro do clube; não é possível unir os dois registros.");
        member.PersonId = toId;
        _joinRequests.RemoveAll(r => r.PersonId == toId);
    }

    private ClubMember? Find(Guid personId) => _members.Find(m => m.PersonId == personId);

    private ClubMember Get(Guid personId) =>
        Find(personId) ?? throw new DomainException("Esta pessoa não é membro do clube.");
}
