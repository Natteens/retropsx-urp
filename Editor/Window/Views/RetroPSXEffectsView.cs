using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RetroPSX.Editor
{
    internal sealed class RetroPSXEffectsView : RetroPSXEditorView
    {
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

            VisualElement color = RetroPSXEditorUi.Section(content, "Color");
            Bind(color, profile.Color, ("materialDither", "Dither"), ("quantizeFinalImage", "Quantize Final Image"),
                ("paletteEnabled", "Palette"), ("palette", "Palette Asset"));

            VisualElement geometry = RetroPSXEditorUi.Section(content, "Geometry");
            Bind(geometry, profile.Geometry, ("precisionMode", "Vertex Precision"), ("affineMode", "Affine Textures"));

            VisualElement display = RetroPSXEditorUi.Section(content, "Display");
            Bind(display, profile.Display, ("enabled", "CRT Display"));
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
