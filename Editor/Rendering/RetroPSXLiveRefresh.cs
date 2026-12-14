using System.Reflection;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace RetroPSX.Editor
{
    [InitializeOnLoad]
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class RetroPSXLiveRefresh
    {
        private static readonly Assembly RuntimeAssembly = typeof(RetroPSXPipelineProfile).Assembly;
        private static bool pending;
        private static bool resetSimulation;

        static RetroPSXLiveRefresh()
        {
            ObjectChangeEvents.changesPublished += OnChangesPublished;
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        internal static void Request(bool reset)
        {
            resetSimulation |= reset;
            if (pending)
                return;
            pending = true;
            EditorApplication.delayCall += Flush;
        }

        private static void OnChangesPublished(ref ObjectChangeEventStream stream)
        {
            for (int index = 0; index < stream.length; index++)
            {
                switch (stream.GetEventType(index))
                {
                    case ObjectChangeKind.ChangeAssetObjectProperties:
                        stream.GetChangeAssetObjectPropertiesEvent(index, out ChangeAssetObjectPropertiesEventArgs asset);
                        Classify(EditorUtility.EntityIdToObject(asset.entityId));
                        break;
                    case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
                        stream.GetChangeGameObjectOrComponentPropertiesEvent(index, out ChangeGameObjectOrComponentPropertiesEventArgs component);
                        Classify(EditorUtility.EntityIdToObject(component.entityId));
                        break;
                }
            }
        }

        private static void Classify(Object target)
        {
            if (target == null)
                return;
            if (target is GameObject gameObject)
            {
                foreach (Component component in gameObject.GetComponents<Component>())
                    Classify(component);
                return;
            }
            if (target.GetType().Assembly == RuntimeAssembly)
                Request(true);
            else if (target is Light)
                Request(false);
        }

        private static void OnUndoRedo() => Request(true);

        private static void Flush()
        {
            pending = false;
            if (resetSimulation)
                RetroPSXRevision.Bump();
            resetSimulation = false;
            InternalEditorUtility.RepaintAllViews();
        }
    }
}
