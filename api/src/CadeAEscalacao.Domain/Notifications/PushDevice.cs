using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Notifications;

/// <summary>Assuntos dos avisos no celular. Cada pessoa liga ou desliga cada um.</summary>
public enum NotificationKind
{
    /// <summary>A diretoria abriu um jogo: os membros do clube põem o nome na lista.</summary>
    GameListOpened,

    /// <summary>Convite para entrar num clube e, para a diretoria, pedidos de quem quer entrar.</summary>
    ClubMembership,

    /// <summary>O jogo terminou: quem jogou vota nos craques e perebas.</summary>
    VotingOpened,
}

/// <summary>
/// Um navegador ou celular que aceitou receber avisos. O endereço e as chaves vêm do serviço de push
/// do navegador (Google, Apple ou Mozilla) e só servem para mandar avisos a este aparelho.
/// </summary>
public sealed class PushDevice : AggregateRoot
{
    private PushDevice(Guid personId, string endpoint, string p256dh, string auth)
    {
        PersonId = personId;
        Endpoint = endpoint;
        P256dh = p256dh;
        Auth = auth;
    }

    public Guid PersonId { get; private set; }

    public string Endpoint { get; private init; }

    /// <summary>Chave pública do aparelho, usada para cifrar o aviso.</summary>
    public string P256dh { get; private set; }

    /// <summary>Segredo do aparelho, usado junto com a chave para cifrar o aviso.</summary>
    public string Auth { get; private set; }

    public static PushDevice Register(Guid personId, string endpoint, string p256dh, string auth)
    {
        var device = new PushDevice(personId, CheckEndpoint(endpoint), "", "");
        device.Renew(personId, p256dh, auth);
        return device;
    }

    /// <summary>O mesmo aparelho de novo: outra pessoa entrou nele ou o navegador trocou as chaves.</summary>
    public void Renew(Guid personId, string p256dh, string auth)
    {
        PersonId = personId;
        P256dh = Guard.Text(p256dh, "Chave do aparelho", 200);
        Auth = Guard.Text(auth, "Segredo do aparelho", 100);
    }

    private static string CheckEndpoint(string endpoint)
    {
        var text = Guard.Text(endpoint, "Endereço do aparelho", 1000);
        Guard.Ensure(
            Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps,
            "Endereço do aparelho inválido.");
        return text;
    }
}
