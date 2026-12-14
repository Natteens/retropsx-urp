using System;
using UnityEngine.UIElements;

namespace RetroPSX.Editor
{
    internal sealed class RetroPSXCreateView : RetroPSXEditorView
    {
        internal override string Title => "Create";
        internal override string Icon => "plus";
        internal override string Description => "Atmosphere objects, placed at the Scene View pivot. Undo removes them.";
        internal override bool RequiresProfile => false;
        internal override RetroPSXViewRefresh RefreshOn => RetroPSXViewRefresh.Hierarchy;

        internal override void Build(VisualElement content, RetroPSXEditorWindow window)
        {
            VisualElement list = RetroPSXEditorUi.Section(content, "Scene Objects");
            Item(list, "flashlight", "Volumetric Light",
                "Spot light with a visible beam. Choose Raymarch, Mesh Cone or Hybrid on the component.",
                RetroPSXSetup.Count<RetroVolumetricLight>(), () => RetroPSXSetup.CreateVolumetricLight());
            Item(list, "cloud", "Local Fog Volume",
                "A box of simulated fog that drifts with the wind and parts around obstacles.",
                RetroPSXSetup.Count<RetroLocalFogVolume>(), () => RetroPSXSetup.CreateLocalFogVolume());
            Item(list, "shield", "Fog Obstacle",
                "Pushes and clears fog as it moves. Put one on the player and on props.",
                RetroPSXSetup.Count<RetroFogObstacle>(), () => RetroPSXSetup.CreateFogObstacle());
        }

        private static void Item(VisualElement parent, string icon, string title, string description, int count, Action create)
        {
            var row = new VisualElement();
            row.AddToClassList("rpx-create-row");
            VisualElement glyph = RetroPSXEditorUi.Icon(icon);
            glyph.AddToClassList("rpx-create-icon");
            row.Add(glyph);
            var text = new VisualElement();
            text.AddToClassList("rpx-status-text");
            var titleLabel = new Label(title);
            titleLabel.AddToClassList("rpx-status-title");
            text.Add(titleLabel);
            text.Add(RetroPSXEditorUi.Hint(description));
            row.Add(text);
            Label counter = RetroPSXEditorUi.Hint(count == 1 ? "1 in scene" : $"{count} in scene");
            counter.AddToClassList("rpx-count");
            row.Add(counter);
            row.Add(RetroPSXEditorUi.TextButton("Create", create, $"Create a {title} at the Scene View pivot."));
            parent.Add(row);
        }
    }
}
