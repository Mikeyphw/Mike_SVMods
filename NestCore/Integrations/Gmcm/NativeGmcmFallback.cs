using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mikew.NestCore.Framework;
using StardewModdingAPI;

namespace Mikew.NestCore.Integrations.Gmcm;

/// <summary>Native GMCM alternatives, with cached-value-safe writes. No textures are allocated.</summary>
internal sealed class NativeGmcmFallback
{
    private readonly IGmcmCoreApi _api;
    private readonly IManifest _manifest;
    private readonly Func<string, string, object?, string> _translate;
    private readonly Action<string> _warn;

    public NativeGmcmFallback(IGmcmCoreApi api, IManifest manifest, Func<string, string, object?, string> translate, Action<string> warn)
        => (_api, _manifest, _translate, _warn) = (api, manifest, translate, warn);

    private string T(string key, string fallback, object? tokens = null) => _translate("gmcm.fallback." + key, fallback, tokens);
    private static string Join(string? existing, string hint)
        => string.IsNullOrWhiteSpace(existing) ? hint : $"{existing}\n{hint}";

    private static string IndexId(uint value) => value.ToString(CultureInfo.InvariantCulture);

    private void Empty(Func<string> name)
        => _api.AddParagraph(_manifest, () => $"{name()} — {T("empty", "No choices available. Reopen the menu after the catalog changes.")}");

    /// <summary>GMCM and Options call setters even when a cached value was not edited.
    /// Compare against the value actually shown, not a getter affected by earlier setters.</summary>
    internal sealed class ColorEdit
    {
        private readonly Func<Color> _get;
        private readonly Action<Color> _set;
        private readonly bool _showAlpha;
        private Color? _shown;

        public ColorEdit(Func<Color> get, Action<Color> set, bool showAlpha)
            => (_get, _set, _showAlpha) = (get, set, showAlpha);

        public Color Read() => (_shown = _get()).Value;

        public void Write(Color candidate)
        {
            if (_shown is not Color shown || Same(candidate, shown, _showAlpha)) return;
            var current = _get();
            var value = _showAlpha ? candidate : new Color(candidate.R, candidate.G, candidate.B, current.A);
            if (!Same(value, current, true)) _set(value);
        }

        private static bool Same(Color left, Color right, bool alpha)
            => left.R == right.R && left.G == right.G && left.B == right.B && (!alpha || left.A == right.A);
    }

    internal static string FormatColor(Color value, bool showAlpha)
        => $"#{value.R:X2}{value.G:X2}{value.B:X2}" + (showAlpha ? $"{value.A:X2}" : "");

    internal static bool TryColor(string? input, bool showAlpha, out Color value)
    {
        value = default;
        var raw = input?.Trim();
        if (raw is null) return false;
        if (raw.StartsWith("#", StringComparison.Ordinal)) raw = raw[1..];
        if (raw.Length != (showAlpha ? 8 : 6) ||
            !uint.TryParse(raw, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var bits))
            return false;
        value = showAlpha
            ? new Color((byte)(bits >> 24), (byte)(bits >> 16), (byte)(bits >> 8), (byte)bits)
            : new Color((byte)(bits >> 16), (byte)(bits >> 8), (byte)bits, (byte)255);
        return true;
    }

    public void Color(ColorEdit edit, Func<string> name, Func<string>? tooltip, bool showAlpha, string? fieldId)
    {
        _api.AddTextOption(_manifest, () => FormatColor(edit.Read(), showAlpha), input =>
        {
            if (TryColor(input, showAlpha, out var candidate)) edit.Write(candidate);
            else _warn(T("invalidColor", "Invalid hexadecimal color; previous value retained."));
        }, name, () => Join(tooltip?.Invoke(), showAlpha
            ? T("rgba", "Enter #RRGGBBAA (eight hexadecimal digits). Invalid input is ignored.")
            : T("rgb", "Enter #RRGGBB (six hexadecimal digits). Existing alpha is retained; invalid input is ignored.")),
            fieldId: fieldId);
    }

