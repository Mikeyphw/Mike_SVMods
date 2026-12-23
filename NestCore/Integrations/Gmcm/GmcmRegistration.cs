namespace Mikew.NestCore.Integrations.Gmcm;

/// <summary>Owns only confirmed registrations. An ambiguous API failure fences further mutation.</summary>
internal sealed class GmcmRegistration<T> where T : class
{
    public T? Current { get; private set; }
    public bool IsUncertain { get; private set; }

    public void Replace(T candidate, Action<T> register, Action<T> build, Action unregister, Action<string> report)
    {
        if (IsUncertain)
            throw new InvalidOperationException("GMCM registration state is uncertain; restart required.");
        var previous = Current;
        Remove(unregister);
        try
        {
            Install(candidate, register, build, unregister);
        }
        catch (Exception error)
        {
            if (!IsUncertain && previous is not null)
            {
                try
                {
                    Install(previous, register, build, unregister);
                    report("Previous GMCM layout restored.");
                }
                catch (Exception rollback)
                {
                    report($"GMCM rollback failed; layout unavailable: {rollback.Message}");
                }
            }
            report($"GMCM rebuild failed ({(Current is null ? "layout unavailable" : "previous layout retained")}): {error.Message}");
            throw;
        }
    }

    private void Install(T value, Action<T> register, Action<T> build, Action unregister)
    {
        // Register may throw after side effects. Do not unregister an unconfirmed registration.
        IsUncertain = true;
        register(value);
        IsUncertain = false;
        Current = value;
        try { build(value); }
        catch
        {
            Remove(unregister);
            throw;
        }
    }

    public void Remove(Action unregister)
    {
        if (Current is null || IsUncertain)
            return;
        IsUncertain = true;
        Current = null;
        unregister();
        IsUncertain = false;
    }
}
