using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RetroPSX.Editor
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal sealed class RetroPalettePicker : PopupWindowContent
    {
        private const float MinimumWidth = 300f;
        private const float Padding = 6f;
        private const float RowHeight = 38f;
        private const float RowGap = 2f;
        private const float StripHeight = 10f;
        private const float StripGap = 3f;
        private const float CountWidth = 70f;
        private const float HighlightAlpha = 0.32f;
        private const float CurrentAlpha = 0.14f;
        private const int VisibleRows = 8;
        private const int StripRows = 1;
        private const string NoneLabel = "None";
        private const string MixedLabel = "—";
        private const string EmptyLabel = "No palette matches the search.";
        private const string ButtonTooltip = "Choose a Retro Palette Profile. Drop a palette asset here to assign it directly.";

        private static readonly Color Accent = new(0.302f, 0.553f, 0.902f);
        private static GUIStyle countStyle;

        private readonly List<Entry> entries = new();
        private readonly List<Entry> matches = new();
        private readonly RetroPaletteProfile current;
        private readonly Action<RetroPaletteProfile> pick;
        private readonly float width;
        private SearchField search;
        private string query = string.Empty;
        private Vector2 scroll;
        private int highlighted;

        private RetroPalettePicker(float width, RetroPaletteProfile current, Action<RetroPaletteProfile> pick)
        {
            this.width = Mathf.Max(MinimumWidth, width);
            this.current = current;
            this.pick = pick;
            foreach (string guid in AssetDatabase.FindAssets($"t:{nameof(RetroPaletteProfile)}"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var palette = AssetDatabase.LoadAssetAtPath<RetroPaletteProfile>(path);
                if (palette != null)
                    entries.Add(new Entry(palette, palette.GetColors(), path));
            }
            entries.Sort((left, right) => string.Compare(left.Palette.name, right.Palette.name, StringComparison.OrdinalIgnoreCase));
            Filter();
            highlighted = Mathf.Max(0, matches.FindIndex(entry => entry.Palette == current) + 1);
        }

        private static GUIStyle CountStyle => countStyle ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };

        internal static void Field(Rect rect, SerializedProperty property, Action changed = null)
        {
            var palette = property.objectReferenceValue as RetroPaletteProfile;
            Object[] targets = property.serializedObject.targetObjects;
            string path = property.propertyPath;
            AcceptDrop(rect, targets, path, changed);
            string text = property.hasMultipleDifferentValues ? MixedLabel : palette != null ? palette.name : NoneLabel;
            if (EditorGUI.DropdownButton(rect, new GUIContent(text, ButtonTooltip), FocusType.Keyboard))
                PopupWindow.Show(rect, new RetroPalettePicker(rect.width, palette, chosen => Assign(targets, path, chosen, changed)));
        }

        public override Vector2 GetWindowSize() =>
            new(width, Padding * 3f + EditorGUIUtility.singleLineHeight + VisibleRows * (RowHeight + RowGap));

        public override void OnOpen()
        {
            search = new SearchField();
            search.SetFocus();
            editorWindow.wantsMouseMove = true;
        }

        public override void OnClose()
        {
            EditorGUIUtility.editingTextField = false;
            GUIUtility.keyboardControl = 0;
        }

        public override void OnGUI(Rect rect)
        {
            HandleKeys();
            var searchRect = new Rect(rect.x + Padding, rect.y + Padding, rect.width - Padding * 2f, EditorGUIUtility.singleLineHeight);
            string next = search.OnGUI(searchRect, query);
            if (next != query)
            {
                query = next;
                Filter();
                highlighted = matches.Count > 0 ? 1 : 0;
                scroll = Vector2.zero;
            }

            var listRect = new Rect(rect.x, searchRect.yMax + Padding, rect.width, rect.yMax - searchRect.yMax - Padding);
            int rows = matches.Count + 1;
            var content = new Rect(0f, 0f, listRect.width - GUI.skin.verticalScrollbar.fixedWidth, rows * (RowHeight + RowGap));
            scroll = GUI.BeginScrollView(listRect, scroll, content, false, false);
            Row(RowRect(0, content.width), 0, null);
            for (int index = 0; index < matches.Count; index++)
                Row(RowRect(index + 1, content.width), index + 1, matches[index]);
            if (matches.Count == 0 && entries.Count > 0)
                EditorGUI.LabelField(RowRect(1, content.width), EmptyLabel, EditorStyles.centeredGreyMiniLabel);
            GUI.EndScrollView();

            if (Event.current.type == EventType.MouseMove)
                editorWindow.Repaint();
        }

        private static Rect RowRect(int index, float rowWidth) =>
            new(Padding, index * (RowHeight + RowGap), rowWidth - Padding * 2f, RowHeight);

        private void Row(Rect rect, int index, Entry entry)
        {
            RetroPaletteProfile palette = entry?.Palette;
            Event input = Event.current;
            if (input.type == EventType.MouseMove && rect.Contains(input.mousePosition))
                highlighted = index;
            if (input.type == EventType.Repaint && (index == highlighted || palette == current))
                EditorGUI.DrawRect(rect, new Color(Accent.r, Accent.g, Accent.b, index == highlighted ? HighlightAlpha : CurrentAlpha));

            float line = EditorGUIUtility.singleLineHeight;
            float top = palette != null ? rect.y + (rect.height - line - StripGap - StripHeight) * 0.5f : rect.center.y - line * 0.5f;
            var name = new Rect(rect.x + Padding, top, rect.width - Padding * 2f - CountWidth, line);
            GUI.Label(name, new GUIContent(palette != null ? palette.name : NoneLabel, entry?.Path), palette == current ? EditorStyles.boldLabel : EditorStyles.label);
            if (palette != null)
            {
                var count = new Rect(rect.xMax - Padding - CountWidth, top, CountWidth, line);
                GUI.Label(count, palette.Count == 1 ? "1 color" : $"{palette.Count} colors", CountStyle);
                RetroColorEditorGUI.Swatches(new Rect(name.x, name.yMax + StripGap, rect.width - Padding * 2f, StripHeight), entry.Colors, StripRows);
            }

            if (input.type == EventType.MouseDown && input.button == 0 && rect.Contains(input.mousePosition))
            {
                input.Use();
                Choose(palette);
            }
        }

        private void HandleKeys()
        {
            Event input = Event.current;
            if (input.type != EventType.KeyDown)
                return;
            switch (input.keyCode)
            {
                case KeyCode.DownArrow:
                    highlighted = Mathf.Min(matches.Count, highlighted + 1);
                    break;
                case KeyCode.UpArrow:
                    highlighted = Mathf.Max(0, highlighted - 1);
                    break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    input.Use();
                    Choose(highlighted == 0 ? null : matches[highlighted - 1].Palette);
                    return;
                default:
                    return;
            }
            float rowTop = highlighted * (RowHeight + RowGap);
            float visible = VisibleRows * (RowHeight + RowGap);
            scroll.y = Mathf.Clamp(scroll.y, rowTop + RowHeight - visible, rowTop);
            input.Use();
            editorWindow.Repaint();
        }

        private void Filter()
        {
            matches.Clear();
            foreach (Entry entry in entries)
                if (query.Length == 0 || entry.Palette.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    matches.Add(entry);
        }

        private void Choose(RetroPaletteProfile palette)
        {
            pick(palette);
            editorWindow.Close();
        }

        private static void Assign(Object[] targets, string path, RetroPaletteProfile palette, Action changed)
        {
            var serialized = new SerializedObject(targets);
            serialized.FindProperty(path).objectReferenceValue = palette;
            serialized.ApplyModifiedProperties();
            changed?.Invoke();
        }

        private static void AcceptDrop(Rect rect, Object[] targets, string path, Action changed)
        {
            Event input = Event.current;
            if ((input.type != EventType.DragUpdated && input.type != EventType.DragPerform) || !rect.Contains(input.mousePosition))
                return;
            RetroPaletteProfile dropped = null;
            foreach (Object reference in DragAndDrop.objectReferences)
                if (reference is RetroPaletteProfile palette)
                {
                    dropped = palette;
                    break;
                }
            if (dropped == null)
                return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Link;
            if (input.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                Assign(targets, path, dropped, changed);
            }
            input.Use();
        }

        private sealed class Entry
        {
            internal Entry(RetroPaletteProfile palette, Color[] colors, string path)
            {
                Palette = palette;
                Colors = colors;
                Path = path;
            }

            internal RetroPaletteProfile Palette { get; }
            internal Color[] Colors { get; }
            internal string Path { get; }
        }
    }
}
