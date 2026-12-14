using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RetroPSX.Editor
{
    [CustomEditor(typeof(RetroFogProfile))]
    public sealed class RetroFogProfileEditor : UnityEditor.Editor
    {
        private const string DoubleFogMessage = "Unity's own scene fog is also enabled, so URP materials receive fog twice. The RetroPSX fog replaces it.";
        private const string DisableUnityFogLabel = "Disable Unity Fog In Open Scene";
        private const string VolumeHeader = "3D Volume";
        private const string WindHeader = "Wind and Turbulence";
        private const string InteractionHeader = "Interaction";

        private static readonly string[] VolumeProperties = { "density", "baseHeight", "heightFalloff", "skyCoverage", "lightResponse" };
        private static readonly string[] WindProperties = { "windDirection", "windSpeed", "turbulence", "noiseScale", "noiseStrength" };
        private static readonly string[] InteractionProperties = { "motionReaction", "obstacleReaction", "recovery", "cellSize" };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty mode = serializedObject.FindProperty("mode");
            EditorGUILayout.PropertyField(mode, new GUIContent("Fog Mode"));
            var fogMode = (RetroFogMode)mode.enumValueIndex;
            if (fogMode != RetroFogMode.Off)
            {
                SerializedProperty wholeFrame = serializedObject.FindProperty("applyToWholeFrame");
                EditorGUILayout.PropertyField(serializedObject.FindProperty("color"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("strength"));
                EditorGUILayout.PropertyField(wholeFrame, new GUIContent("3D Volume Fog", wholeFrame.tooltip));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("nearDistance"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("farDistance"));
                if (fogMode == RetroFogMode.SteppedDistanceColor && !wholeFrame.boolValue)
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("steps"), new GUIContent("Distance Steps"));
                if (wholeFrame.boolValue)
                {
                    DrawSection(VolumeHeader, VolumeProperties);
                    DrawSection(WindHeader, WindProperties);
                    DrawSection(InteractionHeader, InteractionProperties);
                }
            }
            serializedObject.ApplyModifiedProperties();

            if (fogMode != RetroFogMode.Off && RenderSettings.fog)
            {
                EditorGUILayout.HelpBox(DoubleFogMessage, MessageType.Warning);
                if (GUILayout.Button(DisableUnityFogLabel))
                {
                    RenderSettings.fog = false;
                    EditorSceneManager.MarkAllScenesDirty();
                }
            }
        }

        private void DrawSection(string header, string[] properties)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(header, EditorStyles.boldLabel);
            for (int index = 0; index < properties.Length; index++)
                EditorGUILayout.PropertyField(serializedObject.FindProperty(properties[index]));
        }
    }
}
