using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RetroPSX.Editor
{
    [Flags]
    internal enum RetroPSXViewRefresh
    {
        None = 0,
        Focus = 1,
        Project = 2,
        Hierarchy = 4
    }

    internal abstract class RetroPSXEditorView
    {
        internal abstract string Title { get; }
        internal abstract string Icon { get; }
        internal abstract string Description { get; }
        internal virtual bool RequiresProfile => true;
        internal virtual RetroPSXViewRefresh RefreshOn => RetroPSXViewRefresh.None;
        internal abstract void Build(VisualElement content, RetroPSXEditorWindow window);
    }

    internal sealed class RetroPSXEditorWindow : EditorWindow
    {
        private const string WindowTitle = "Retro PSX Editor";
        private const string StylePath = "Packages/com.natteens.retropsxurp/Editor/Window/RetroPSXEditorWindow.uss";
        private const float CompactWidth = 640f;
        private static readonly Vector2 MinimumSize = new(420f, 360f);

        [SerializeField] private RetroPSXPipelineProfile profile;
        [SerializeField] private int viewIndex;
        [SerializeField] private int profileTab;
        [SerializeField] private string paletteGuid;

        private readonly RetroPSXEditorView[] views =
        {
            new RetroPSXSetupView(),
            new RetroPSXEffectsView(),
            new RetroPSXProfilesView(),
            new RetroPSXPalettesView(),
            new RetroPSXCreateView()
        };
        private readonly List<Button> navItems = new();
        private ScrollView scroll;
        private ObjectField profileField;
        private Toggle animateToggle;

        internal RetroPSXPipelineProfile Profile => profile;

        internal int ProfileTab
        {
            get => profileTab;
            set => profileTab = value;
        }

        internal string PaletteGuid
        {
            get => paletteGuid;
            set => paletteGuid = value;
        }

        [MenuItem("Window/Retro PSX Editor")]
        private static void ShowWindow() => Open(null);

        internal static void Open(RetroPSXPipelineProfile target)
        {
            var window = GetWindow<RetroPSXEditorWindow>();
            if (target != null)
                window.SetProfile(target);
        }

        private void OnEnable()
        {
            titleContent = new GUIContent(WindowTitle, AssetDatabase.LoadAssetAtPath<Texture2D>(RetroPSXIcons.Pipeline));
            minSize = MinimumSize;
        }

        internal void SetProfile(RetroPSXPipelineProfile value)
        {
            profile = value;
            profileField?.SetValueWithoutNotify(value);
            Rebuild();
        }

        internal void Changed()
        {
            RetroPSXLiveRefresh.Request(true);
            Rebuild();
        }

        private void CreateGUI()
        {
            if (profile == null)
                profile = RetroPSXSetup.ActiveProfile;

            VisualElement root = rootVisualElement;
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
            root.AddToClassList("rpx-root");
            root.EnableInClassList("rpx-light", !EditorGUIUtility.isProSkin);
            root.RegisterCallback<GeometryChangedEvent>(evt => root.EnableInClassList("rpx-compact", evt.newRect.width < CompactWidth));

            var header = new VisualElement();
            header.AddToClassList("rpx-header");
            profileField = new ObjectField
            {
                objectType = typeof(RetroPSXPipelineProfile),
                allowSceneObjects = false,
                value = profile,
                tooltip = "Pipeline profile edited by this window."
            };
            profileField.AddToClassList("rpx-profile-field");
            profileField.RegisterValueChangedCallback(evt => SetProfile(evt.newValue as RetroPSXPipelineProfile));
            header.Add(profileField);
            header.Add(RetroPSXEditorUi.IconButton("locate", "Show the profile in the Project window", PingProfile));
            animateToggle = new Toggle("Animate Scene View")
            {
                value = IsSceneAnimated(),
                tooltip = "Redraws the Scene View every frame, so fog and lights keep moving while you edit."
            };
            animateToggle.AddToClassList("rpx-animate-toggle");
            animateToggle.RegisterValueChangedCallback(evt => SetSceneAnimated(evt.newValue));
            header.Add(animateToggle);
            root.Add(header);

            var body = new VisualElement();
            body.AddToClassList("rpx-body");
            var nav = new VisualElement();
            nav.AddToClassList("rpx-nav");
            for (int index = 0; index < views.Length; index++)
            {
                int captured = index;
                Button item = RetroPSXEditorUi.NavItem(views[index].Icon, views[index].Title, () => Select(captured));
                navItems.Add(item);
                nav.Add(item);
            }
            body.Add(nav);
            scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("rpx-content");
            scroll.contentContainer.AddToClassList("rpx-content-body");
            body.Add(scroll);
            root.Add(body);
            Rebuild();
        }

        private void OnFocus()
        {
            animateToggle?.SetValueWithoutNotify(IsSceneAnimated());
            RefreshFor(RetroPSXViewRefresh.Focus);
        }

        private void OnProjectChange() => RefreshFor(RetroPSXViewRefresh.Project);

        private void OnHierarchyChange()
        {
            if (!EditorApplication.isPlaying)
                RefreshFor(RetroPSXViewRefresh.Hierarchy);
        }

        private void RefreshFor(RetroPSXViewRefresh reason)
        {
            if (scroll != null && (views[viewIndex].RefreshOn & reason) != 0)
                Rebuild();
        }

        private void Select(int index)
        {
            if (index == viewIndex)
                return;
            viewIndex = index;
            scroll.scrollOffset = Vector2.zero;
            Rebuild();
        }

        internal void Rebuild()
        {
            if (scroll == null)
                return;
            viewIndex = Mathf.Clamp(viewIndex, 0, views.Length - 1);
            for (int index = 0; index < navItems.Count; index++)
                navItems[index].EnableInClassList("rpx-nav-item--active", index == viewIndex);

            Vector2 offset = scroll.scrollOffset;
            VisualElement content = scroll.contentContainer;
            content.Clear();
            RetroPSXEditorView view = views[viewIndex];
            content.Add(RetroPSXEditorUi.ViewHeader(view.Title, view.Description));
            if (view.RequiresProfile && profile == null)
                BuildEmptyState(content);
            else
                view.Build(content, this);
            scroll.schedule.Execute(() => scroll.scrollOffset = offset);
        }

        private void BuildEmptyState(VisualElement content)
        {
            var empty = new VisualElement();
            empty.AddToClassList("rpx-empty");
            empty.Add(RetroPSXEditorUi.Hint("Pick a pipeline profile above, or create one."));
            var actions = new VisualElement();
            actions.AddToClassList("rpx-actions");
            RetroPSXPipelineProfile active = RetroPSXSetup.ActiveProfile;
            if (active != null)
                actions.Add(RetroPSXEditorUi.TextButton($"Use {active.name}", () => SetProfile(active)));
            actions.Add(RetroPSXEditorUi.TextButton("Create Profile…", CreateProfile));
            empty.Add(actions);
            content.Add(empty);
        }

        internal void CreateProfile()
        {
            RetroPSXPipelineProfile created = RetroPSXProfileFactory.PromptCreateCompleteProfile();
            if (created != null)
                SetProfile(created);
        }

        private void PingProfile()
        {
            if (profile != null)
                EditorGUIUtility.PingObject(profile);
        }

        private static bool IsSceneAnimated()
        {
            foreach (SceneView view in SceneView.sceneViews)
                if (view.sceneViewState.alwaysRefresh)
                    return true;
            return false;
        }

        private static void SetSceneAnimated(bool animated)
        {
            foreach (SceneView view in SceneView.sceneViews)
            {
                view.sceneViewState.alwaysRefresh = animated;
                view.Repaint();
            }
        }
    }
}
