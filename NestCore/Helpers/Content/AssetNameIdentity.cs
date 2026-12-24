namespace Mikew.NestCore.Helpers.Content;

/// <summary>Identity for locale-free SMAPI asset names. Event callers use NameWithoutLocale/BaseName;
/// never strip arbitrary suffixes from custom asset IDs.</summary>
public static class AssetNameIdentity
{
    public static StringComparer Comparer => StringComparer.OrdinalIgnoreCase;
    public static string Normalize(string name) => name.Replace('\\', '/').Trim();
}
