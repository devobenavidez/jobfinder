namespace JobFinder.Modules.Jobs;

/// <summary>
/// Una búsqueda a la vez en el proceso (JOB-001): dos búsquedas simultáneas (dos pestañas, o la
/// programada de JF-009) no se pisan al guardar, y la segunda reusa la respuesta fresca de la primera
/// en vez de gastar cupo de la fuente (JOB-010). La API es local y de un solo proceso.
/// </summary>
internal sealed class SearchRunGate : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<IDisposable> EnterAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Release(_gate);
    }

    public void Dispose() => _gate.Dispose();

    private sealed class Release(SemaphoreSlim gate) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                gate.Release();
            }
        }
    }
}
