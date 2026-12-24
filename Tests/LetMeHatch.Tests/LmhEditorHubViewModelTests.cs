using System;
using System.Collections.Generic;
using LetMeHatch.Config;
using LetMeHatch.Integrations.StardewUi;
using LetMeHatch.Integrations.StardewUi.Advanced;
using LetMeHatch.Integrations.StardewUi.Breeding;
using LetMeHatch.Integrations.StardewUi.Colors;
using Microsoft.Xna.Framework;
using Xunit;
using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Tests;

public sealed class LmhEditorHubViewModelTests
{
    [Fact]
    public void InitialTab_IsRespected()
    {
        var viewModel = CreateViewModel(LmhEditorHubTab.Mappings);

        Assert.True(viewModel.IsMappingsTab);
        Assert.False(viewModel.IsBreedingTab);
        Assert.False(viewModel.IsColorsTab);
    }

    [Fact]
    public void ShowColorsTab_SwitchesSelection()
    {
        var viewModel = CreateViewModel(LmhEditorHubTab.Breeding);

        viewModel.ShowColorsTab();

        Assert.True(viewModel.IsColorsTab);
        Assert.Equal("[Colors]", viewModel.ColorsTabText);
    }

    [Fact]
    public void PreviewTintStaysWhiteForSourceAndRenderedClone()
    {
        using var hub = CreateViewModel(LmhEditorHubTab.Colors);
        Assert.Equal(Color.White, hub.Colors.PreviewTint);
        Assert.Single(hub.Colors.OverrideRows).SelectOverrideRow();
        Assert.Equal(Color.White, hub.Colors.PreviewTint);
        hub.Colors.ShowClonedEggs();
        Assert.Single(hub.Colors.OverrideRows).SelectOverrideRow();
        var overrideColor = new Color(12, 34, 56, 200);
        hub.Colors.SelectedOverrideColor = overrideColor;
        Assert.Equal(overrideColor, hub.Colors.SelectedOverrideColor);
        Assert.True(hub.Colors.CanSave);
        Assert.Equal(Color.White, hub.Colors.PreviewTint);
        hub.Colors.SelectedOverrideColor = Color.Transparent;
        Assert.Equal(Color.White, hub.Colors.PreviewTint);
        Assert.False(hub.Colors.CanSave);
    }

    [Fact]
    public void DisposingHubDropsColorRowsAndIsIdempotent()
    {
        var hub = CreateViewModel(LmhEditorHubTab.Colors);
        Assert.NotEmpty(hub.Colors.OverrideRows);
        hub.Dispose();
        hub.Dispose();
        Assert.Empty(hub.Colors.OverrideRows);
        Assert.Empty(hub.Colors.PaletteGroups);
        Assert.Null(hub.Colors.PreviewSprite);
        hub.Colors.Reload();
        Assert.Empty(hub.Colors.OverrideRows);
    }

    private static LmhEditorHubViewModel CreateViewModel(LmhEditorHubTab initialTab)
    {
        var config = new ModConfig();

        return new LmhEditorHubViewModel(
            new LmhBreedingEditorViewModel(
                new LmhBreedingEditorService(),
                () => new[]
                {
                    new LmhBreedingPackRecord("pack.alpha", "Alpha Pack", new[] { "WhiteChicken" }),
                },
                (pack, female) => new LmhBreedingFemaleRecord(
                    pack,
                    female,
                    true,
                    true,
                    new Dictionary<ItemType, float>
                    {
                        [ItemType.Normal] = 0.4f,
                        [ItemType.Large] = 0.6f,
                        [ItemType.FertilizedEgg] = 0.6f,
                    },
                    Array.Empty<LmhBreedingMaleRecord>()),
                (_, _, _) => { }),
            new LmhColorsEditorViewModel(
                new LmhColorsEditorService(),
                () => new LmhColorsEditorCatalog(
                    new[] { new LmhColorPaletteGroupRecord("blue", "Blue", new Color(0x44, 0x88, 0xCC)) },
                    new[]
                    {
                        new LmhColorOverrideRecord("egg.white", "White Egg", new Dictionary<string, bool> { ["blue"] = true }, Color.Transparent, false),
                    },
                    new[] { new LmhColorOverrideRecord("egg.clone", "Cloned Egg", new Dictionary<string, bool>(), Color.Transparent, true) }),
                _ => { }),
            new LmhItemMappingsEditorViewModel(
                new LmhItemMappingsEditorService(),
                () => new LmhItemMappingsEditorCatalog(
                    new[]
                    {
                        new LmhItemMappingsGroupRecord(
                            CloneItemType.Egg,
                            "Egg",
                            new[] { new LmhItemMappingRecord("Chicken", "Chicken", "(O)176", "(O)174", string.Empty, string.Empty, "(O)176", "(O)174") }),
                    }),
                _ => { }),
            new LmhSettingsEditorViewModel(
                () => config,
                _ => { },
                () => Array.Empty<LmhSettingsAnimalOption>(),
                () => string.Empty,
                () => string.Empty,
                () => string.Empty),
            new LmhDebugEditorViewModel(
                () => config,
                _ => { }),
            initialTab);
    }
}
