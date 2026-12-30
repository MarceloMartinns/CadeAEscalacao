using System.Net;
using System.Net.Http.Json;
using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.Home;
using CadeAEscalacao.Application.Moderation;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Moderation;

namespace CadeAEscalacao.Api.Tests;

/// <summary>Denúncia de fotos e escudos: quem denuncia, quem analisa e o que acontece com a imagem.</summary>
public sealed class ImageReportTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Photo_OfAMember_IsReviewedByTheBoard()
    {
        var (ana, bia, caio, _, biaId) = await SetupAsync();
        await PutPhotoAsync(bia);
        await ReportAsync(caio, biaId, null, ImageReportReason.Nudity);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await ReportStatusAsync(caio, biaId, null));
        await ReportAsync(ana, biaId, null, ImageReportReason.Offensive);

        var image = Assert.Single(await ListAsync(ana));
        Assert.Equal(("Bia", false, 2), (image.Name, image.IsCrest, image.Reports));
        Assert.Equal([ImageReportReason.Nudity, ImageReportReason.Offensive], image.Reasons);
        Assert.Contains((await ana.GetAsync<HomeResponse>("/api/home")).Alerts, a => a.Kind == "ImageReport" && a.Text.StartsWith("1 imagem", StringComparison.Ordinal));

        // A denunciada não vê a denúncia nem decide sobre ela; quem denunciou também não.
        foreach (var other in new[] { bia, caio })
        {
            Assert.Empty(await ListAsync(other));
            Assert.Empty((await other.GetAsync<HomeResponse>("/api/home")).Alerts);
            Assert.Equal(HttpStatusCode.Forbidden, (await other.Http.PostAsync($"/api/image-reports/{image.Id}/dismissal", null)).StatusCode);
        }

        await ana.PostAsync($"/api/image-reports/{image.Id}/removal");
        Assert.Null((await bia.GetAsync<MeResponse>("/api/me")).PhotoUrl);
        Assert.Empty(_factory.Images.Files);
        Assert.Empty(await ListAsync(ana));
        Assert.Equal(HttpStatusCode.NotFound, (await ana.Http.PostAsync($"/api/image-reports/{image.Id}/removal", null)).StatusCode);
    }

    [Fact]
    public async Task Kept_StaysInTheSystem_AndTheSamePersonCannotReportItAgain()
    {
        var (ana, bia, caio, _, biaId) = await SetupAsync();
        await PutPhotoAsync(bia);
        await ReportAsync(caio, biaId, null);
        await ana.PostAsync($"/api/image-reports/{Assert.Single(await ListAsync(ana)).Id}/dismissal");

        Assert.NotNull((await bia.GetAsync<MeResponse>("/api/me")).PhotoUrl);
        Assert.Empty(await ListAsync(ana));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await ReportStatusAsync(caio, biaId, null));

        // A foto nova é outra imagem: pode ser denunciada, e a troca limpa a denúncia da anterior.
        await PutPhotoAsync(bia);
        await ReportAsync(caio, biaId, null);
        await PutPhotoAsync(bia);
        Assert.Empty(await ListAsync(ana));
    }

    [Fact]
    public async Task CrestAndBoardPhotos_AreReviewedOnlyByTheAdministrator()
    {
        var (ana, bia, _, clubId, _) = await SetupAsync();
        var anaId = (await ana.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        var admin = await _factory.SignUpAsync("Admin");
        await PutPhotoAsync(ana);
        await ana.Http.PutAsync($"/api/clubs/{clubId}/crest", new ByteArrayContent([0xFF, 0xD8, 0xFF]));
        await ReportAsync(bia, anaId, null);
        await ReportAsync(bia, null, clubId);

        Assert.Empty(await ListAsync(ana));
        var images = await ListAsync(admin);
        Assert.Equal([("Ana", false), ("Clube de teste", true)], images.Select(i => (i.Name, i.IsCrest)));
        Assert.Equal(HttpStatusCode.Forbidden, (await ana.Http.PostAsync($"/api/image-reports/{images[1].Id}/dismissal", null)).StatusCode);

        foreach (var image in images)
        {
            await admin.PostAsync($"/api/image-reports/{image.Id}/removal");
        }

        Assert.Null((await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).CrestUrl);
        Assert.Empty(_factory.Images.Files);
    }

    [Fact]
    public async Task Report_NeedsAnImageOfSomeoneElse()
    {
        var (ana, bia, _, clubId, biaId) = await SetupAsync();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await ReportStatusAsync(ana, biaId, null));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await ReportStatusAsync(ana, null, clubId));
        await PutPhotoAsync(bia);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await ReportStatusAsync(bia, biaId, null));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await ReportStatusAsync(ana, biaId, clubId));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await ReportStatusAsync(ana, null, null));
        Assert.Equal(HttpStatusCode.NotFound, await ReportStatusAsync(ana, Guid.NewGuid(), null));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/image-reports")).StatusCode);
    }

    private static Task<List<ReportedImage>> ListAsync(ApiClient client) => client.GetAsync<List<ReportedImage>>("/api/image-reports");

    private static Task ReportAsync(ApiClient client, Guid? personId, Guid? clubId, ImageReportReason reason = ImageReportReason.Other) =>
        client.PostAsync("/api/image-reports", new ImageReportRequest(personId, clubId, reason));

    private static async Task<HttpStatusCode> ReportStatusAsync(ApiClient client, Guid? personId, Guid? clubId) =>
        (await client.Http.PostAsJsonAsync("/api/image-reports", new ImageReportRequest(personId, clubId, ImageReportReason.Other), ApiFactory.JsonOptions)).StatusCode;

    private static async Task PutPhotoAsync(ApiClient client) =>
        Assert.True((await client.Http.PutAsync("/api/me/photo", new ByteArrayContent([0xFF, 0xD8, 0xFF]))).IsSuccessStatusCode);

    /// <summary>A Ana preside o clube; a Bia é membro; o Caio não tem clube.</summary>
    private async Task<(ApiClient Ana, ApiClient Bia, ApiClient Caio, Guid ClubId, Guid BiaId)> SetupAsync()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var bia = await _factory.SignUpAsync("Bia");
        var caio = await _factory.SignUpAsync("Caio");
        var biaId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        var clubId = await ana.CreateAsync("/api/clubs", new ClubRequest("Clube de teste", "Teste", ["#166534"], "BR", null, [Modality.Futsal], IsPublic: true));
        await ana.PostAsync($"/api/clubs/{clubId}/invitations", new { personId = biaId });
        await bia.PostAsync($"/api/clubs/{clubId}/invitations/answer", new { accept = true });
        return (ana, bia, caio, clubId, biaId);
    }
}
