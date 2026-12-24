using StardewModdingAPI;

namespace LetMeHatch.Infrastructure.Cloning;

/// <summary>Resolve only content-pack i18n tags; use original text if unresolved or unsupported.</summary>
public interface IContentStringEvaluator
{
    string? Resolve(IContentPack contentPack, string? value, string? original);
}
