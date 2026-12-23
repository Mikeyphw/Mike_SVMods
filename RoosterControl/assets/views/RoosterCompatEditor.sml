<!--
Contract:
- MenuId: rooster.compat.editor
- RootViewModel: RoosterCompatEditorViewModel
- Properties:
  - Title
  - SummaryText
  - ValidationText
  - HasValidation
  - EggGroups
  - SelectedEggGroup
  - ProviderOptions
  - SelectedProvider
  - CanSave
  - CanDiscard
- Methods:
  - SelectEggGroup()
  - SelectProvider()
  - Save()
  - Discard()
  - Reload()
  - ResetSelection()
-->
<frame layout="1120px 760px"
       background={@Mods/StardewUI/Sprites/MenuBackground}
       border={@Mods/StardewUI/Sprites/MenuBorder}
       border-thickness="36, 36, 40, 36">
    <lane layout="stretch stretch" orientation="vertical" padding="24">
        <lane layout="stretch content" orientation="vertical">
            <banner text={Title} />
            <label text={:SummaryText} />
            <label text={#ui.label.save-readiness-is-supplied-by-cansave-and-candiscard-in-the-future-backing-viewmodel} />
            <lane *if={HasValidation} orientation="vertical">
                <label text={#ui.label.validation} />
                <label text={:ValidationText} />
            </lane>
        </lane>

        <lane layout="stretch stretch">
            <scrollable layout="360px stretch" peeking="48">
                <lane orientation="vertical">
                    <label text={#ui.label.egg-groups} />
                    <lane *repeat={:EggGroups} orientation="vertical">
                        <button layout="stretch content"
                                text={:ButtonText}
                                click=|SelectEggGroup()| />
                        <label text={:MetaText} />
                    </lane>
                </lane>
            </scrollable>

            <scrollable layout="stretch stretch" peeking="48">
                <lane orientation="vertical">
                    <label text={#ui.label.current-group} />
                    <label text={SelectedEggGroupName} />
                    <lane *if={HasSelectedEggGroup} *context={:SelectedEggGroup} orientation="vertical">
                        <lane *repeat={:Kinds} orientation="vertical">
                            <label text={:DisplayName} />
                            <dropdown layout="stretch content"
                                      options={:AvailableSources}
                                      selected-option={<>SelectedSourceId} />
                            <label text={:ValidationNote} />
                        </lane>
                    </lane>
                    <label text={#ui.label.provider-options} />
                    <button text={#ui.label.use-all-providers} click=|UseAllProviders()| />
                    <lane *repeat={:ProviderOptions} orientation="vertical">
                        <image *if={:HasPreviewSprite} layout="64px 64px" sprite={:PreviewSprite} />
                        <button layout="stretch content"
                                text={:ButtonText}
                                click=|SelectProvider()| />
                        <label text={:DescriptionText} />
                    </lane>
                    <label text={#ui.label.selected-provider} />
                    <label text={SelectedProviderName} />
                </lane>
            </scrollable>
        </lane>

        <lane layout="stretch content">
            <button text={#ui.label.save} click=|Save()| />
            <button text={#ui.label.discard} click=|Discard()| />
            <button text={#ui.label.reload} click=|Reload()| />
            <button text={#ui.label.reset} click=|ResetSelection()| />
        </lane>
    </lane>
</frame>
