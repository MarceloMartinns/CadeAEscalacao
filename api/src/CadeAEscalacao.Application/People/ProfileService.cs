using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.Moderation;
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
    IReadOnlyList<Modality> Modalities,
    IReadOnlyList<SportPosition> Positions)
{
    public PersonProfile ToDomain() =>
        new(FirstName, LastName, Nickname, WeightKg, HeightCm, BirthDate, PreferredFoot, PreferredHand, Modalities, Positions);
}

/// <summary>Dados da própria pessoa. <see cref="Profile"/> é nulo enquanto o cadastro não está completo.</summary>
public sealed record MeResponse(string Email, Guid? PersonId, string? PhotoUrl, ProfileRequest? Profile);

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
        RuleFor(r => r.Positions).NotNull();
    }
}

public sealed class ProfileService(ICurrentUser user, IPersonRepository people, IImageReportRepository imageReports, IImageStorage images, IUnitOfWork unitOfWork, TimeProvider clock)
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

    public async Task SetPhotoAsync(Stream stream, CancellationToken ct)
    {
        var person = await GetPersonAsync(ct);
        var image = await UploadedImage.ReadAsync(stream, ct);
        var path = $"users/{user.UserId}/{Guid.NewGuid():N}.{image.Extension}";
        await images.SaveAsync(path, image, ct);
        await ReplacePhotoAsync(person, path, ct);
    }

    public async Task RemovePhotoAsync(CancellationToken ct) => await ReplacePhotoAsync(await GetPersonAsync(ct), null, ct);

    private async Task<Person> GetPersonAsync(CancellationToken ct) =>
        await people.FindByUserAsync(user.UserId, ct) ?? throw new ForbiddenException("Complete seu cadastro para continuar.");

    /// <summary>Grava e só depois apaga a foto anterior: se a gravação falhar, a pessoa continua com ela.</summary>
    private async Task ReplacePhotoAsync(Person person, string? path, CancellationToken ct)
    {
        var previous = person.ChangePhoto(path);
        await imageReports.RemoveOfImageAsync(previous, ct);
        await unitOfWork.SaveAsync(ct);
        if (previous is not null)
        {
            await images.DeleteAsync(previous, ct);
        }
    }

    private MeResponse ToResponse(Person? person) => new(user.Email, person?.Id, person?.PhotoPath is { } path ? images.UrlOf(path) : null, person is not { HasProfile: true } ? null : new ProfileRequest(
        person.FirstName!, person.LastName!, person.Nickname, person.WeightKg!.Value, person.HeightCm!.Value,
        person.BirthDate!.Value, person.PreferredFoot!.Value, person.PreferredHand!.Value, person.Modalities, person.Positions));
}
