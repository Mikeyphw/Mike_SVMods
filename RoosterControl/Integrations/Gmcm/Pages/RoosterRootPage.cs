using Mikew.NestCore.Integrations.Gmcm;
using RoosterControl.Application;
using RoosterControl.Framework.Config;

namespace RoosterControl.Integrations.Gmcm.Pages;

internal static class RoosterRootPage
{
    public static void Build(GmcmPageBuilder<RoosterControlConfig> b, RoosterCoordinator owner)
    {
        b.Section("root.general");
        b.Enum(cfg => cfg.General.UpdateRate, optionId: "general.updateRate", tooltip: true);
        b.Enum(cfg => cfg.General.HarvestType, optionId: "general.harvestType", tooltip: true);
        b.KeybindList(cfg => cfg.General.OpenWhiteRoosterProduceEditorKey, optionId: "whiteProduce.openEditorKeybind", tooltip: true);
        b.KeybindList(cfg => cfg.General.OpenCompatEditorKey, optionId: "compat.openEditorKeybind", tooltip: true);

        b.Separator(simple: true);

        b.Section("root.pages");
        b.Links(
            tooltip: true,
            "compat",
            "probabilities",
            "debug"
        );
        b.Action(
            "compat.openStardewUi",
            onAction: owner.TryOpenCompatEditor,
            tooltip: true,
            isEnabled: () => GmcmEditorLaunchPolicy.CanLaunchStandalone() && owner.HasStardewUiAvailable()
        );
        b.ParagraphDynamic(() => owner.HasStardewUiAvailable() ? GmcmEditorLaunchPolicy.Instruction : owner.GetCompatEditorAvailabilityText(), styled: true, id: "compat_openStardewUi_status");
        b.Action(
            "whiteProduce.openStardewUi",
            onAction: owner.TryOpenProduceEditor,
            tooltip: true,
            isEnabled: () => GmcmEditorLaunchPolicy.CanLaunchStandalone() && owner.HasStardewUiAvailable()
        );
        b.ParagraphDynamic(() => owner.HasStardewUiAvailable() ? GmcmEditorLaunchPolicy.Instruction : owner.GetProduceEditorAvailabilityText(), styled: true, id: "whiteProduce_openStardewUi_status");

        b.Separator(simple: true);

        b.Section("root.roosters");
        b.Links(tooltip: true, RoosterTypePages.PageIds);
    }
}
