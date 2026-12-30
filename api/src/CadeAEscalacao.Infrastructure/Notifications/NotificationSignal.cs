namespace CadeAEscalacao.Infrastructure.Notifications;

/// <summary>Acorda o envio assim que um aviso é gravado, sem esperar a próxima volta.</summary>
public sealed class NotificationSignal : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(0, 1);

    public void Set()
    {
        try
        {
            _semaphore.Release();
        }
        catch (SemaphoreFullException)
        {
            // Já havia um chamado esperando: um só basta, porque o envio esvazia a fila.
        }
    }

    public Task WaitAsync(TimeSpan timeout, CancellationToken ct) => _semaphore.WaitAsync(timeout, ct);

    public void Dispose() => _semaphore.Dispose();
}
