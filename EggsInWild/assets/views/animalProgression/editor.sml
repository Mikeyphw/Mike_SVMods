<!--
Contract:
- MenuId: animalProgressionEditor
- RootViewModel: AnimalProgressionEditorViewModel
- Properties:
  - Title
  - SearchText
  - SummaryText
  - Animals
  - SelectedAnimal
  - HasSelectedAnimal
  - CurrentModeText
  - DefaultModeText
  - EffectiveModeText
  - ModeOptions
  - CanSave
  - CanDiscard
- Methods:
  - OpenAnimal()
  - SelectMode()
  - Save()
  - Discard()
  - Reload()
-->
<frame layout="1180px 780px"
       background={@Mods/StardewUI/Sprites/MenuBackground}
       border={@Mods/StardewUI/Sprites/MenuBorder}
       border-thickness="36, 36, 40, 36">
    <lane layout="stretch stretch" orientation="vertical" padding="24">
        <lane layout="stretch content" orientation="vertical">
            <banner text={Title} />
            <label text={SummaryText} />
            <label text={#ui.label.search} />
            <textinput layout="360px 54px" text={<>SearchText} />
        </lane>

        <lane layout="stretch stretch">
            <scrollable layout="360px stretch" peeking="48">
                <lane orientation="vertical">
                    <label text={#ui.label.animals} />
                    <lane *repeat={:Animals} orientation="vertical">
                        <button layout="stretch content"
                                text={:ButtonText}
                                click=|OpenAnimal()| />
                        <label text={:MetaText} />
                    </lane>
                </lane>
            </scrollable>

            <scrollable layout="stretch stretch" peeking="48">
                <lane *if={HasSelectedAnimal} orientation="vertical">
                    <label text={#ui.label.selected-animal} />
                    <label text={SelectedAnimal} />
                    <label text={#ui.label.default-mode} />
                    <label text={DefaultModeText} />
                    <label text={#ui.label.current-mode} />
                    <label text={CurrentModeText} />
                    <label text={#ui.label.effective-mode} />
                    <label text={EffectiveModeText} />
                    <label text={#ui.label.mode-options} />
                    <lane *repeat={:ModeOptions} orientation="vertical">
                        <button layout="stretch content"
                                text={:ButtonText}
                                click=|SelectMode()| />
                        <label text={:DescriptionText} />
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
