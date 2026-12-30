using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Notifications;

namespace CadeAEscalacao.Domain.People;

/// <summary>Destro (<see cref="Right"/>), canhoto (<see cref="Left"/>) ou ambidestro (<see cref="Both"/>).</summary>
public enum Laterality
{
    Right,
    Left,
    Both,
}

/// <summary>Dados que a própria pessoa informa no cadastro.</summary>
/// <param name="Modalities">As modalidades que a pessoa quer jogar.</param>
/// <param name="Positions">Onde joga em cada uma delas. Opcional.</param>
public sealed record PersonProfile(
    string FirstName,
    string LastName,
    string? Nickname,
    decimal WeightKg,
    int HeightCm,
    DateOnly BirthDate,
    Laterality PreferredFoot,
    Laterality PreferredHand,
    IReadOnlyList<Modality> Modalities,
    IReadOnlyList<SportPosition> Positions);

/// <summary>
/// Quem joga. Pode existir sem conta: o presidente cria só com o apelido e, quando a pessoa
/// se cadastrar, une os dois registros.
/// </summary>
public sealed class Person : AggregateRoot
{
    /// <summary>Nome que fica nos jogos antigos de quem excluiu a conta.</summary>
    public const string RemovedName = "Jogador removido";

    private Person(string? nickname) => Nickname = nickname;

    /// <summary>Opcional para quem tem cadastro; obrigatório para quem joga sem conta.</summary>
    public string? Nickname { get; private set; }

    public string? FirstName { get; private set; }

    public string? LastName { get; private set; }

    /// <summary>Como a pessoa aparece nas listas: o apelido ou, sem ele, o nome completo.</summary>
    public string DisplayName => Nickname ?? $"{FirstName} {LastName}";

    public string? Email { get; private set; }

    public decimal? WeightKg { get; private set; }

    public int? HeightCm { get; private set; }

    public DateOnly? BirthDate { get; private set; }

    public Laterality? PreferredFoot { get; private set; }

    public Laterality? PreferredHand { get; private set; }

    /// <summary>Modalidades que a pessoa quer jogar. Vazia para quem joga sem cadastro.</summary>
    public List<Modality> Modalities { get; private set; } = [];

    /// <summary>Posições que a própria pessoa escolheu, em cada modalidade. Valem em todos os clubes.</summary>
    public List<SportPosition> Positions { get; private set; } = [];

    /// <summary>Conta de login. Nulo para quem joga sem cadastro.</summary>
    public Guid? UserId { get; private set; }

    /// <summary>Onde está a foto no armazenamento. Sem foto, é nulo.</summary>
    public string? PhotoPath { get; private set; }

    /// <summary>Avisos que a pessoa desligou. Começa com todos ligados.</summary>
    public List<NotificationKind> MutedNotifications { get; private set; } = [];

    public bool Wants(NotificationKind kind) => !MutedNotifications.Contains(kind);

    public void SetNotification(NotificationKind kind, bool enabled)
    {
        MutedNotifications.Remove(kind);
        if (!enabled)
        {
            MutedNotifications = [.. MutedNotifications, kind];
        }
    }

    public bool HasAccount => UserId is not null;

    /// <summary>Já preencheu o cadastro. Quem tem conta mas ainda não preencheu vai para a tela de completar.</summary>
    public bool HasProfile => FirstName is not null;

    public static Person CreateWithoutAccount(string nickname) => new(Guard.Text(nickname, "Apelido", 40));

    public static Person CreateWithAccount(Guid userId, string email, PersonProfile profile, DateOnly today)
    {
        var person = new Person(null) { UserId = userId, Email = email };
        person.UpdateProfile(profile, today);
        return person;
    }

    /// <summary>Troca ou tira a foto. Devolve a anterior, para a imagem dela ser apagada.</summary>
    public string? ChangePhoto(string? path)
    {
        var previous = PhotoPath;
        PhotoPath = path;
        return previous;
    }

    /// <summary>
    /// Apaga tudo que identifica a pessoa e desliga a conta dela. O registro fica, só com <see cref="RemovedName"/>, para os
    /// jogos antigos não mudarem. Devolve a foto, para a imagem ser apagada.
    /// </summary>
    public string? Erase()
    {
        Nickname = RemovedName;
        (FirstName, LastName, Email, UserId) = (null, null, null, null);
        (WeightKg, HeightCm, BirthDate, PreferredFoot, PreferredHand) = (null, null, null, null, null);
        (Modalities, Positions, MutedNotifications) = ([], [], []);
        return ChangePhoto(null);
    }

    /// <summary>Idade em anos completos, ou nulo sem cadastro.</summary>
    public int? AgeOn(DateOnly date) => BirthDate is { } birth ? date.Year - birth.Year - (date < birth.AddYears(date.Year - birth.Year) ? 1 : 0) : null;

    public void UpdateProfile(PersonProfile profile, DateOnly today)
    {
        Guard.Ensure(profile.WeightKg is >= 20 and <= 300, "Peso: use um valor de 20 a 300 kg.");
        Guard.InRange(profile.HeightCm, 80, 250, "Altura (cm)");
        Guard.Ensure(profile.BirthDate < today && profile.BirthDate > today.AddYears(-120), "Data de nascimento inválida.");
        Guard.Ensure(profile.Modalities.Count > 0, "Escolha pelo menos uma modalidade.");

        var positions = SportPosition.Validate(profile.Positions, profile.Modalities);

        FirstName = Guard.Text(profile.FirstName, "Nome");
        LastName = Guard.Text(profile.LastName, "Sobrenome");
        Nickname = string.IsNullOrWhiteSpace(profile.Nickname) ? null : Guard.Text(profile.Nickname, "Apelido", 40);
        WeightKg = profile.WeightKg;
        HeightCm = profile.HeightCm;
        BirthDate = profile.BirthDate;
        PreferredFoot = profile.PreferredFoot;
        PreferredHand = profile.PreferredHand;
        Modalities = [.. profile.Modalities.Distinct().Order()];
        Positions = positions;
    }
}
