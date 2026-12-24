using Mikew.NestCore.Helpers.Content;

namespace LetMeHatch.Core.Cloning;

/// <summary>Tracks only asset identities and generation versions, not GPU objects.
/// Event handlers enqueue; the game thread drains once dependencies are safe to reload.</summary>
public sealed class CloneTextureInvalidationTracker
{
    private sealed record Generation(long Version, string[] Dependencies);
    private readonly object _gate = new();
    private readonly Dictionary<string, Generation> _loaded = new(AssetNameIdentity.Comparer);
    private readonly HashSet<string> _pending = new(AssetNameIdentity.Comparer);
    private readonly HashSet<string> _activeBatch = new(AssetNameIdentity.Comparer);
    private long _version;
    private long _session;
    private bool _draining;

    public int Count { get { lock (_gate) return _loaded.Count; } }
    public bool HasPending { get { lock (_gate) return _pending.Count > 0; } }

    public void Track(string assetName) => Track(assetName, Array.Empty<string>());
    public void Track(string assetName, IEnumerable<string> dependencies)
    {
        var name = AssetNameIdentity.Normalize(assetName);
        if (name.Length == 0) return;
        var sources = dependencies.Where(x => !string.IsNullOrWhiteSpace(x)).Select(AssetNameIdentity.Normalize)
            .Where(x => !AssetNameIdentity.Comparer.Equals(x, name)).Distinct(AssetNameIdentity.Comparer).ToArray();
        lock (_gate) _loaded[name] = new(++_version, sources);
    }

    public string[] GetNames()
    {
        lock (_gate) return _loaded.Keys.OrderBy(x => x, AssetNameIdentity.Comparer).ToArray();
    }

    public void QueueAll() => QueueMatching(_ => true);

    public void QueueMatching(Func<string, bool> predicate)
    {
        lock (_gate)
            foreach (var name in _loaded.Keys)
                if (predicate(name) && !_activeBatch.Contains(name)) _pending.Add(name);
    }

    /// <summary>Traverses reverse edges once per notification; roots are already invalidated.
    /// Missing source names are recorded too, so a later asset replacement can recover.</summary>
    public bool QueueDependents(IEnumerable<string> invalidated)
    {
        lock (_gate)
        {
            var roots = invalidated.Select(AssetNameIdentity.Normalize).Where(x => x.Length != 0).ToArray();
            // SMAPI already invalidated the roots, including any previously queued root.
            _pending.ExceptWith(roots);
            var visited = new HashSet<string>(roots, AssetNameIdentity.Comparer);
            var reverse = new Dictionary<string, List<string>>(AssetNameIdentity.Comparer);
            foreach (var (name, generation) in _loaded)
                foreach (var dependency in generation.Dependencies)
                {
                    if (!reverse.TryGetValue(dependency, out var children)) reverse[dependency] = children = new();
                    children.Add(name);
                }
            var queue = new Queue<string>(roots);
            bool affected = false;
            while (queue.TryDequeue(out var source))
            {
                if (!reverse.TryGetValue(source, out var children)) continue;
                foreach (var child in children)
                {
                    if (!visited.Add(child)) continue;
                    affected = true;
                    if (!_activeBatch.Contains(child)) _pending.Add(child);
                    queue.Enqueue(child);
                }
            }
            return affected;
        }
    }

    public void Invalidate(Action<string> invalidate, Action<string, Exception> onError)
    {
        QueueAll();
        FlushPending(invalidate, onError);
    }

    /// <summary>Snapshot and fence the batch. Remove before callback so synchronous re-loads retain
    /// their new generation. Nested work is deferred; failures retain only the failed generation.</summary>
    public bool FlushPending(Action<string> invalidate, Action<string, Exception> onError)
    {
        string[] batch;
        long session;
        lock (_gate)
        {
            if (_draining || _pending.Count == 0) return true;
            _draining = true;
            session = _session;
            batch = _pending.OrderBy(x => x, AssetNameIdentity.Comparer).ToArray();
            _pending.Clear();
            _activeBatch.UnionWith(batch);
        }
        bool success = true;
        try
        {
            foreach (var name in batch)
            {
                Generation? prior;
                lock (_gate)
                {
                    if (session != _session) break;
                    if (!_loaded.Remove(name, out prior)) continue;
                }
                try { invalidate(name); }
                catch (Exception ex)
                {
                    success = false;
                    lock (_gate)
                        if (session == _session)
                        {
                            _loaded.TryAdd(name, prior!);
                            _pending.Add(name);
                        }
                    onError(name, ex);
                }
            }
        }
        finally
        {
            lock (_gate)
            {
                _activeBatch.Clear();
                _draining = false;
            }
        }
        return success;
    }

    public void ResetSession(bool retainNamesForRetry = false)
    {
        lock (_gate)
        {
            _session++;
            // Title cleanup can fail or trigger a synchronous reload. Fence old edges/work,
            // but keep those exact residual names for fresh invalidation in the next session.
            var residual = retainNamesForRetry ? _loaded.Keys.ToArray() : Array.Empty<string>();
            _loaded.Clear();
            _pending.Clear();
            _activeBatch.Clear();
            foreach (var name in residual)
            {
                _loaded[name] = new(++_version, Array.Empty<string>());
                _pending.Add(name);
            }
        }
    }
}
