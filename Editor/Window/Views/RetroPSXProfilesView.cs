using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RetroPSX.Editor
{
    internal sealed class RetroPSXProfilesView : RetroPSXEditorView
    {
        internal override string Title => "Profiles";
        internal override string Icon => "sliders-horizontal";
        internal override string Description => "Every sub-profile of the pipeline, edited in place.";

        internal override void Build(VisualElement content, RetroPSXEditorWindow window)
        {
            RetroPSXProfileFactory.Slot[] slots = RetroPSXProfileFactory.Slots;
            int selected = Mathf.Clamp(window.ProfileTab, 0, slots.Length - 1);
            var tabs = new VisualElement();
            tabs.AddToClassList("rpx-tabs");
            for (int index = 0; index < slots.Length; index++)
            {
                int captured = index;
                var tab = new Button(() =>
                {
                    window.ProfileTab = captured;
                    window.Rebuild();
                }) { text = slots[index].Label };
                tab.AddToClassList("rpx-tab");
                tab.EnableInClassList("rpx-tab--active", index == selected);
                tabs.Add(tab);
            }
            content.Add(tabs);

            Object target = new SerializedObject(window.Profile).FindProperty(slots[selected].Property).objectReferenceValue;
            if (target == null)
            {
                var empty = new VisualElement();
                empty.AddToClassList("rpx-empty");
                empty.Add(RetroPSXEditorUi.Hint($"The {slots[selected].Label} slot is empty."));
                empty.Add(RetroPSXEditorUi.TextButton("Nest Sub-Profiles…", () =>
                {
                    RetroPSXProfileFactory.PromptNest(window.Profile);
                    window.Changed();
                }));
                content.Add(empty);
                return;
            }
            var inspector = new InspectorElement(target);
            inspector.AddToClassList("rpx-inspector");
            content.Add(inspector);
        }
    }
}
