namespace Mikew.NestCore.Integrations.Gmcm;

public static class GmcmIntegrationExtensions
{
    /// <summary>
    /// Rebuild GMCM using a declarative layout that supports pages + expression-bound options.
    /// </summary>
    public static void RebuildLayout<TConfig>(
        this GmcmIntegration gmcm,
        Func<TConfig> getConfig,
        Action reset,
        Action save,
        Action<GmcmMenuLayout<TConfig>> define,
        string? fieldIdPrefix = null,
        bool titleScreenOnly = false,
        bool force = true,
        bool attachLocaleHandler = true,
        Func<bool>? ready = null, int readyTicks = 1, bool nextTick = false)
    {
        var prefix = fieldIdPrefix ?? gmcm.FieldIdPrefix;

        gmcm.RebuildPrepared(
            reset: reset,
            save: save,
            prepare: () =>
            {
                var layout = new GmcmMenuLayout<TConfig>(gmcm.Menu, getConfig, prefix);
                define(layout);
                var replay = layout.Prepare();
                return _ => replay();
            },
            titleScreenOnly: titleScreenOnly,
            force: force,
            attachLocaleHandler: attachLocaleHandler, ready: ready, readyTicks: readyTicks, nextTick: nextTick
        );
    }
}
