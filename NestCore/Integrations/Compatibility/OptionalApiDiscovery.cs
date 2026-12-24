using System.Collections.Concurrent;

namespace Mikew.NestCore.Integrations.Compatibility;

/// <summary>Independent proxy binding and once-per-capability diagnostics.
/// Never retries a mutating API call: a throwing provider may have already acted.</summary>
internal sealed class OptionalApiDiscovery
{
    private static readonly ConcurrentDictionary<string, byte> Reported = new();
    private readonly string _scope;
    private readonly Action<string> _report;

    public OptionalApiDiscovery(string scope, Action<string> report)
    {
        _scope = scope;
        _report = report;
    }

    public T? Get<T>(Func<T?> bind) where T : class
    {
        try
        {
            var api = bind();
            if (api is null) ReportOnce(typeof(T).Name, "not available");
            return api;
        }
        catch (Exception ex)
        {
            ReportOnce(typeof(T).Name, $"proxy binding failed: {ex.GetType().Name}: {ex.Message}");
            return null;
        }
    }

    public void ReportOnce(string capability, string reason)
    {
        if (Reported.TryAdd(_scope + ":" + capability, 0))
            _report($"{_scope}: {capability} {reason}");
    }
}
