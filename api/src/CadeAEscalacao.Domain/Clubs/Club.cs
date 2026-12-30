using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.People;

namespace CadeAEscalacao.Domain.Clubs;

public enum ClubRole
{
    Member,
    VicePresident,
    President,
}

/// <summary>Seções que a diretoria pode desligar.</summary>
public enum ClubSection
{
    /// <summary>Resenha: tópicos e enquetes.</summary>
    Forum,
    Bets,
    Records,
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

    /// <summary>Vale em todos os campeonatos individuais do clube.</summary>
    public PlayerKind Kind { get; internal set; } = PlayerKind.OccasionalSubstitute;

    /// <summary>Marcadas pela diretoria. As que a própria pessoa escolhe no cadastro vêm antes: veja <see cref="PositionsOf"/>.</summary>
    public List<SportPosition> Positions { get; internal set; } = [];

    /// <summary>Onde a pessoa joga em cada modalidade: o que ela escolheu ou, sem escolha naquela modalidade, o que a diretoria marcou.</summary>
    public IReadOnlyList<SportPosition> PositionsOf(Person person, IEnumerable<Modality> modalities) =>
    [
        .. modalities.SelectMany(modality =>
        {
            var own = person.Positions.Where(p => p.Modality == modality).ToList();
            return own.Count > 0 ? own : Positions.Where(p => p.Modality == modality);
        }),
    ];

    /// <summary>Nota de 1 a 5 dada pela diretoria. Só ela vê.</summary>
    public int? Rating { get; internal set; }
}

