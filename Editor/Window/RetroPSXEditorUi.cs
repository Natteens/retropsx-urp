using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RetroPSX.Editor
{
    internal static class RetroPSXEditorUi
    {
        internal static VisualElement Icon(string name)
        {
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("rpx-icon");
            icon.AddToClassList("rpx-icon--" + name);
            return icon;
        }

        internal static Button IconButton(string icon, string tooltip, Action action)
        {
            var button = new Button(action) { tooltip = tooltip };
            button.AddToClassList("rpx-button");
            button.AddToClassList("rpx-icon-button");
            button.Add(Icon(icon));
            return button;
        }

        internal static Button TextButton(string text, Action action, string tooltip = null)
        {
            var button = new Button(action) { text = text, tooltip = tooltip };
            button.AddToClassList("rpx-button");
            return button;
        }

        internal static Button NavItem(string icon, string text, Action action)
        {
            var button = new Button(action) { tooltip = text };
            button.AddToClassList("rpx-nav-item");
            button.Add(Icon(icon));
            var label = new Label(text);
            label.AddToClassList("rpx-nav-label");
            button.Add(label);
            return button;
        }

        internal static VisualElement ViewHeader(string title, string description)
        {
            var header = new VisualElement();
            header.AddToClassList("rpx-view-header");
            var titleLabel = new Label(title);
            titleLabel.AddToClassList("rpx-view-title");
            header.Add(titleLabel);
            header.Add(Hint(description));
            return header;
        }

        internal static VisualElement Section(VisualElement parent, string title)
        {
            var section = new VisualElement();
            section.AddToClassList("rpx-section");
            var label = new Label(title);
            label.AddToClassList("rpx-section-title");
            section.Add(label);
            parent.Add(section);
            return section;
        }

        internal static Label Hint(string text)
        {
            var hint = new Label(text);
            hint.AddToClassList("rpx-hint");
            return hint;
        }

        internal static void Field(VisualElement parent, SerializedObject serialized, string property, string label)
        {
            SerializedProperty found = serialized.FindProperty(property);
            if (found == null)
                return;
            var field = new PropertyField(found, label);
            field.AddToClassList("rpx-field");
            field.Bind(serialized);
            parent.Add(field);
        }

        internal static VisualElement StatusRow(VisualElement parent, bool ok, string title, string detail, string action = null, Action fix = null)
        {
            var row = new VisualElement();
            row.AddToClassList("rpx-status-row");
            VisualElement icon = Icon(ok ? "circle-check" : "circle-exclamation-point");
            icon.AddToClassList(ok ? "rpx-icon--muted" : "rpx-icon--warning");
            row.Add(icon);
            var text = new VisualElement();
            text.AddToClassList("rpx-status-text");
            var titleLabel = new Label(title);
            titleLabel.AddToClassList("rpx-status-title");
            text.Add(titleLabel);
            text.Add(Hint(detail));
            row.Add(text);
            if (!ok && fix != null)
                row.Add(TextButton(action, fix));
            parent.Add(row);
            return row;
        }
    }
}
