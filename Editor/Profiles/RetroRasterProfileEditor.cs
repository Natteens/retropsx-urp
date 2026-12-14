using UnityEditor;
using UnityEngine;

namespace RetroPSX.Editor
{
    [CustomEditor(typeof(RetroRasterProfile))]
    public sealed class RetroRasterProfileEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty mode = serializedObject.FindProperty("mode");
            EditorGUILayout.PropertyField(mode);
            var rasterMode = (RetroRasterMode)mode.enumValueIndex;
            switch (rasterMode)
            {
                case RetroRasterMode.FixedResolution:
                    SerializedProperty preset = serializedObject.FindProperty("preset");
                    EditorGUILayout.PropertyField(preset);
                    if ((RetroResolutionPreset)preset.enumValueIndex == RetroResolutionPreset.Custom)
                        EditorGUILayout.PropertyField(serializedObject.FindProperty("customResolution"));
                    break;
                case RetroRasterMode.InternalHeight:
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("internalHeight"));
                    break;
                case RetroRasterMode.ScaleFactor:
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("scaleFactor"));
                    break;
            }

            if (rasterMode != RetroRasterMode.Native)
            {
                SerializedProperty presentation = serializedObject.FindProperty("presentation");
                EditorGUILayout.PropertyField(presentation);
                if ((RetroPresentationMode)presentation.enumValueIndex != RetroPresentationMode.Stretch)
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("letterboxColor"));
            }
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.HelpBox(Summary((RetroRasterProfile)target), MessageType.None);
        }

        internal static string Summary(RetroRasterProfile raster)
        {
            Vector2 view = Handles.GetMainGameViewSize();
            Vector2Int source = new(Mathf.Max(1, Mathf.RoundToInt(view.x)), Mathf.Max(1, Mathf.RoundToInt(view.y)));
            Vector2Int size = raster.BuildContext(source.x, source.y).InternalSize;
            string mode = raster.Mode switch
            {
                RetroRasterMode.FixedResolution => $"Fixed Resolution, {raster.Preset}",
                RetroRasterMode.InternalHeight => $"Internal Height, {raster.InternalHeight} lines",
                RetroRasterMode.ScaleFactor => $"Scale Factor, {raster.ScaleFactor:0.##}",
                _ => "Native"
            };
            return $"{mode}: renders {size.x} × {size.y} for the {source.x} × {source.y} Game View.";
        }
    }
}
