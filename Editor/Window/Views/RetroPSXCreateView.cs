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
            Item(list, "cloud", "Ground Mist",
                "A low layer of simulated mist. Bodies cut through it and it flows back on its own.",
                RetroPSXSetup.CountSmoke(RetroSmokeMode.GroundMist), () => RetroPSXSetup.CreateGroundMist());
            Item(list, "cloud-fog", "Smoke Plume",
                "A 3D smoke volume with an emitter inside. The smoke rises, curls and drifts with its wind.",
                RetroPSXSetup.CountSmoke(RetroSmokeMode.Plume), () => RetroPSXSetup.CreateSmokePlume());
            Item(list, "cloud-fog", "Smoke Emitter",
                "Feeds smoke and heat into the volume it sits in. Call Burst for a puff.",
                RetroPSXSetup.Count<RetroSmokeEmitter>(), () => RetroPSXSetup.CreateSmokeEmitter());
            Item(list, "shield", "Smoke Disturber",
                "A body that pushes, swirls and cuts smoke as it moves. Put one on the player and on props.",
                RetroPSXSetup.Count<RetroSmokeDisturber>(), () => RetroPSXSetup.CreateSmokeDisturber());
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
