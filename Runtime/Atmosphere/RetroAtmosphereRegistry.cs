using System.Collections.Generic;
using UnityEngine;

namespace RetroPSX
{
    internal interface IRetroCullable
    {
        bool TryGetCullSphere(out Vector4 sphere, out float weight);
    }

#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class RetroAtmosphereRegistry<T> where T : MonoBehaviour
    {
        private const int InitialCapacity = 16;

        internal static readonly List<T> Items = new(InitialCapacity);

        internal static void Register(T item)
        {
            if (item != null && !Items.Contains(item))
                Items.Add(item);
        }

        internal static void Unregister(T item) => Items.Remove(item);
    }
}
