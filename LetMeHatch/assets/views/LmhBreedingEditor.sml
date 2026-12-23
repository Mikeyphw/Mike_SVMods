<!--
Contract:
- MenuId: lmh.breeding.editor
- RootViewModel: LmhBreedingEditorViewModel
- Properties:
  - Title
  - Packs
  - SelectedPack
  - Females
  - SelectedFemale
  - HasSelectedFemale
  - SummaryText
  - Males
  - SelectedMale
  - HasSelectedMale
  - CanSave
  - CanDiscard
  - IsOverviewTab
  - IsRulesTab
  - ApplyDailyLuckBoostLabel
  - NormalEggChanceText
  - LargeEggChanceText
  - FertilizedEggChanceText
  - SelectedMaleEnabledLabel
  - SelectedMaleAlternatePurchaseLabel
  - SelectedMaleChanceText
  - SelectedMaleBoostText
  - SelectedMaleEggsText
- Methods:
  - OpenPack()
  - OpenFemale()
  - OpenMale()
  - ShowOverviewTab()
  - ShowRulesTab()
  - ToggleApplyDailyLuckBoost()
  - ToggleSelectedMaleEnabled()
  - ToggleSelectedMaleAlternatePurchase()
  - Save()
  - Discard()
  - Reload()
-->
<frame layout="1240px 780px"
       background={@Mods/StardewUI/Sprites/MenuBackground}
       border={@Mods/StardewUI/Sprites/MenuBorder}
       border-thickness="36, 36, 40, 36">
    <lane layout="stretch stretch" orientation="vertical" padding="24">
        <lane layout="stretch content" orientation="vertical">
            <banner text={Title} />
            <label text={SummaryText} />
        </lane>

        <lane layout="stretch stretch">
            <scrollable layout="300px stretch" peeking="48">
                <lane orientation="vertical">
                    <label text={#ui.label.packs} />
                    <lane *repeat={:Packs} orientation="vertical">
                        <button layout="stretch content"
                                text={:ButtonText}
                                click=|OpenPack()| />
                        <label text={:MetaText} />
                    </lane>
                </lane>
            </scrollable>

            <scrollable layout="320px stretch" peeking="48">
                <lane orientation="vertical">
                    <label text={#ui.label.selected-pack} />
                    <label text={SelectedPack} />
                    <label text={#ui.label.females} />
                    <lane *repeat={:Females} orientation="vertical">
                        <button layout="stretch content"
                                text={:ButtonText}
                                click=|OpenFemale()| />
                        <label text={:MetaText} />
                    </lane>
                </lane>
            </scrollable>

            <scrollable layout="stretch stretch" peeking="48">
                <lane *if={HasSelectedFemale} orientation="vertical">
                    <label text={#ui.label.selected-female} />
                    <label text={SelectedFemale} />
                    <lane>
                        <button text={#ui.label.overview} click=|ShowOverviewTab()| />
                        <button text={#ui.label.rules} click=|ShowRulesTab()| />
                    </lane>
                    <lane *if={IsOverviewTab} orientation="vertical">
                        <label text={ApplyDailyLuckBoostLabel} />
                        <button text={#ui.label.toggle-daily-boost} click=|ToggleApplyDailyLuckBoost()| />
                        <label text={#ui.label.males} />
                        <lane *repeat={:Males} orientation="vertical">
                            <button layout="stretch content"
                                    text={:ButtonText}
                                    click=|OpenMale()| />
                            <label text={:MetaText} />
                        </lane>
                    </lane>
                    <lane *if={IsRulesTab} orientation="vertical">
                        <label text={#ui.label.egg-chances} />
                        <label text={#ui.label.normal} />
                        <textinput layout="180px 54px" text={<>NormalEggChanceText} />
                        <label text={#ui.label.large} />
                        <textinput layout="180px 54px" text={<>LargeEggChanceText} />
                        <label text={#ui.label.fertilized} />
                        <textinput layout="180px 54px" text={<>FertilizedEggChanceText} />

                        <lane *if={HasSelectedMale} orientation="vertical">
                            <label text={#ui.label.selected-male} />
                            <label text={SelectedMale} />
                            <label text={SelectedMaleEggsText} />
                            <label text={SelectedMaleEnabledLabel} />
                            <button text={#ui.label.toggle-male-enabled} click=|ToggleSelectedMaleEnabled()| />
                            <label text={SelectedMaleAlternatePurchaseLabel} />
                            <button text={#ui.label.toggle-alternate-purchase} click=|ToggleSelectedMaleAlternatePurchase()| />
                            <label text={#ui.label.male-chance} />
                            <textinput layout="180px 54px" text={<>SelectedMaleChanceText} />
                            <label text={#ui.label.boost-by-male} />
                            <textinput layout="180px 54px" text={<>SelectedMaleBoostText} />
                        </lane>
                    </lane>
                </lane>
            </scrollable>
        </lane>

        <lane layout="stretch content">
            <button text={#ui.label.save} click=|Save()| />
            <button text={#ui.label.discard} click=|Discard()| />
            <button text={#ui.label.reload} click=|Reload()| />
        </lane>
    </lane>
</frame>
