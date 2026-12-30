using CadeAEscalacao.Application.Moderation;

namespace CadeAEscalacao.Api.Endpoints;

internal static class ImageReportEndpoints
{
    public static void MapImageReportEndpoints(this IEndpointRouteBuilder api)
    {
        var reports = api.MapGroup("/image-reports");
        reports.MapGet("/", (ImageReportService service, CancellationToken ct) => service.ListAsync(ct));
        reports.MapPost("/", (ImageReportRequest request, ImageReportService service, CancellationToken ct) => service.ReportAsync(request, ct));
        reports.MapPost("/{id:guid}/removal", (Guid id, ImageReportService service, CancellationToken ct) => service.RemoveImageAsync(id, ct));
        reports.MapPost("/{id:guid}/dismissal", (Guid id, ImageReportService service, CancellationToken ct) => service.KeepImageAsync(id, ct));
    }
}
