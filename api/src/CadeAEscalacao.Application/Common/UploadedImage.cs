using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Application.Common;

/// <summary>
/// Escudo ou foto já conferidos. O formato vem dos primeiros bytes, e não do que o navegador informa.
/// SVG fica de fora porque pode levar scripts.
/// </summary>
public sealed record UploadedImage(byte[] Content, string ContentType, string Extension)
{
    public const int MaxBytes = 2 * 1024 * 1024;

    public static async Task<UploadedImage> ReadAsync(Stream stream, CancellationToken ct)
    {
        // Um byte a mais que o limite basta para saber que passou dele.
        var buffer = new byte[MaxBytes + 1];
        var length = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, ct);
        if (length > MaxBytes)
        {
            throw new DomainException("A imagem pode ter no máximo 2 MB.");
        }

        var content = buffer[..length];
        return content switch
        {
            [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, ..] => new(content, "image/png", "png"),
            [0xFF, 0xD8, 0xFF, ..] => new(content, "image/jpeg", "jpg"),
            [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => new(content, "image/webp", "webp"),
            _ => throw new DomainException("Envie uma imagem PNG, JPG ou WebP."),
        };
    }
}
