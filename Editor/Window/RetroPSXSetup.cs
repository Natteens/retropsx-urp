using System;
using RetroPSX.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace RetroPSX.Editor
{
    internal static class RetroPSXSetup
    {
        internal const string AtmosphereLayerName = "Atmosphere";
        private const string TagManagerPath = "ProjectSettings/TagManager.asset";
        private const string FeatureName = "RetroPSX";
        private const int FirstUserLayer = 8;
        private const int LayerCount = 32;
        private const float SpotRange = 8f;
        private const float SpotAngle = 45f;
        private const float SpotIntensity = 2f;
        private const float SpotHeight = 3f;
        private const float SpotPitch = 90f;

        internal static UniversalRenderPipelineAsset ActivePipeline =>
            (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;

        internal static ScriptableRendererData DefaultRenderer
        {
            get
            {
                UniversalRenderPipelineAsset asset = ActivePipeline;
                if (asset == null)
                    return null;
                ReadOnlySpan<ScriptableRendererData> renderers = asset.rendererDataList;
                int index = new SerializedObject(asset).FindProperty("m_DefaultRendererIndex").intValue;
                return index >= 0 && index < renderers.Length ? renderers[index] : null;
            }
        }

        internal static RetroPSXRendererFeature FindFeature(ScriptableRendererData renderer)
        {
            if (renderer == null)
                return null;
            foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
                if (feature is RetroPSXRendererFeature retro)
                    return retro;
            return null;
        }

        internal static RetroPSXPipelineProfile ActiveProfile => FindFeature(DefaultRenderer)?.Profile;

        internal static void AddFeature(ScriptableRendererData renderer, RetroPSXPipelineProfile profile)
        {
            var feature = ScriptableObject.CreateInstance<RetroPSXRendererFeature>();
            feature.name = FeatureName;
            AssetDatabase.AddObjectToAsset(feature, renderer);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

            var serialized = new SerializedObject(renderer);
            SerializedProperty features = serialized.FindProperty("m_RendererFeatures");
            SerializedProperty map = serialized.FindProperty("m_RendererFeatureMap");
            int index = features.arraySize;
            features.InsertArrayElementAtIndex(index);
            features.GetArrayElementAtIndex(index).objectReferenceValue = feature;
            map.InsertArrayElementAtIndex(index);
            map.GetArrayElementAtIndex(index).longValue = localId;
            serialized.ApplyModifiedProperties();
            AssignProfile(feature, profile);
            EditorUtility.SetDirty(renderer);
            AssetDatabase.SaveAssetIfDirty(renderer);
        }

        internal static void AssignProfile(RetroPSXRendererFeature feature, RetroPSXPipelineProfile profile)
        {
            var serialized = new SerializedObject(feature);
            serialized.FindProperty("profile").objectReferenceValue = profile;
            serialized.ApplyModifiedProperties();
            feature.Create();
        }

        internal static int AtmosphereLayer => LayerMask.NameToLayer(AtmosphereLayerName);

        internal static bool CreateAtmosphereLayer()
        {
            Object[] managers = AssetDatabase.LoadAllAssetsAtPath(TagManagerPath);
            if (managers.Length == 0)
                return false;
            var tags = new SerializedObject(managers[0]);
            SerializedProperty layers = tags.FindProperty("layers");
            for (int index = FirstUserLayer; index < LayerCount; index++)
            {
                SerializedProperty layer = layers.GetArrayElementAtIndex(index);
                if (!string.IsNullOrEmpty(layer.stringValue))
                    continue;
                layer.stringValue = AtmosphereLayerName;
                tags.ApplyModifiedProperties();
                return true;
            }
            return false;
        }

        internal static bool AtmosphereInLightLayers(RetroPSXPipelineProfile profile)
        {
            int layer = AtmosphereLayer;
            return layer >= 0 && profile != null && profile.Volumetrics != null && (profile.Volumetrics.LightLayers.value & (1 << layer)) != 0;
        }

        internal static void IncludeAtmosphereLayer(RetroPSXPipelineProfile profile)
        {
            int layer = AtmosphereLayer;
            if (layer < 0 || profile == null || profile.Volumetrics == null)
                return;
            var serialized = new SerializedObject(profile.Volumetrics);
            SerializedProperty bits = serialized.FindProperty("lightLayers.m_Bits");
            bits.uintValue |= 1u << layer;
            serialized.ApplyModifiedProperties();
        }

        internal static bool HasDoubleFog(RetroPSXPipelineProfile profile) =>
            profile != null && profile.Fog != null && profile.Fog.Enabled && RenderSettings.fog;

        internal static void DisableUnityFog()
        {
            RenderSettings.fog = false;
            EditorSceneManager.MarkAllScenesDirty();
        }

        internal static GameObject CreateVolumetricLight()
        {
            GameObject created = Spawn("Retro Volumetric Light", Vector3.up * SpotHeight, Quaternion.Euler(SpotPitch, 0f, 0f));
            Light light = created.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = SpotRange;
            light.spotAngle = SpotAngle;
            light.intensity = SpotIntensity;
            light.shadows = LightShadows.Hard;
            created.AddComponent<RetroVolumetricLight>();
            return Finish(created, true);
        }

        internal static GameObject CreateLocalFogVolume()
        {
            GameObject created = Spawn("Retro Local Fog Volume", Vector3.zero, Quaternion.identity);
            created.AddComponent<RetroLocalFogVolume>();
            return Finish(created, true);
        }

        internal static GameObject CreateFogObstacle()
        {
            GameObject created = Spawn("Retro Fog Obstacle", Vector3.zero, Quaternion.identity);
            created.AddComponent<RetroFogObstacle>();
            return Finish(created, false);
        }

        internal static int Count<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsInactive.Exclude).Length;

        private static GameObject Spawn(string name, Vector3 offset, Quaternion rotation)
        {
            SceneView view = SceneView.lastActiveSceneView;
            Vector3 anchor = view != null ? view.pivot : Vector3.zero;
            var created = new GameObject(name);
            created.transform.SetPositionAndRotation(anchor + offset, rotation);
            return created;
        }

        private static GameObject Finish(GameObject created, bool atmosphereLayer)
        {
            int layer = AtmosphereLayer;
            if (atmosphereLayer && layer >= 0)
                created.layer = layer;
            Undo.RegisterCreatedObjectUndo(created, $"Create {created.name}");
            Selection.activeGameObject = created;
            RetroPSXLiveRefresh.Request(false);
            return created;
        }
    }
}
