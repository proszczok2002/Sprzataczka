namespace Sprzataczka;

internal sealed class OperationLease : IDisposable
{
    private readonly Mutex mutex;

    private OperationLease(Mutex mutex) => this.mutex = mutex;

    // The form acquires and releases the mutex on its UI thread, including across awaits.
    internal static OperationLease? TryEnter()
    {
        Mutex mutex = new(false, @"Global\Proszczok.Sprzataczka.Cleanup");
        try
        {
            if (mutex.WaitOne(0))
                return new(mutex);
        }
        catch (AbandonedMutexException)
        {
            return new(mutex);
        }
        catch
        {
            mutex.Dispose();
            throw;
        }
        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        mutex.ReleaseMutex();
        mutex.Dispose();
    }
}
