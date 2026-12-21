using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.People;
using FluentValidation;

namespace CadeAEscalacao.Application.People;

public sealed record ProfileRequest(
    string FirstName,
    string LastName,
    string? Nickname,
    decimal WeightKg,
    int HeightCm,
    DateOnly BirthDate,
    Laterality PreferredFoot,
    Laterality PreferredHand,
    IReadOnlyList<Modality> Modalities)
{
    public PersonProfile ToDomain() =>
        new(FirstName, LastName, Nickname, WeightKg, HeightCm, BirthDate, PreferredFoot, PreferredHand, Modalities);
}

/// <summary>Dados da própria pessoa. <see cref="Profile"/> é nulo enquanto o cadastro não está completo.</summary>
public sealed record MeResponse(string Email, Guid? PersonId, ProfileRequest? Profile);

public sealed class ProfileRequestValidator : AbstractValidator<ProfileRequest>
{
    public ProfileRequestValidator()
    {
        RuleFor(r => r.FirstName).NotEmpty().WithMessage("Informe o nome.").MaximumLength(80);
        RuleFor(r => r.LastName).NotEmpty().WithMessage("Informe o sobrenome.").MaximumLength(80);
        RuleFor(r => r.Nickname).MaximumLength(40);
        RuleFor(r => r.WeightKg).InclusiveBetween(20, 300).WithMessage("Peso: use um valor de 20 a 300 kg.");
        RuleFor(r => r.HeightCm).InclusiveBetween(80, 250).WithMessage("Altura: use um valor de 80 a 250 cm.");
        RuleFor(r => r.PreferredFoot).IsInEnum();
        RuleFor(r => r.PreferredHand).IsInEnum();
        RuleFor(r => r.Modalities).NotEmpty().WithMessage("Escolha pelo menos uma modalidade.");
        RuleForEach(r => r.Modalities).IsInEnum();
    }
}

public sealed class ProfileService(ICurrentUser user, IPersonRepository people, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<MeResponse> GetAsync(CancellationToken ct) => ToResponse(await people.FindByUserAsync(user.UserId, ct));

    /// <summary>Completa o cadastro na primeira vez; depois, atualiza.</summary>
    public async Task<MeResponse> SaveAsync(ProfileRequest request, CancellationToken ct)
    {
        var today = clock.Today();
        var person = await people.FindByUserAsync(user.UserId, ct);
        if (person is null)
        {
            person = Person.CreateWithAccount(user.UserId, user.Email, request.ToDomain(), today);
            people.Add(person);
        }
        else
        {
            person.UpdateProfile(request.ToDomain(), today);
        }

        await unitOfWork.SaveAsync(ct);
        return ToResponse(person);
    }

    private MeResponse ToResponse(Person? person) => new(user.Email, person?.Id, person is null ? null : new ProfileRequest(
        person.FirstName!, person.LastName!, person.Nickname, person.WeightKg!.Value, person.HeightCm!.Value,
        person.BirthDate!.Value, person.PreferredFoot!.Value, person.PreferredHand!.Value, person.Modalities));
}