/// <summary>Quem saiu do clube. Guarda tipo, posições e nota para a pessoa voltar como estava, caso tenha saído sem querer.</summary>
public sealed class FormerMember
{
    internal FormerMember(Guid personId, PlayerKind kind)
    {
        PersonId = personId;
        Kind = kind;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid PersonId { get; private init; }

    public PlayerKind Kind { get; private init; }

    public List<SportPosition> Positions { get; internal init; } = [];

    public int? Rating { get; internal init; }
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

/// <summary>Convite da diretoria para alguém com conta entrar no clube. A pessoa aceita ou recusa.</summary>
public sealed class MemberInvitation
{
    internal MemberInvitation(Guid personId) => PersonId = personId;

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid PersonId { get; private init; }
}

/// <summary>Dados que a diretoria informa sobre o clube.</summary>
/// <param name="Colors">De uma a três cores (#RRGGBB). A primeira é a principal: ela pinta as telas do clube.</param>
/// <param name="Country">País no código ISO de duas letras (BR).</param>
/// <param name="Region">Estado ou região, opcional.</param>
/// <param name="Modalities">O que o clube joga. Campeonatos e equipes novos usam só estas.</param>
/// <param name="IsPublic">O clube público aparece na busca; o privado, só para os membros dele.</param>
public sealed record ClubProfile(
    string Name,
    string Nickname,
    IReadOnlyList<string> Colors,
    string Country,
    string? Region,
    IReadOnlyList<Modality> Modalities,
    bool IsPublic);

/// <summary>Como pagar e falar com o clube. Só os membros recebem estes dados.</summary>
/// <param name="PixKey">Chave Pix dos pagamentos. Todos os membros veem.</param>
/// <param name="Contact">Telefone, e-mail ou outro contato, em texto livre.</param>
/// <param name="IsContactHidden">O contato fica só para a diretoria.</param>
public sealed record ClubContact(string? PixKey, string? Contact, bool IsContactHidden);

/// <summary>
/// Clube: um presidente, vários vices e os membros. O presidente e os vices formam a diretoria.
/// Só o presidente mexe no poder: elege e remove vices e passa a presidência.
/// </summary>
public sealed class Club : AggregateRoot
{
    private static readonly string[] DefaultSkills = ["Velocidade", "Passe", "Finalização", "Força", "Marcação"];

    private readonly List<ClubMember> _members = [];
    private readonly List<FormerMember> _formerMembers = [];
    private readonly List<ClubSkill> _skills = [];
    private readonly List<JoinRequest> _joinRequests = [];
    private readonly List<MemberInvitation> _invitations = [];

    private Club()
    {
    }

    public string Name { get; private set; } = "";

    /// <summary>Nome curto, usado onde há pouco espaço.</summary>
    public string Nickname { get; private set; } = "";

    public List<string> Colors { get; private set; } = [];

    public string Country { get; private set; } = "";

    public string? Region { get; private set; }

    public List<Modality> Modalities { get; private set; } = [];

    public bool IsPublic { get; private set; }

    public string? PixKey { get; private set; }

    public string? Contact { get; private set; }

    public bool IsContactHidden { get; private set; }

    /// <summary>Seções desligadas pela diretoria. O conteúdo delas continua guardado.</summary>
    public List<ClubSection> HiddenSections { get; private set; } = [];

    /// <summary>Onde está a imagem do escudo no armazenamento. Sem escudo, é nulo.</summary>
    public string? CrestPath { get; private set; }

    public IReadOnlyList<ClubMember> Members => _members;

    public IReadOnlyList<FormerMember> FormerMembers => _formerMembers;

    public IReadOnlyList<ClubSkill> Skills => _skills;

    public IReadOnlyList<JoinRequest> JoinRequests => _joinRequests;

    public IReadOnlyList<MemberInvitation> Invitations => _invitations;

    public Guid PresidentId => _members.Single(m => m.Role == ClubRole.President).PersonId;

    public static Club Create(ClubProfile profile, Guid presidentId)
    {
        var club = new Club();
        club.UpdateProfile(profile);
        club._members.Add(new ClubMember(presidentId, ClubRole.President));
        club._skills.AddRange(DefaultSkills.Select(skill => new ClubSkill(skill)));
        return club;
    }

    public ClubMember? FindMember(Guid personId) => _members.Find(m => m.PersonId == personId);

    public ClubMember GetMember(Guid personId) =>
        FindMember(personId) ?? throw new DomainException("Esta pessoa não é membro do clube.");

    public ClubRole? RoleOf(Guid personId) => FindMember(personId)?.Role;

    public bool IsMember(Guid personId) => FindMember(personId) is not null;

    public bool IsPresident(Guid personId) => RoleOf(personId) is ClubRole.President;

    public bool IsBoard(Guid personId) => RoleOf(personId) is ClubRole.President or ClubRole.VicePresident;

    public void UpdateProfile(ClubProfile profile)
    {
        Guard.Ensure(profile.Colors.Count is >= 1 and <= 3, "Escolha de uma a três cores.");
        Guard.Ensure(profile.Country is { Length: 2 } country && country.All(char.IsAsciiLetterUpper), "País inválido.");
        Guard.Ensure(profile.Modalities.Count > 0, "Escolha pelo menos uma modalidade.");

        Name = Guard.Text(profile.Name, "Nome do clube");
        Nickname = Guard.Text(profile.Nickname, "Apelido do clube", 40);
        Colors = [.. profile.Colors.Select(Guard.Color).Distinct()];
        Country = profile.Country;
        Region = string.IsNullOrWhiteSpace(profile.Region) ? null : Guard.Text(profile.Region, "Estado ou região");
        Modalities = [.. profile.Modalities.Distinct().Order()];
        IsPublic = profile.IsPublic;
        // Posição de uma modalidade que o clube deixou de jogar não vale mais.
        foreach (var member in _members.Where(m => m.Positions.Exists(p => !Modalities.Contains(p.Modality))))
        {
            member.Positions = PlayedHere(member.Positions);
        }
    }

    private List<SportPosition> PlayedHere(IEnumerable<SportPosition> positions) => [.. positions.Where(p => Modalities.Contains(p.Modality))];

    public void SetSection(ClubSection section, bool enabled)
    {
        Guard.Ensure(Enum.IsDefined(section), "Seção desconhecida.");
        List<ClubSection> others = [.. HiddenSections.Where(s => s != section)];
        HiddenSections = enabled ? others : [.. others, section];
    }

    public bool HasSection(ClubSection section) => !HiddenSections.Contains(section);

    public void UpdateContact(ClubContact contact)
    {
        PixKey = string.IsNullOrWhiteSpace(contact.PixKey) ? null : Guard.Text(contact.PixKey, "Chave Pix", 140);
        Contact = string.IsNullOrWhiteSpace(contact.Contact) ? null : Guard.Text(contact.Contact, "Contato", 140);
        IsContactHidden = contact.IsContactHidden;
    }

    /// <summary>Contato que a pessoa pode ver: o escondido vai só para a diretoria.</summary>
    public ClubContact ContactFor(Guid personId) => IsContactHidden && !IsBoard(personId)
        ? new ClubContact(PixKey, null, false)
        : new ClubContact(PixKey, Contact, IsContactHidden);

    /// <summary>Troca ou tira o escudo. Devolve o anterior, para a imagem dele ser apagada.</summary>
    public string? ChangeCrest(string? path)
    {
        var previous = CrestPath;
        CrestPath = path;
        return previous;
    }

    public void EnsurePlays(Modality modality) =>
        Guard.Ensure(Modalities.Contains(modality), "O clube não joga esta modalidade. Inclua-a nos dados do clube.");

    /// <summary>Quem é novo entra como suplente esporádico; quem já tinha saído volta com o tipo, as posições e a nota de antes.</summary>
    public void AddMember(Guid personId)
    {
        Guard.Ensure(!IsMember(personId), "Esta pessoa já é membro do clube.");
        var member = new ClubMember(personId, ClubRole.Member);
        if (_formerMembers.Find(f => f.PersonId == personId) is { } former)
        {
            (member.Kind, member.Positions, member.Rating) = (former.Kind, PlayedHere(former.Positions), former.Rating);
            _formerMembers.Remove(former);
        }

        _members.Add(member);
        _joinRequests.RemoveAll(r => r.PersonId == personId);
        _invitations.RemoveAll(i => i.PersonId == personId);
    }

    /// <param name="positions">Nulo mantém as que estão: quem tem conta escolhe as próprias no cadastro.</param>
    public void UpdateMember(Guid personId, PlayerKind kind, IReadOnlyList<SportPosition>? positions, int? rating)
    {
        var member = GetMember(personId);
        Guard.Ensure(Enum.IsDefined(kind), "Tipo de jogador inválido.");
        var chosen = positions is null ? member.Positions : SportPosition.Validate(positions, Modalities);
        if (rating is { } value)
        {
            Guard.InRange(value, 1, 5, "Nota");
        }

        (member.Kind, member.Positions, member.Rating) = (kind, chosen, rating);
    }

    /// <summary>Define todos os mensalistas de uma vez. Quem deixa de ser vira suplente esporádico; os outros suplentes ficam como estão.</summary>
    public void SetRegulars(IReadOnlyCollection<Guid> personIds)
    {
        foreach (var id in personIds)
        {
            GetMember(id);
        }

        foreach (var member in _members.Where(m => personIds.Contains(m.PersonId) != (m.Kind == PlayerKind.Regular)))
        {
            member.Kind = member.Kind == PlayerKind.Regular ? PlayerKind.OccasionalSubstitute : PlayerKind.Regular;
        }
    }

    public void RemoveMember(Guid personId)
    {
        var member = GetMember(personId);
        Guard.Ensure(member.Role != ClubRole.President, "Passe a presidência antes de sair do clube.");
        _members.Remove(member);
        _formerMembers.Add(new FormerMember(personId, member.Kind) { Positions = [.. member.Positions], Rating = member.Rating });
    }

    /// <summary>
    /// Se a pessoa é a presidente e há mais alguém com conta no clube: ela precisa passar a presidência antes de excluir a conta.
    /// </summary>
    public bool NeedsSuccessorOf(Guid personId, IReadOnlySet<Guid> accountIds) =>
        PresidentId == personId && _members.Exists(m => m.PersonId != personId && accountIds.Contains(m.PersonId));

    /// <summary>
    /// Tira do clube quem excluiu a conta, sem guardar os dados dela para uma volta. O presidente que era a única pessoa com conta
    /// continua no lugar, porque todo clube tem um; o clube fica fechado e sem contato.
    /// </summary>
    public void Forget(Guid personId)
    {
        _joinRequests.RemoveAll(r => r.PersonId == personId);
        _invitations.RemoveAll(i => i.PersonId == personId);
        _formerMembers.RemoveAll(f => f.PersonId == personId);
        if (FindMember(personId) is not { } member)
        {
            return;
        }

        if (member.Role != ClubRole.President)
        {
            _members.Remove(member);
            return;
        }

        _joinRequests.Clear();
        _invitations.Clear();
        (IsPublic, PixKey, Contact) = (false, null, null);
        (member.Positions, member.Rating) = ([], null);
    }

    public void ElectVicePresident(Guid personId)
    {
        var member = GetMember(personId);
        Guard.Ensure(member.Role == ClubRole.Member, "Esta pessoa já faz parte da diretoria.");
        member.Role = ClubRole.VicePresident;
    }

    public void DismissVicePresident(Guid personId)
    {
        var member = GetMember(personId);
        Guard.Ensure(member.Role == ClubRole.VicePresident, "Esta pessoa não é vice-presidente.");
        member.Role = ClubRole.Member;
    }

    /// <summary>Define todos os vices de uma vez: quem está na lista vira vice, e os outros deixam de ser.</summary>
    public void SetVicePresidents(IReadOnlyCollection<Guid> personIds)
    {
        Guard.Ensure(personIds.All(id => GetMember(id).Role != ClubRole.President), "O presidente não pode ser vice ao mesmo tempo.");
        foreach (var member in _members.Where(m => m.Role != ClubRole.President))
        {
            member.Role = personIds.Contains(member.PersonId) ? ClubRole.VicePresident : ClubRole.Member;
        }
    }

    /// <summary>Passa a presidência. Quem era presidente vira vice.</summary>
    public void TransferPresidency(Guid newPresidentId)
    {
        var successor = GetMember(newPresidentId);
        Guard.Ensure(successor.Role != ClubRole.President, "Esta pessoa já é presidente.");
        GetMember(PresidentId).Role = ClubRole.VicePresident;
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

    public bool IsInvited(Guid personId) => _invitations.Exists(i => i.PersonId == personId);

    /// <summary>Convida a pessoa. Se ela já tinha pedido para entrar, entra na hora e devolve verdadeiro.</summary>
    public bool Invite(Guid personId)
    {
        Guard.Ensure(!IsMember(personId), "Esta pessoa já é membro do clube.");
        if (_joinRequests.Exists(r => r.PersonId == personId))
        {
            AddMember(personId);
            return true;
        }

        Guard.Ensure(!IsInvited(personId), "Esta pessoa já foi convidada.");
        _invitations.Add(new MemberInvitation(personId));
        return false;
    }

    public void AcceptInvitation(Guid personId)
    {
        Guard.Ensure(IsInvited(personId), "Convite não encontrado.");
        AddMember(personId);
    }

    public void DeclineInvitation(Guid personId) =>
        Guard.Ensure(_invitations.RemoveAll(i => i.PersonId == personId) > 0, "Convite não encontrado.");

    /// <summary>A diretoria desiste do convite.</summary>
    public void CancelInvitation(Guid invitationId) =>
        Guard.Ensure(_invitations.RemoveAll(i => i.Id == invitationId) > 0, "Convite não encontrado.");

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
        var member = GetMember(fromId);
        Guard.Ensure(!IsMember(toId), "Esta pessoa já é membro do clube; não é possível unir os dois registros.");
        member.PersonId = toId;
        // Vale o que o registro sem conta tem hoje, e não o de quando a pessoa cadastrada saiu.
        _formerMembers.RemoveAll(f => f.PersonId == toId);
        _joinRequests.RemoveAll(r => r.PersonId == toId);
        _invitations.RemoveAll(i => i.PersonId == toId);
    }
}
