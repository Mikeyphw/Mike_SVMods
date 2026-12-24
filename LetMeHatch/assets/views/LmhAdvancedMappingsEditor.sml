<!--
Contract:
- MenuId: lmh.advancedMappings.editor
- RootViewModel: LmhItemMappingsEditorViewModel
- Properties:
  - Title
  - MappingGroups
  - SelectedGroup
  - SelectedMapping
  - HasSelectedMapping
  - ComparisonText
  - NormalItemText
  - LargeItemText
  - CanSave
  - CanDiscard
- Methods:
  - OpenGroup()
  - OpenMapping()
  - ResetMapping()
  - Save()
  - Discard()
  - Reload()
-->
<frame layout="1180px 760px"
       background={@Mods/StardewUI/Sprites/MenuBackground}
       border={@Mods/StardewUI/Sprites/MenuBorder}
       border-thickness="36, 36, 40, 36">
    <lane layout="stretch stretch" orientation="vertical" padding="24">
        <lane layout="stretch content" orientation="vertical">
            <banner text={Title} />
            <label text={ComparisonText} />
        </lane>

        <lane layout="stretch stretch">
            <scrollable layout="340px stretch" peeking="48">
                <lane orientation="vertical">
                    <label text={#ui.label.mapping-groups} />
                    <lane *repeat={:MappingGroups} orientation="vertical">
                        <button layout="stretch content"
                                text={:ButtonText}
                                click=|OpenGroup()| />
                        <label text={:MetaText} />
                    </lane>
                </lane>
            </scrollable>

            <scrollable layout="stretch stretch" peeking="48">
                <lane orientation="vertical">
                    <label text={#ui.label.selected-group} />
                    <label text={SelectedGroup} />
                    <lane *if={HasSelectedMapping} orientation="vertical">
                        <label text={#ui.label.selected-mapping} />
                        <label text={SelectedMapping} />
                        <label text={ComparisonText} />
                        <label text={#ui.label.normal-item-id} />
                        <textinput layout="260px 54px" text={<>NormalItemText} />
                        <label text={#ui.label.large-item-id} />
                        <textinput layout="260px 54px" text={<>LargeItemText} />
                        <button text={#ui.label.reset-mapping} click=|ResetMapping()| />
                    </lane>
                    <lane *repeat={:MappingGroups} orientation="vertical">
                        <button layout="stretch content"
                                text={:OpenText}
                                click=|OpenMapping()| />
                        <label text={:MetaText} />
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
