namespace Loyalty.Services;

// Один экземпляр на процесс; все действия, резервирование и восстановление используют тот же шлюз.
public sealed class DatabaseGate
{
    private readonly SemaphoreSlim semaphore = new(1, 1);
    public async Task<IDisposable> EnterAsync()
    {
        await semaphore.WaitAsync(); return new Lease(semaphore);
    }
    private sealed class Lease(SemaphoreSlim semaphore) : IDisposable
    {
        public void Dispose() => semaphore.Release();
    }
}
