using UnityEditor;
using UnityEngine;

namespace RetroPSX.Editor
{
    [CustomEditor(typeof(RetroPSXPipelineProfile))]
    public sealed class RetroPSXPipelineProfileEditor : UnityEditor.Editor
    {
        private const float SectionSpacing = 8f;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("enabled"));
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("sceneViewPreview"),
                new GUIContent(
                    "Scene View Preview",
                    "Off: ordinary URP. World Effects: native-resolution material and atmosphere preview. Full Pipeline: complete raster, final color, and display preview."));
            EditorGUILayout.Space(SectionSpacing);
            foreach (RetroPSXProfileFactory.Slot slot in RetroPSXProfileFactory.Slots)
                EditorGUILayout.PropertyField(serializedObject.FindProperty(slot.Property), new GUIContent(slot.Label));
            serializedObject.ApplyModifiedProperties();

            if (targets.Length != 1)
                return;
            RetroPSXPipelineProfile profile = (RetroPSXPipelineProfile)target;
            if (!profile.IsComplete)
                EditorGUILayout.HelpBox("Assign every subsystem profile. The renderer skips incomplete roots instead of rendering with ambiguous defaults.", MessageType.Warning);
            if (!RetroPSXProfileFactory.IsNested(profile))
            {
                EditorGUILayout.HelpBox("Some sub-profiles live in separate files. Nest them to keep the whole pipeline in this asset.", MessageType.Info);
                if (GUILayout.Button("Nest Sub-Profiles…"))
                    RetroPSXProfileFactory.PromptNest(profile);
            }
            EditorGUILayout.Space(SectionSpacing);
            if (GUILayout.Button("Open Retro PSX Editor"))
                RetroPSXEditorWindow.Open(profile);
        }
    }
}
