using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RetroPSX.Editor
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class RetroPSXProfileFactory
    {
        internal readonly struct Slot
        {
            internal readonly string Property;
            internal readonly string Label;
            internal readonly Type Type;

            internal Slot(string property, string label, Type type)
            {
                Property = property;
                Label = label;
                Type = type;
            }
        }

        internal static readonly Slot[] Slots =
        {
            new("raster", "Raster", typeof(RetroRasterProfile)),
            new("geometry", "Geometry", typeof(RetroGeometryProfile)),
            new("color", "Color", typeof(RetroColorProfile)),
            new("lighting", "Lighting", typeof(RetroLightingProfile)),
            new("fog", "Fog", typeof(RetroFogProfile)),
            new("volumetrics", "Volumetrics", typeof(RetroVolumetricProfile)),
            new("display", "Display", typeof(RetroDisplayProfile)),
            new("texture", "Texture", typeof(RetroTextureProfile)),
            new("ui", "UI", typeof(RetroUIProfile)),
            new("debug", "Debug", typeof(RetroDebugProfile))
        };

        [MenuItem("Assets/Create/RetroPSX/Complete Pipeline Profile", priority = 201)]
        public static void CreateCompleteProfile()
        {
            RetroPSXPipelineProfile root = PromptCreateCompleteProfile();
            if (root != null)
                Selection.activeObject = root;
        }

        internal static RetroPSXPipelineProfile PromptCreateCompleteProfile()
        {
            string path = EditorUtility.SaveFilePanelInProject("Create RetroPSX Pipeline", "RetroPSXPipelineProfile", "asset", "Choose where to save the pipeline. Every sub-profile is stored inside this one file.");
            if (string.IsNullOrEmpty(path))
                return null;
            RetroPSXPipelineProfile root = CreateProfileSet(Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "Assets", Path.GetFileNameWithoutExtension(path));
            AssetDatabase.SaveAssets();
            return root;
        }

        internal static RetroPSXPipelineProfile CreateProfileSet(string folder, string name)
        {
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}.asset");
            var root = ScriptableObject.CreateInstance<RetroPSXPipelineProfile>();
            AssetDatabase.CreateAsset(root, path);
            Nest(root, null);
            return root;
        }

        internal static bool IsNested(RetroPSXPipelineProfile root)
        {
            if (root == null)
                return false;
            string path = AssetDatabase.GetAssetPath(root);
            var serialized = new SerializedObject(root);
            foreach (Slot slot in Slots)
            {
                Object value = serialized.FindProperty(slot.Property).objectReferenceValue;
                if (value == null || AssetDatabase.GetAssetPath(value) != path)
                    return false;
            }
            return true;
        }

        internal static void Nest(RetroPSXPipelineProfile root, List<Object> looseOriginals)
        {
            string path = AssetDatabase.GetAssetPath(root);
            var serialized = new SerializedObject(root);
            foreach (Slot slot in Slots)
            {
                SerializedProperty property = serialized.FindProperty(slot.Property);
                Object current = property.objectReferenceValue;
                if (current != null && AssetDatabase.GetAssetPath(current) == path)
                    continue;
                ScriptableObject nested = current != null
                    ? (ScriptableObject)Object.Instantiate(current)
                    : ScriptableObject.CreateInstance(slot.Type);
                nested.name = slot.Label;
                AssetDatabase.AddObjectToAsset(nested, root);
                property.objectReferenceValue = nested;
                if (current != null)
                    looseOriginals?.Add(current);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(root);
            AssetDatabase.SaveAssetIfDirty(root);
            AssetDatabase.ImportAsset(path);
        }

        internal static void PromptNest(RetroPSXPipelineProfile root)
        {
            if (root == null || IsNested(root))
                return;
            if (!EditorUtility.DisplayDialog(
                    "Nest Sub-Profiles",
                    $"Copy every sub-profile of '{root.name}' into the pipeline file? The copies keep every current value, and the loose files stay untouched until you choose otherwise.",
                    "Nest",
                    "Cancel"))
                return;

            var loose = new List<Object>();
            Nest(root, loose);
            List<string> unused = UnreferencedPaths(loose, root);
            if (unused.Count == 0)
                return;
            if (EditorUtility.DisplayDialog(
                    "Remove Loose Copies",
                    $"{unused.Count} loose sub-profile file(s) are no longer used by any pipeline:\n\n{string.Join("\n", unused)}\n\nMove them to the system trash?",
                    "Move to Trash",
                    "Keep Files"))
            {
                var failed = new List<string>();
                AssetDatabase.MoveAssetsToTrash(unused.ToArray(), failed);
                if (failed.Count > 0)
                    Debug.LogWarning($"RetroPSX could not move these files to the trash: {string.Join(", ", failed)}", root);
            }
        }

        private static List<string> UnreferencedPaths(List<Object> loose, RetroPSXPipelineProfile root)
        {
            var candidates = new HashSet<string>();
            foreach (Object asset in loose)
            {
                string path = AssetDatabase.GetAssetPath(asset);
                if (!string.IsNullOrEmpty(path) && AssetDatabase.LoadMainAssetAtPath(path) == asset)
                    candidates.Add(path);
            }
            string rootPath = AssetDatabase.GetAssetPath(root);
            foreach (string guid in AssetDatabase.FindAssets($"t:{nameof(RetroPSXPipelineProfile)}"))
            {
                string pipeline = AssetDatabase.GUIDToAssetPath(guid);
                if (pipeline == rootPath)
                    continue;
                foreach (string dependency in AssetDatabase.GetDependencies(pipeline, false))
                    candidates.Remove(dependency);
            }
            return new List<string>(candidates);
        }
    }
}
