using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>SMAPI owns screen lookup; the tracked set also permits explicit teardown of inactive slots.</summary>
internal sealed class ScreenUiSlots<T> where T : class, IDisposable
{
    private readonly PerScreen<T> _current;
    private readonly HashSet<T> _owned = new();
    public ScreenUiSlots(Func<T> create)
    {
        _current = new PerScreen<T>(() =>
        {
            var slot = create();
            _owned.Add(slot);
            return slot;
        });
    }
    public T Current => _current.Value;

    public void SweepInactive()
    {
        if (Context.ScreenId != 0) return;
        var active = _current.GetActiveValues().Select(pair => pair.Value).ToHashSet();
        foreach (var slot in _owned.Where(slot => !active.Contains(slot)).ToArray())
        {
            _owned.Remove(slot);
            StardewUiCleanup.Run(slot.Dispose);
        }
    }

    public void ClearAll()
    {
        foreach (var slot in _owned.ToArray()) StardewUiCleanup.Run(slot.Dispose);
        _owned.Clear();
        _current.ResetAllScreens();
    }
}