    /// <summary>Use stable IDs, never display labels, as dropdown values. An out-of-catalog
    /// current value is represented by a dedicated keep token which never writes.</summary>
    public void StableChoice(Func<string> get, Action<string> set, Func<string> name, Func<string>? tooltip,
        IEnumerable<string> ids, Func<string, string> label, string? fieldId,
        StringComparer? comparer = null, Func<string, bool>? stillValid = null)
    {
        comparer ??= StringComparer.Ordinal;
        var offered = ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(comparer).ToArray();
        if (offered.Length == 0) { Empty(name); return; }

        string keep = "@nestcore.keep";
        while (offered.Contains(keep, comparer)) keep += "_";
        var values = new[] { keep }.Concat(offered).ToArray();
        string? shown = null;
        _api.AddTextOption(_manifest, () =>
        {
            shown = get();
            return offered.FirstOrDefault(id => comparer.Equals(id, shown)) ?? keep;
        }, value =>
        {
            if (shown is null || comparer.Equals(value, keep) || comparer.Equals(value, shown)) return;
            var canonical = offered.FirstOrDefault(id => comparer.Equals(id, value));
            if (canonical is null || stillValid?.Invoke(canonical) == false)
            {
                _warn(T("invalidChoice", "Selection no longer available; previous value retained."));
                return;
            }
            // Avoid overwriting a concurrent change to the persisted selection.
            var current = get();
            if (comparer.Equals(current, shown)) set(canonical);
        }, name, tooltip, values, value => comparer.Equals(value, keep)
            ? $"{T("keep", "Keep current selection")}: {shown ?? ""}"
            : label(value), fieldId);
    }

    public void Choices(Func<uint> get, Action<uint> set, Func<string> name, Func<string>? tooltip,
        Func<(Func<string?> label, Texture2D sheet, Rectangle? sourceRect)[]> choices, string? fieldId)
    {
        var snapshot = choices().ToArray();
        var ids = Enumerable.Range(0, snapshot.Length).Select(i => IndexId((uint)i));
        StableChoice(() => IndexId(get()), value => set(uint.Parse(value, CultureInfo.InvariantCulture)), name, tooltip,
            ids, value =>
            {
                var index = int.Parse(value, CultureInfo.InvariantCulture);
                return snapshot[index].label?.Invoke() is string label && !string.IsNullOrWhiteSpace(label)
                    ? $"{label} ({index})" : IndexId((uint)index);
            }, fieldId, stillValid: _ =>
            {
                var now = choices();
                // The upstream tuple contract has positional identity only. Refuse detected
                // structural changes; the caller must keep positions stable or supply semantic IDs.
                return now.Length == snapshot.Length && now.Zip(snapshot).All(pair =>
                    ReferenceEquals(pair.First.sheet, pair.Second.sheet) && pair.First.sourceRect == pair.Second.sourceRect);
            });
    }

    /// <summary>Unsigned index input preserves all uint values and validates the current bound.
    /// A uint maximum of zero means one choice; use hasChoices for an empty arbitrary catalog.</summary>
    public void Index(Func<uint> get, Action<uint> set, Func<string> name, Func<string>? tooltip,
        Func<uint> max, Func<uint, string?>? label, string? fieldId, Func<bool>? hasChoices = null)
    {
        bool Available() => hasChoices?.Invoke() != false;
        if (!Available()) { Empty(name); return; }
        uint? shown = null;
        _api.AddTextOption(_manifest, () =>
        {
            shown = get();
            return IndexId(shown.Value);
        }, input =>
        {
            if (!uint.TryParse(input?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value))
            {
                _warn(T("invalidChoice", "Selection no longer available; previous value retained."));
                return;
            }
            if (shown is not uint original || value == original) return;
            if (!Available() || value > max())
            {
                _warn(T("invalidChoice", "Selection no longer available; previous value retained."));
                return;
            }
            if (get() == original) set(value);
        }, name, () =>
        {
            if (!Available()) return Join(tooltip?.Invoke(), T("empty", "No choices available. Reopen the menu after the catalog changes."));
            var bound = max();
            const string fallback = "Enter an index from 0 to {{maxIndex}}. Invalid input is ignored.";
            var maxIndex = bound.ToString(CultureInfo.InvariantCulture);
            var hint = T("index", fallback, new { maxIndex }).Replace("{{maxIndex}}", maxIndex);
            if (shown is uint selected && selected <= bound && label?.Invoke(selected) is string description)
                hint = Join(hint, description);
            return Join(tooltip?.Invoke(), hint);
        }, fieldId: fieldId);
    }

    /// <summary>Protect enhanced pickers against automatic clamping of out-of-range originals.</summary>
    internal sealed class VisualIndexEdit
    {
        private readonly Func<uint> _get;
        private readonly Action<uint> _set;
        private readonly Func<uint, bool> _valid;
        private uint? _shown;
        private bool _wasValid;

        public VisualIndexEdit(Func<uint> get, Action<uint> set, Func<uint, bool> valid)
            => (_get, _set, _valid) = (get, set, valid);

        public uint Read()
        {
            _shown = _get();
            _wasValid = _valid(_shown.Value);
            return _shown.Value;
        }

        public void Write(uint candidate)
        {
            if (_shown is uint shown && _wasValid && candidate != shown && _valid(candidate) && _get() == shown)
                _set(candidate);
        }
    }
}
