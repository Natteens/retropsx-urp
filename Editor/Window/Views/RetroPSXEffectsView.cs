using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RetroPSX.Editor
{
    internal sealed class RetroPSXEffectsView : RetroPSXEditorView
    {
        private const float PaletteStripHeight = 10f;
        private const long SummaryRefreshMilliseconds = 500;

        internal override string Title => "Effects";
        internal override string Icon => "toggle-right";
        internal override string Description => "The switches you reach for most. Changes show in the Scene and Game views right away.";

        internal override void Build(VisualElement content, RetroPSXEditorWindow window)
        {
            RetroPSXPipelineProfile profile = window.Profile;
            VisualElement pipeline = RetroPSXEditorUi.Section(content, "Pipeline");
            var root = new SerializedObject(profile);
            RetroPSXEditorUi.Field(pipeline, root, "enabled", "Enabled");
            RetroPSXEditorUi.Field(pipeline, root, "sceneViewPreview", "Scene View Preview");

            VisualElement atmosphere = RetroPSXEditorUi.Section(content, "Atmosphere");
            Bind(atmosphere, profile.Fog, ("mode", "Fog"), ("applyToWholeFrame", "Fog 3D Volume"));
            Bind(atmosphere, profile.Volumetrics, ("enabled", "Volumetrics"));
            AddLocalFogRow(atmosphere);

            VisualElement raster = RetroPSXEditorUi.Section(content, "Raster");
            Bind(raster, profile.Raster, ("mode", "Resolution Mode"));
            AddRasterSummary(raster, profile.Raster);

            VisualElement color = RetroPSXEditorUi.Section(content, "Color");
            Bind(color, profile.Color, ("materialDither", "Dither"), ("quantizeFinalImage", "Quantize Final Image"),
                ("paletteEnabled", "Palette"));
            AddPaletteRow(color, profile.Color, window);

            VisualElement geometry = RetroPSXEditorUi.Section(content, "Geometry");
            Bind(geometry, profile.Geometry, ("precisionMode", "Vertex Precision"), ("affineMode", "Affine Textures"));

            VisualElement display = RetroPSXEditorUi.Section(content, "Display");
            Bind(display, profile.Display, ("enabled", "CRT Display"), ("scanlines", "Scanlines"), ("maskStrength", "Phosphor Mask"),
                ("curvature", "Curvature"), ("vignette", "Vignette"));
            AddDisplayPresets(display, profile.Display);
        }

        private static void AddDisplayPresets(VisualElement section, RetroDisplayProfile display)
        {
            if (display == null)
                return;
            var row = new VisualElement();
            row.AddToClassList("rpx-inline-row");
            var label = new Label("Presets");
            label.AddToClassList("rpx-inline-label");
            row.Add(label);
            row.Add(RetroPSXEditorUi.TextButton("Scanlines Only",
                () => ApplyDisplay(display, display.Scanlines > 0f ? display.Scanlines : RetroDisplayProfile.DefaultScanlines, 0f, 0f, 0f),
                "Flat picture with scanlines only: no phosphor mask, curvature, black border or vignette."));
            row.Add(RetroPSXEditorUi.TextButton("Full CRT",
                () => ApplyDisplay(display, RetroDisplayProfile.DefaultScanlines, RetroDisplayProfile.DefaultMaskStrength,
                    RetroDisplayProfile.DefaultCurvature, RetroDisplayProfile.DefaultVignette),
                "Tube screen: scanlines, phosphor mask, curvature and vignette."));
            section.Add(row);
        }

        private static void ApplyDisplay(RetroDisplayProfile display, float scanlines, float mask, float curvature, float vignette)
        {
            var serialized = new SerializedObject(display);
            serialized.FindProperty("enabled").boolValue = true;
            serialized.FindProperty("scanlines").floatValue = scanlines;
            serialized.FindProperty("maskStrength").floatValue = mask;
            serialized.FindProperty("curvature").floatValue = curvature;
            serialized.FindProperty("overscan").floatValue = 0f;
            serialized.FindProperty("vignette").floatValue = vignette;
            serialized.ApplyModifiedProperties();
        }

        private static void Bind(VisualElement section, Object target, params (string Property, string Label)[] fields)
        {
            if (target == null)
            {
                section.Add(RetroPSXEditorUi.Hint("This sub-profile is missing. Nest the sub-profiles from Setup to create it."));
                return;
            }
            var serialized = new SerializedObject(target);
            foreach ((string property, string label) in fields)
                RetroPSXEditorUi.Field(section, serialized, property, label);
        }

        private static void AddRasterSummary(VisualElement section, RetroRasterProfile raster)
        {
            if (raster == null)
                return;
            Label summary = RetroPSXEditorUi.Hint(RetroRasterProfileEditor.Summary(raster));
            summary.schedule.Execute(() =>
            {
                if (raster != null)
                    summary.text = RetroRasterProfileEditor.Summary(raster);
            }).Every(SummaryRefreshMilliseconds);
            section.Add(summary);
        }

        private static void AddPaletteRow(VisualElement section, RetroColorProfile color, RetroPSXEditorWindow window)
        {
            if (color == null)
                return;
            var serialized = new SerializedObject(color);
            var row = new VisualElement();
            row.AddToClassList("rpx-inline-row");
            var label = new Label("Palette Asset");
            label.AddToClassList("rpx-inline-label");
            row.Add(label);
            var picker = new IMGUIContainer(() =>
            {
                serialized.Update();
                SerializedProperty palette = serialized.FindProperty("palette");
                RetroPalettePicker.Field(EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight), palette, window.Changed);
                if (palette.objectReferenceValue is RetroPaletteProfile asset && asset.Count > 0)
                    RetroColorEditorGUI.Swatches(EditorGUILayout.GetControlRect(false, PaletteStripHeight), asset.GetColors(), 1);
            });
            picker.AddToClassList("rpx-palette-picker");
            row.Add(picker);
            section.Add(row);
        }

        private static void AddLocalFogRow(VisualElement section)
        {
            RetroLocalFogVolume[] volumes = Object.FindObjectsByType<RetroLocalFogVolume>(FindObjectsInactive.Exclude);
            var row = new VisualElement();
            row.AddToClassList("rpx-inline-row");
            var label = new Label("Local Fog Volumes");
            label.AddToClassList("rpx-inline-label");
            row.Add(label);
            row.Add(RetroPSXEditorUi.Hint(volumes.Length == 1 ? "1 in open scenes" : $"{volumes.Length} in open scenes"));
            Button select = RetroPSXEditorUi.TextButton("Select", () =>
            {
                var objects = new Object[volumes.Length];
                for (int index = 0; index < volumes.Length; index++)
                    objects[index] = volumes[index] != null ? volumes[index].gameObject : null;
                Selection.objects = objects;
            }, "Select every Local Fog Volume in the open scenes.");
            select.SetEnabled(volumes.Length > 0);
            row.Add(select);
            section.Add(row);
        }
    }
}
