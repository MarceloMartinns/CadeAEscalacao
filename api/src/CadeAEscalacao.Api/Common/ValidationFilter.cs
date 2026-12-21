using FluentValidation;

namespace CadeAEscalacao.Api.Common;

/// <summary>Roda o validador do FluentValidation de cada argumento que tiver um.</summary>
internal sealed class ValidationFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        foreach (var argument in context.Arguments)
        {
            if (argument is null
                || context.HttpContext.RequestServices.GetService(typeof(IValidator<>).MakeGenericType(argument.GetType())) is not IValidator validator)
            {
                continue;
            }

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            if (!result.IsValid)
            {
                return TypedResults.ValidationProblem(
                    result.ToDictionary(), detail: string.Join(" ", result.Errors.Select(e => e.ErrorMessage).Distinct()));
            }
        }

        return await next(context);
    }
}
