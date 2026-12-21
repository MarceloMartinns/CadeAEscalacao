using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CadeAEscalacao.Api.Common;

/// <summary>Converte as exceções conhecidas em ProblemDetails, com mensagem pronta para a tela.</summary>
internal sealed class AppExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken cancellationToken)
    {
        (int Status, string Detail)? known = exception switch
        {
            DomainException => (StatusCodes.Status422UnprocessableEntity, exception.Message),
            NotFoundException => (StatusCodes.Status404NotFound, exception.Message),
            ForbiddenException => (StatusCodes.Status403Forbidden, exception.Message),
            BadHttpRequestException => (StatusCodes.Status400BadRequest, "Há campos ausentes ou com formato inválido."),
            // Inclui o caso de duas gravações simultâneas que violam um índice único.
            DbUpdateException => (StatusCodes.Status409Conflict, "Outra pessoa mudou estes dados agora. Recarregue e tente de novo."),
            _ => null,
        };
        if (known is not { } error)
        {
            return false;
        }

        http.Response.StatusCode = error.Status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails { Status = error.Status, Detail = error.Detail },
        });
    }
}
