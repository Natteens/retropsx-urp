using RetroPSX.Rendering;
using UnityEditor;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace RetroPSX.Editor
{
    internal sealed class RetroPSXSetupView : RetroPSXEditorView
    {
        internal override string Title => "Setup";
        internal override string Icon => "wrench";
        internal override string Description => "Project wiring the pipeline needs. Each problem has a fix next to it.";
        internal override bool RequiresProfile => false;
        internal override RetroPSXViewRefresh RefreshOn => RetroPSXViewRefresh.Focus | RetroPSXViewRefresh.Project | RetroPSXViewRefresh.Hierarchy;

        internal override void Build(VisualElement content, RetroPSXEditorWindow window)
        {
            RetroPSXPipelineProfile profile = window.Profile;
            VisualElement list = RetroPSXEditorUi.Section(content, "Checklist");
            RetroPSXEditorUi.StatusRow(list, profile != null, "Pipeline profile",
                profile != null ? AssetDatabase.GetAssetPath(profile) : "No profile is selected.",
                "Create…", window.CreateProfile);
            if (profile == null)
                return;

            bool nested = RetroPSXProfileFactory.IsNested(profile);
            RetroPSXEditorUi.StatusRow(list, nested, "Sub-profiles",
                nested ? "Every sub-profile is stored inside the pipeline asset." : "Some sub-profiles are separate files or missing.",
                "Nest…", () =>
                {
                    RetroPSXProfileFactory.PromptNest(profile);
                    window.Changed();
                });

            AddRendererRow(list, window, profile);

            int layer = RetroPSXSetup.AtmosphereLayer;
            RetroPSXEditorUi.StatusRow(list, layer >= 0, "Atmosphere layer",
                layer >= 0 ? $"Layer {layer} holds volumetric lights and fog volumes." : $"No layer is named {RetroPSXSetup.AtmosphereLayerName}.",
                "Create Layer", () =>
                {
                    if (!RetroPSXSetup.CreateAtmosphereLayer())
                        EditorUtility.DisplayDialog("Atmosphere Layer", "Every user layer is already in use. Free one in Tags and Layers, then try again.", "OK");
                    window.Changed();
                });
            if (layer >= 0 && profile.Volumetrics != null)
            {
                bool included = RetroPSXSetup.AtmosphereInLightLayers(profile);
                RetroPSXEditorUi.StatusRow(list, included, "Volumetric light layers",
                    included ? "The Volumetrics profile renders the Atmosphere layer." : "The Volumetrics profile skips the Atmosphere layer, so objects on it stay invisible.",
                    "Include", () =>
                    {
                        RetroPSXSetup.IncludeAtmosphereLayer(profile);
                        window.Changed();
                    });
            }

            bool doubleFog = RetroPSXSetup.HasDoubleFog(profile);
            RetroPSXEditorUi.StatusRow(list, !doubleFog, "Unity fog",
                doubleFog ? "Unity fog and RetroPSX fog are both on, so the distance is fogged twice." : "Only RetroPSX fogs the scene.",
                "Disable Unity Fog", () =>
                {
                    RetroPSXSetup.DisableUnityFog();
                    window.Changed();
                });
        }

        private static void AddRendererRow(VisualElement list, RetroPSXEditorWindow window, RetroPSXPipelineProfile profile)
        {
            const string title = "Renderer feature";
            ScriptableRendererData renderer = RetroPSXSetup.DefaultRenderer;
            if (renderer == null)
            {
                RetroPSXEditorUi.StatusRow(list, false, title, "The active render pipeline is not URP.");
                return;
            }
            RetroPSXRendererFeature feature = RetroPSXSetup.FindFeature(renderer);
            if (feature == null)
            {
                RetroPSXEditorUi.StatusRow(list, false, title, $"{renderer.name} has no RetroPSX feature.", "Add Feature", () =>
                {
                    RetroPSXSetup.AddFeature(renderer, profile);
                    window.Changed();
                });
                return;
            }
            bool matches = feature.Profile == profile;
            string current = feature.Profile != null ? feature.Profile.name : "no profile";
            RetroPSXEditorUi.StatusRow(list, matches, title,
                matches ? $"{renderer.name} renders this profile." : $"{renderer.name} renders {current}.",
                "Use This Profile", () =>
                {
                    RetroPSXSetup.AssignProfile(feature, profile);
                    window.Changed();
                });
        }
    }
}
