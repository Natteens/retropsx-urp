using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RetroPSX.Editor
{
    [CustomEditor(typeof(RetroVolumetricLight))]
    public sealed class RetroVolumetricLightEditor : UnityEditor.Editor
    {
        private static readonly string[] ShaftProperties =
        {
            "radialFalloff", "sourceFade", "rangeFade", "faceting", "rangeRelativeDensity"
        };

        private static readonly string[] ConeProperties =
        {
            "coneIntensity", "coneSourceRadius", "coneSides", "coneAxialFalloff",
            "corePower", "depthFade", "cameraFadeDistance", "viewAngleFade",
            "dustStrength", "dustScale", "dustSpeed", "flicker", "flickerRate"
        };

        private static readonly string[] RaymarchProperties =
        {
            "beamSharpness", "volumetricShadows",
            "noiseDistortion", "pattern", "patternStrength"
        };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty modeProperty = serializedObject.FindProperty("mode");
            var mode = (RetroVolumetricLightMode)modeProperty.enumValueIndex;
            var shaft = serializedObject.FindProperty("stylizedShaft");
            Light light = ((RetroVolumetricLight)target).Light;
            bool isSpot = light != null && light.type == LightType.Spot;
            if (!modeProperty.hasMultipleDifferentValues)
                EditorGUILayout.HelpBox(ModeSummary(mode), MessageType.None);
            bool usesRaymarch = mode != RetroVolumetricLightMode.MeshCone;
            bool usesCone = isSpot && mode != RetroVolumetricLightMode.Raymarch;

            var hidden = new List<string> { "m_Script" };
            if (!usesRaymarch)
                hidden.AddRange(RaymarchProperties);
            if (!isSpot || !usesRaymarch)
                hidden.Add("stylizedShaft");
            if (!isSpot || !usesRaymarch || !shaft.boolValue)
                hidden.AddRange(ShaftProperties);
            if (!usesCone)
                hidden.AddRange(ConeProperties);
            if (!usesCone || mode != RetroVolumetricLightMode.Hybrid)
                hidden.Add("hybridCoreWidth");

            DrawPropertiesExcluding(serializedObject, hidden.ToArray());
            serializedObject.ApplyModifiedProperties();

            if (targets.Length != 1)
                return;

            RetroVolumetricLight volume = (RetroVolumetricLight)target;
            if (volume.RequiresRealtimeShadows)
            {
                EditorGUILayout.HelpBox(
                    "Volumetric Shadows is set to Use Light Shadows, but the associated Unity Light has realtime shadows disabled. Direct volumetric scattering is suppressed until URP can allocate that Light's shadow data.",
                    MessageType.Warning);
            }
            if (!isSpot && mode != RetroVolumetricLightMode.Raymarch)
            {
                EditorGUILayout.HelpBox(
                    "Mesh Cone requires a Spot Light. Only Raymarch is active on Point Lights.",
                    MessageType.Info);
            }
        }

        private static string ModeSummary(RetroVolumetricLightMode mode) => mode switch
        {
            RetroVolumetricLightMode.MeshCone => "Mesh Cone: a filled polygon beam drawn as a mesh. Cheapest mode, no shadows. Color Gradient tints it from the lamp to the far end; Density scales its brightness.",
            RetroVolumetricLightMode.Hybrid => "Hybrid: a bright Mesh Cone core inside the shadowed Raymarch haze. Color Gradient and Density drive both parts.",
            _ => "Raymarch: light scattered in the fog, with shadows from the Unity Light. Color Gradient tints the beam along its range; Density scales how much light it scatters."
        };
    }
}
