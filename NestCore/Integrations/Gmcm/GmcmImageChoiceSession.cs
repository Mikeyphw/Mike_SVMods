using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Mikew.NestCore.Integrations.Gmcm;

/// <summary>A stable semantic choice with an optional borrowed preview. Never owns the texture.</summary>
public sealed record GmcmImageChoice(string Id, Func<string?> Label, Texture2D? Texture = null, Rectangle? Region = null);

/// <summary>One catalog snapshot per GMCM getter/reset. Draw and measurement never enumerate the catalog.
/// The save callback revalidates the semantic ID against current data.</summary>
internal sealed class GmcmImageChoiceSession
{
    private sealed record Entry(string? Id, Func<string?> Label, Texture2D? Texture, Rectangle? Region);
    private readonly Func<IReadOnlyList<GmcmImageChoice>> _choices;
    private readonly Func<string> _get;
    private readonly Action<string> _set;
    private readonly StringComparer _comparer;
    private readonly bool _positional;
    private readonly Func<string, string, string> _translate;
    private readonly Action<string> _warn;
    private readonly HashSet<string> _reported = new(StringComparer.Ordinal);
    private GmcmImageChoice[] _catalog = Array.Empty<GmcmImageChoice>();
    private Entry[] _entries = { new(null, () => "", null, null) };
    private string? _shown;

    public GmcmImageChoiceSession(Func<IReadOnlyList<GmcmImageChoice>> choices, Func<string> get,
        Action<string> set, StringComparer comparer, bool positional, Func<string, string, string> translate, Action<string> warn)
        => (_choices, _get, _set, _comparer, _positional, _translate, _warn) =
            (choices, get, set, comparer, positional, translate, warn);

    private string T(string key, string fallback) => _translate("gmcm.widget." + key, fallback);
    private void Report(string key, string message)
    {
        if (_reported.Add(key)) _warn(message);
    }

    public static bool TryRegion(Texture2D? texture, Rectangle? requested, out Rectangle region)
    {
        region = default;
        if (texture is null || texture.IsDisposed) return false;
        try
        {
            var width = texture.Width;
            var height = texture.Height;
            var candidate = requested ?? new Rectangle(0, 0, width, height);
            if (candidate.X < 0 || candidate.Y < 0 || candidate.Width <= 0 || candidate.Height <= 0 ||
                (long)candidate.X + candidate.Width > width || (long)candidate.Y + candidate.Height > height ||
                candidate.Width > 4096 || candidate.Height > 4096)
                return false;
            region = candidate;
            return true;
        }
        catch (ObjectDisposedException) { return false; }
    }

    public bool TryCatalog(out GmcmImageChoice[] choices)
    {
        try
        {
            choices = _choices().ToArray();
            var ids = new HashSet<string>(_comparer);
            if (choices.Any(choice => choice is null || string.IsNullOrWhiteSpace(choice.Id) || !ids.Add(choice.Id)))
                throw new InvalidOperationException("Invalid or duplicate image choice ID.");
            return true;
        }
        catch (Exception ex)
        {
            Report("catalog", $"{T("catalogUnavailable", "Image choices unavailable; reopen the menu.")} {ex.Message}");
            choices = Array.Empty<GmcmImageChoice>();
            return false;
        }
    }

    public uint Read()
    {
        _shown = _get();
        TryCatalog(out _catalog);
        var entries = new List<Entry>(_catalog.Length + 1);
        if (!_catalog.Any(c => _comparer.Equals(c.Id, _shown)))
        {
            var original = _shown;
            entries.Add(new(null, () => _catalog.Length == 0
                ? T("empty", "No image choices available; reopen the menu.")
                : $"{T("keep", "Keep current selection")}: {original}", null, null));
        }
        foreach (var choice in _catalog)
        {
            var valid = TryRegion(choice.Texture, choice.Region, out var region);
            entries.Add(new(choice.Id, choice.Label, valid ? choice.Texture : null, valid ? region : null));
        }
        // Even a failed/empty catalog always exposes a single non-persistent keep item.
        _entries = entries.ToArray();
        Width = Math.Max(1, _entries.Max(e => e.Region?.Width ?? 1));
        Height = Math.Max(1, _entries.Max(e => e.Region?.Height ?? 1));
        var selected = Array.FindIndex(_entries, e => _comparer.Equals(e.Id, _shown));
        return selected < 0 ? 0u : (uint)selected;
    }

    public uint Max => (uint)(_entries.Length - 1);
    public int Width { get; private set; } = 1;
    public int Height { get; private set; } = 1;

    public bool IsCurrentId(string id)
        => TryCatalog(out var live) && live.Any(c => _comparer.Equals(c.Id, id));

    public bool MatchesPosition(IReadOnlyList<GmcmImageChoice> snapshot, string id)
        => TryCatalog(out var live) && live.Length == snapshot.Count &&
            live.Zip(snapshot).All(p => _comparer.Equals(p.First.Id, p.Second.Id) &&
                ReferenceEquals(p.First.Texture, p.Second.Texture) && p.First.Region == p.Second.Region) &&
            live.Any(c => _comparer.Equals(c.Id, id));

    public void Write(uint index)
    {
        if (index >= (uint)_entries.Length || _shown is null || _entries[(int)index].Id is not string id ||
            _comparer.Equals(id, _shown) || !_comparer.Equals(_get(), _shown)) return;

        if (_positional ? MatchesPosition(_catalog, id) : IsCurrentId(id))
            _set(id);
        else Report("stale", T("stale", "Image choices changed; reopen the menu. Previous selection retained."));
    }

    public string LabelFor(GmcmImageChoice choice)
        => LabelFor(choice.Id, choice.Label);

    private string LabelFor(string? id, Func<string?> label)
    {
        try
        {
            var value = label?.Invoke();
            return string.IsNullOrWhiteSpace(value) ? id ?? "" : value;
        }
        catch (Exception ex)
        {
            Report("label", $"{T("previewUnavailable", "Preview unavailable.")} {ex.Message}");
            return id ?? "";
        }
    }

    public string Label(uint index)
    {
        if (index >= (uint)_entries.Length) return T("stale", "Image choices changed; reopen the menu.");
        var entry = _entries[(int)index];
        var label = LabelFor(entry.Id, entry.Label);
        return entry.Id is not null && !TryRegion(entry.Texture, entry.Region, out _)
            ? $"{label} — {T("previewUnavailable", "Preview unavailable.")}" : label;
    }

    public string? IdAt(uint index) => index < (uint)_entries.Length ? _entries[(int)index].Id : null;

    public void Draw(uint index, SpriteBatch batch, Vector2 position)
    {
        if (index >= (uint)_entries.Length) return;
        var entry = _entries[(int)index];
        if (!TryRegion(entry.Texture, entry.Region, out var rect)) return;
        try
        {
            batch.Draw(entry.Texture!, new Vector2(position.X + (Width - rect.Width) / 2,
                position.Y + (Height - rect.Height) / 2), rect, Color.White);
        }
        catch (ObjectDisposedException) { Report("disposed", T("previewUnavailable", "Preview unavailable.")); }
    }
}
