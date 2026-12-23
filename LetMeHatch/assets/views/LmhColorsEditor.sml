<!--
Contract:
- MenuId: lmh.colors.editor
- RootViewModel: LmhColorsEditorViewModel
- Properties:
  - Title
  - PaletteGroups
  - SelectedPaletteGroup
  - PreviewLabel
  - PreviewStatusText
  - SelectedOverrideColorText
  - OverrideRows
  - CanSave
  - CanDiscard
- Methods:
  - OpenPaletteGroup()
  - SelectOverrideRow()
  - ToggleSelectedPaletteGroup()
  - ResetOverride()
  - Save()
  - Discard()
  - Reload()
-->
<frame layout="1160px 760px"
       background={@Mods/StardewUI/Sprites/MenuBackground}
       border={@Mods/StardewUI/Sprites/MenuBorder}
       border-thickness="36, 36, 40, 36">
    <lane layout="stretch stretch" orientation="vertical" padding="24">
        <lane layout="stretch content" orientation="vertical">
            <banner text={Title} />
            <label text={PreviewLabel} />
            <label text={PreviewStatusText} />
        </lane>

        <lane layout="stretch stretch">
            <scrollable layout="340px stretch" peeking="48">
                <lane orientation="vertical">
                    <label text={#ui.label.palette-groups} />
                    <lane *repeat={:PaletteGroups} orientation="vertical">
                        <button layout="stretch content"
                                text={:ButtonText}
                                click=|OpenPaletteGroup()| />
                        <label text={:MetaText} />
                    </lane>
                </lane>
            </scrollable>

            <scrollable layout="stretch stretch" peeking="48">
                <lane orientation="vertical">
                    <label text={#ui.label.selected-palette-group} />
                    <label text={SelectedPaletteGroup} />
                    <button text={#ui.label.toggle-group-for-selected-egg} click=|ToggleSelectedPaletteGroup()| />
                    <label text={#ui.label.selected-override-color-hex} />
                    <textinput layout="220px 54px" text={<>SelectedOverrideColorText} />
                    <label text={#ui.label.override-rows} />
                    <lane *repeat={:OverrideRows} orientation="vertical">
                        <button layout="stretch content"
                                text={:ButtonText}
                                click=|SelectOverrideRow()| />
                        <label text={:DescriptionText} />
                        <button text={#ui.label.reset-override} click=|ResetOverride()| />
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
