using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RetroPSX.Editor
{
    internal sealed class RetroPSXPalettesView : RetroPSXEditorView
    {
        private const int MaximumSwatches = 16;

        internal override string Title => "Palettes";
        internal override string Icon => "palette";
        internal override string Description => "Every palette in the project. Use one to map the final image to its colors.";
        internal override RetroPSXViewRefresh RefreshOn => RetroPSXViewRefresh.Project;

        internal override void Build(VisualElement content, RetroPSXEditorWindow window)
        {
            RetroColorProfile color = window.Profile.Color;
            var toolbar = new VisualElement();
            toolbar.AddToClassList("rpx-actions");
            toolbar.Add(RetroPSXEditorUi.TextButton("New Palette…", () => CreatePalette(window)));
            content.Add(toolbar);

            VisualElement list = RetroPSXEditorUi.Section(content, "Project Palettes");
            string[] guids = AssetDatabase.FindAssets($"t:{nameof(RetroPaletteProfile)}");
            if (guids.Length == 0)
                list.Add(RetroPSXEditorUi.Hint("No palettes yet. Create one, or import a .hex or .png strip from the palette Inspector."));

            RetroPaletteProfile selected = null;
            foreach (string guid in guids)
            {
                var palette = AssetDatabase.LoadAssetAtPath<RetroPaletteProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (palette == null)
                    continue;
                bool isSelected = guid == window.PaletteGuid;
                if (isSelected)
                    selected = palette;
                bool inUse = color != null && color.Palette == palette && color.PaletteEnabled;
                list.Add(PaletteRow(window, color, palette, guid, isSelected, inUse));
            }

            if (selected == null)
                return;
            VisualElement editor = RetroPSXEditorUi.Section(content, selected.name);
            var inspector = new InspectorElement(selected);
            inspector.AddToClassList("rpx-inspector");
            editor.Add(inspector);
        }

        private static VisualElement PaletteRow(RetroPSXEditorWindow window, RetroColorProfile color, RetroPaletteProfile palette, string guid, bool selected, bool inUse)
        {
            var row = new VisualElement { tooltip = AssetDatabase.GUIDToAssetPath(guid) };
            row.AddToClassList("rpx-palette-row");
            row.EnableInClassList("rpx-palette-row--selected", selected);
            row.RegisterCallback<ClickEvent>(_ =>
            {
                window.PaletteGuid = selected ? null : guid;
                window.Rebuild();
            });

            var swatches = new VisualElement { pickingMode = PickingMode.Ignore };
            swatches.AddToClassList("rpx-swatches");
            int shown = Mathf.Min(palette.Count, MaximumSwatches);
            for (int index = 0; index < shown; index++)
            {
                var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
                swatch.AddToClassList("rpx-swatch");
                swatch.style.backgroundColor = palette[index];
                swatches.Add(swatch);
            }
            row.Add(swatches);

            var name = new Label(palette.name) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("rpx-palette-name");
            row.Add(name);
            var count = RetroPSXEditorUi.Hint(palette.Count == 1 ? "1 color" : $"{palette.Count} colors");
            count.pickingMode = PickingMode.Ignore;
            row.Add(count);

            Button use = RetroPSXEditorUi.TextButton(inUse ? "In Use" : "Use", () => Use(window, color, palette),
                inUse ? "The Color profile already maps the final image to this palette." : "Map the final image to this palette.");
            use.SetEnabled(!inUse && color != null && palette.IsValid);
            row.Add(use);
            return row;
        }

        private static void Use(RetroPSXEditorWindow window, RetroColorProfile color, RetroPaletteProfile palette)
        {
            var serialized = new SerializedObject(color);
            serialized.FindProperty("palette").objectReferenceValue = palette;
            serialized.FindProperty("paletteEnabled").boolValue = true;
            serialized.ApplyModifiedProperties();
            window.Changed();
        }

        private static void CreatePalette(RetroPSXEditorWindow window)
        {
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(window.Profile))?.Replace('\\', '/') ?? "Assets";
            string path = EditorUtility.SaveFilePanelInProject("New Palette", "RetroPSXPalette", "asset", "Choose where to save the palette.", folder);
            if (string.IsNullOrEmpty(path))
                return;
            var palette = ScriptableObject.CreateInstance<RetroPaletteProfile>();
            AssetDatabase.CreateAsset(palette, path);
            AssetDatabase.SaveAssets();
            window.PaletteGuid = AssetDatabase.AssetPathToGUID(path);
            window.Rebuild();
        }
    }
}
