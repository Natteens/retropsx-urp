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
            var mode = (RetroVolumetricLightMode)serializedObject.FindProperty("mode").enumValueIndex;
            var shaft = serializedObject.FindProperty("stylizedShaft");
            bool isSpot = ((RetroVolumetricLight)target).Light?.type == LightType.Spot;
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
    }
}
