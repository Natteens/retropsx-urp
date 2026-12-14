using UnityEngine;

namespace RetroPSX
{
    [CreateAssetMenu(menuName = "RetroPSX/Pipeline Profile", fileName = "RetroPSXPipelineProfile")]
    [Icon(RetroPSXIcons.Pipeline)]
    public sealed class RetroPSXPipelineProfile : ScriptableObject
    {
        [SerializeField] private bool enabled = true;
        [SerializeField, Tooltip("Controls which RetroPSX stages Unity's Scene View previews.")]
        private RetroSceneViewMode sceneViewPreview = RetroSceneViewMode.WorldEffects;
        [SerializeField] private RetroRasterProfile raster;
        [SerializeField] private RetroGeometryProfile geometry;
        [SerializeField] private RetroColorProfile color;
        [SerializeField] private RetroLightingProfile lighting;
        [SerializeField] private RetroFogProfile fog;
        [SerializeField] private RetroVolumetricProfile volumetrics;
        [SerializeField] private RetroDisplayProfile display;
        [SerializeField] private RetroDebugProfile debug;
        [SerializeField] private RetroUIProfile ui;
        [SerializeField, Tooltip("Import settings applied to textures from the Retro PSX Editor. Not used while rendering.")]
        private RetroTextureProfile texture;

        public bool Enabled
        {
            get => enabled;
            set => enabled = value;
        }
        public RetroSceneViewMode SceneViewPreview
        {
            get => sceneViewPreview;
            set => sceneViewPreview = value;
        }
        public RetroRasterProfile Raster => raster;
        public RetroGeometryProfile Geometry => geometry;
        public RetroColorProfile Color => color;
        public RetroLightingProfile Lighting => lighting;
        public RetroFogProfile Fog => fog;
        public RetroVolumetricProfile Volumetrics => volumetrics;
        public RetroDisplayProfile Display => display;
        public RetroDebugProfile Debug => debug;
        public RetroUIProfile UI => ui;
        public RetroTextureProfile Texture => texture;
        public bool IsComplete => raster != null && geometry != null && color != null && lighting != null && fog != null && volumetrics != null && display != null && debug != null;

        internal RetroPSXPipelineProfile CreateRuntimeCopy()
        {
            RetroPSXPipelineProfile copy = RuntimeCopy(this);
            copy.raster = RuntimeCopy(raster);
            copy.geometry = RuntimeCopy(geometry);
            copy.color = RuntimeCopy(color);
            copy.lighting = RuntimeCopy(lighting);
            copy.fog = RuntimeCopy(fog);
            copy.volumetrics = RuntimeCopy(volumetrics);
            copy.display = RuntimeCopy(display);
            copy.debug = RuntimeCopy(debug);
            copy.ui = RuntimeCopy(ui);
            return copy;
        }

        internal void DestroyRuntimeCopy()
        {
            Release(raster);
            Release(geometry);
            Release(color);
            Release(lighting);
            Release(fog);
            Release(volumetrics);
            Release(display);
            Release(debug);
            Release(ui);
            Release(this);
        }

        private static T RuntimeCopy<T>(T profile) where T : ScriptableObject
        {
            if (profile == null)
                return null;
            T copy = Instantiate(profile);
            copy.name = profile.name;
            copy.hideFlags = HideFlags.HideAndDontSave;
            return copy;
        }

        private static void Release(ScriptableObject profile)
        {
            if (profile == null)
                return;
            if (Application.isPlaying)
                Destroy(profile);
            else
                DestroyImmediate(profile);
        }
    }
}
