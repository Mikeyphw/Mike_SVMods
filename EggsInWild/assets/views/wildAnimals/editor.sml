<frame layout="1260px 820px"
       background={@Mods/StardewUI/Sprites/MenuBackground}
       border={@Mods/StardewUI/Sprites/MenuBorder}
       border-thickness="36, 36, 40, 36">
    <lane layout="stretch stretch" orientation="vertical" padding="24">
        <lane layout="stretch content" orientation="vertical">
            <banner text={#ui.label.wild-animals-editor} />
            <label text={HeaderSummary} />
            <label text={StatsSummary} />
            <label text={VisibilitySummary} />
            <lane layout="stretch content" orientation="horizontal">
                <lane layout="340px content" orientation="vertical">
                    <label text={#ui.label.search} />
                    <textinput layout="320px 54px" text={<>SearchText} />
                </lane>
                <lane layout="stretch content" orientation="vertical" margin="24,0,0,0">
                    <label text={#ui.label.status} />
                    <label text={DirtyStatusText} />
                </lane>
            </lane>
            <lane layout="stretch content" orientation="horizontal" margin="0,8,0,0">
                <checkbox label-text={#ui.label.overridden} is-checked={<>FilterOverridden} />
                <checkbox label-text={#ui.label.disabled} is-checked={<>FilterDisabled} />
                <checkbox label-text={#ui.label.magic} is-checked={<>FilterMagic} />
                <checkbox label-text={#ui.label.warnings} is-checked={<>FilterWarnings} />
                <checkbox label-text={#ui.label.show-invalid-groups} is-checked={<>ShowInvalidAnimals} />
            </lane>
            <lane layout="stretch content" orientation="horizontal" margin="0,8,0,0">
                <button text={#ui.label.save} click=|Save()| />
                <button text={#ui.label.discard} click=|Discard()| />
                <button text={#ui.label.reload} click=|Reload()| />
            </lane>
            <label text={StatusText} margin="0,8,0,0" />
            <lane *if={ShowSelectionConfirmation} layout="stretch content" orientation="vertical">
                <label text={#ui.label.unsaved-changes-detected-confirm-before-switching-animals} />
                <lane orientation="horizontal">
                    <button text={#ui.label.switch-anyway} click=|ConfirmSelectionChange()| />
                    <button text={#ui.label.stay-here} click=|CancelSelectionChange()| />
                </lane>
            </lane>
            <lane *if={ShowCloseConfirmation} layout="stretch content" orientation="vertical">
                <label text={#ui.label.unsaved-changes-detected-close-the-menu-again-to-leave-or-cancel-here} />
                <lane orientation="horizontal">
                    <button text={#ui.label.discard-changes} click=|ConfirmClose()| />
                    <button text={#ui.label.keep-editing} click=|CancelClose()| />
                </lane>
            </lane>
        </lane>
        <lane layout="stretch stretch" orientation="horizontal" margin="0,16,0,0">
            <scrollable layout="400px stretch" peeking="32">
                <lane layout="stretch content" orientation="vertical">
                    <label text={#ui.label.animals} />
                    <label *if={HasHiddenSelection} text={#ui.label.selected-animal-is-hidden-by-the-current-filters} />
                    <label *if={ShowEmptyState} text={#ui.label.no-animals-match-the-current-search-and-filters} />
                    <expander *repeat={:AnimalGroups} layout="stretch content" is-expanded="true">
                        <label *outlet="header" text={:Title} />
                        <lane orientation="vertical" margin="16,8,0,8">
                            <lane *repeat={:Animals} orientation="vertical">
                                <lane layout="stretch content" orientation="horizontal" margin="0,0,0,8">
                                    <image *if={HasPreviewSprite} layout="56px 56px" sprite={:PreviewSprite} />
                                    <lane layout="280px content" orientation="vertical" margin="12,0,20,0">
                                        <button layout="stretch content"
                                                text={ButtonText}
                                                click=|OpenAnimal()| />
                                        <label text={MetaText} />
                                        <lane orientation="horizontal">
                                            <label *repeat={:Badges} text={:Text} />
                                        </lane>
                                    </lane>
                                </lane>
                            </lane>
                        </lane>
                    </expander>
                </lane>
            </scrollable>
            <lane layout="stretch stretch" orientation="vertical" margin="72,0,0,0">
                <lane *if={HasSelectedAnimal} *context={SelectedAnimal} layout="stretch content" orientation="vertical">
                    <lane layout="stretch content" orientation="vertical">
                        <label font="dialogue" text={Key} />
                        <lane layout="stretch content" orientation="horizontal" margin="0,12,0,0">
                            <lane layout="180px content" orientation="vertical">
                                <image *if={HasPreviewSprite} layout="144px 144px" sprite={PreviewSprite} />
                                <label *if={MissingPreviewSprite} text={#ui.label.no-preview-sprite-available} />
                            </lane>
                            <lane layout="stretch content" orientation="vertical" margin="28,0,0,0">
                                <lane layout="stretch content" orientation="horizontal">
                                    <label layout="170px content" text={#ui.label.status.colon} />
                                    <label layout="stretch content" text={HeaderStatus} />
                                </lane>
                                <lane layout="stretch content" orientation="horizontal">
                                    <label layout="170px content" text={#ui.label.draft.colon} />
                                    <label layout="stretch content" text={DirtySummary} />
                                </lane>
                                <lane layout="stretch content" orientation="horizontal">
                                    <label layout="170px content" text={#ui.label.preview.colon} />
                                    <label layout="stretch content" text={PreviewStatus} />
                                </lane>
                                <lane layout="stretch content" orientation="horizontal">
                                    <label layout="170px content" text={#ui.label.enabled.colon} />
                                    <label layout="stretch content" text={EnabledText} />
                                </lane>
                                <lane layout="stretch content" orientation="horizontal">
                                    <label layout="170px content" text={#ui.label.large-egg.colon} />
                                    <label layout="stretch content" text={LargeEggText} />
                                </lane>
                                <lane layout="stretch content" orientation="horizontal">
                                    <label layout="170px content" text={#ui.label.magic.colon} />
                                    <label layout="stretch content" text={MagicText} />
                                </lane>
                                <lane layout="stretch content" orientation="horizontal">
                                    <label layout="170px content" text={#ui.label.price.colon} />
                                    <label layout="stretch content" text={PriceText} />
                                </lane>
                            </lane>
                        </lane>
                    </lane>
                    <lane layout="stretch stretch" orientation="horizontal" margin="0,16,0,0">
                        <lane layout="190px content" orientation="vertical">
                            <button layout="170px content" text={OverviewTabText} click=|ShowOverviewTab()| />
                            <button layout="170px content" text={LocationTypesTabText} click=|ShowLocationTypesTab()| />
                            <button layout="170px content" text={ModKeysTabText} click=|ShowModKeysTab()| />
                            <button layout="170px content" text={WarningsTabText} click=|ShowWarningsTab()| />
                        </lane>
                        <frame layout="stretch stretch"
                               margin="16,0,0,0"
                               padding="20,16"
                               background={@Mods/StardewUI/Sprites/ControlBorder}>
                            <lane *if={IsOverviewTab} orientation="vertical">
                                <label text={#ui.label.overview} />
                                <lane layout="stretch content" orientation="horizontal" margin="0,8,0,0">
                                    <label layout="140px content" text={#ui.label.preview.colon} />
                                    <label layout="stretch content" text={PreviewStatus} />
                                </lane>
                                <lane layout="stretch content" orientation="horizontal">
                                    <label layout="140px content" text={#ui.label.saved-state.colon} />
                                    <label layout="stretch content" text={DirtySummary} />
                                </lane>
                                <label text={ScalarSectionLabel} margin="0,12,0,0" />
                                <lane orientation="horizontal" margin="0,8,0,0">
                                    <checkbox label-text={#ui.label.enabled} is-checked={<>Enabled} />
                                    <button text={#ui.label.reset} click=|ResetEnabled()| />
                                </lane>
                                <label text={EnabledComparison} />
                                <lane orientation="horizontal">
                                    <checkbox label-text={#ui.label.large-egg} is-checked={<>LargeEgg} />
                                    <button text={#ui.label.reset} click=|ResetLargeEgg()| />
                                </lane>
                                <label text={LargeEggComparison} />
                                <lane orientation="horizontal">
                                    <checkbox label-text={#ui.label.magic-egg} is-checked={<>IsMagic} />
                                    <button text={#ui.label.reset} click=|ResetIsMagic()| />
                                </lane>
                                <label text={MagicComparison} />
                                <lane orientation="vertical">
                                    <label text={#ui.label.price} />
                                    <lane orientation="horizontal">
                                        <textinput layout="220px 54px" text={<>PriceText} />
                                        <button text={#ui.label.reset} click=|ResetPrice()| />
                                    </lane>
                                    <label text={PriceComparison} />
                                    <label *if={HasValidationErrors} text={PriceError} />
                                </lane>
                                <lane orientation="vertical" margin="0,12,0,0">
                                    <label text={#ui.label.current-values} />
                                    <lane layout="stretch content" orientation="horizontal">
                                        <label layout="140px content" text={#ui.label.enabled.colon} />
                                        <label layout="stretch content" text={EnabledText} />
                                    </lane>
                                    <lane layout="stretch content" orientation="horizontal">
                                        <label layout="140px content" text={#ui.label.large-egg.colon} />
                                        <label layout="stretch content" text={LargeEggText} />
                                    </lane>
                                    <lane layout="stretch content" orientation="horizontal">
                                        <label layout="140px content" text={#ui.label.magic.colon} />
                                        <label layout="stretch content" text={MagicText} />
                                    </lane>
                                    <lane layout="stretch content" orientation="horizontal">
                                        <label layout="140px content" text={#ui.label.price.colon} />
                                        <label layout="stretch content" text={PriceText} />
                                    </lane>
                                </lane>
                            </lane>

                            <lane *if={IsLocationTypesTab} orientation="vertical">
                                <label text={LocationTypesSectionLabel} />
                                <lane *repeat={LocationTypes} orientation="vertical" margin="0,0,0,8">
                                    <checkbox label-text={Label} is-checked={<>Allowed} />
                                </lane>
                            </lane>

                            <lane *if={IsModKeysTab} orientation="vertical">
                                <label text={ModGroupsSectionLabel} />
                                <label text={#ui.label.only-mod-group-editing-is-shown-here} />
                                <lane *repeat={ModGroups} orientation="vertical" margin="0,0,0,16">
                                    <label font="dialogue" text={ModId} />
                                    <label text={BaseSummary} />
                                    <label text={EffectiveLabel} />
                                    <textinput layout="stretch 54px" text={<>KeysText} />
                                    <label text={WarningText} />
                                    <lane orientation="horizontal">
                                        <button text={#ui.label.reset-to-base} click=|ResetToBase()| />
                                        <button text={#ui.label.clear-override} click=|ClearOverride()| />
                                        <button text={#ui.label.remove-group} click=|RemoveGroup()| />
                                    </lane>
                                </lane>
                                <lane orientation="vertical">
                                    <label text={#ui.label.add-custom-mod-group} />
                                    <lane orientation="horizontal">
                                        <textinput layout="stretch 54px" text={<>NewModGroupId} />
                                        <button text={#ui.label.add} click=|AddModGroup()| />
                                    </lane>
                                </lane>
                            </lane>

                            <lane *if={IsWarningsTab} orientation="vertical">
                                <label text={#ui.label.warnings} />
                                <label text={WarningSummary} />
                            </lane>
                        </frame>
                    </lane>
                </lane>
            </lane>
        </lane>
    </lane>
</frame>
