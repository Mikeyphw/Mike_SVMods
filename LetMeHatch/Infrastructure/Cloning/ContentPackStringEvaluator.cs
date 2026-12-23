using System;
using StardewModdingAPI;
using Mikew.NestCore.Helpers.Logging;
using Mikew.NestCore.Helpers.Localization;

namespace LetMeHatch.Infrastructure.Cloning;

/// <summary>Resolve SMAPI pack translations without executing arbitrary Content Patcher tokens.</summary>
public sealed class ContentPackStringEvaluator : IContentStringEvaluator
{
    private readonly ILog _log;
    private bool _warnedUnresolved;

    public ContentPackStringEvaluator(ILog log) => _log = log;

    public string? Resolve(IContentPack contentPack, string? value, string? original)
    {
        var result = DisplayTextPolicy.ResolvePackText(value, original, key =>
        {
            var translation = contentPack.Translation.Get(key);
            return translation.HasValue() ? translation.ToString() : null;
        });
        if (result.UsedOriginal && !_warnedUnresolved)
        {
            _warnedUnresolved = true;
            _log.Log("Unresolved content-pack text: retaining original game text; Content Patcher token evaluation remains disabled.", LogLevel.Warn);
        }
        return result.Text;
    }
}
