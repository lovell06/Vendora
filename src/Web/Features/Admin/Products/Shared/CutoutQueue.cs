namespace Vendora.Web.Features.Admin.Products.Shared;

// One queue per page. The keys are draft photos or saved image IDs, never grid positions.
internal sealed class CutoutQueue<TKey>(
    Func<TKey, CancellationToken, Task<bool>> process, Func<Task> render, ILogger logger) where TKey : notnull
{
    private readonly List<TKey> _pending = [];
    private readonly HashSet<TKey> _failed = [];
    private CancellationTokenSource? _current;

    public Task Completion { get; private set; } = Task.CompletedTask;
    public bool HasPending => _pending.Count > 0;

    public CutoutStatus Status(TKey key) => _pending.Contains(key) ? CutoutStatus.Removing
        : _failed.Contains(key) ? CutoutStatus.Failed : CutoutStatus.None;

    public void Add(TKey key)
    {
        if (_pending.Contains(key)) return;
        _failed.Remove(key);
        _pending.Add(key);
        if (Completion.IsCompleted) Completion = RunAsync();
    }

    public void Remove(TKey key)
    {
        _failed.Remove(key);
        var index = _pending.IndexOf(key);
        if (index < 0) return;
        _pending.RemoveAt(index);
        if (index == 0) _current?.Cancel();
    }

    public void CancelAll()
    {
        _pending.Clear();
        _failed.Clear();
        _current?.Cancel();
    }

    private async Task RunAsync()
    {
        while (_pending.Count > 0)
        {
            var key = _pending[0];
            using var current = new CancellationTokenSource();
            _current = current;
            var success = false;
            try
            {
                success = await process(key, current.Token);
            }
            catch (OperationCanceledException) when (current.IsCancellationRequested) { }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not prepare a product photo");
            }
            _current = null;
            if (current.IsCancellationRequested) continue;

            _pending.Remove(key);
            if (!success) _failed.Add(key);
            try { await render(); }
            catch (Exception ex) { logger.LogError(ex, "Could not refresh the product photos"); }
        }
    }
}
